using System;
using System.Collections.Generic;
using System.IO;

using Core;
using Core.Config;
using Core.Logging;
using Core.Repo;
using Core.Repo.PlcProject;

using Openness;

using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// Reads and changes a PLC of the running TIA Portal through Openness. The attachment and the
    /// PLC lookup come from `Openness.TiaClient`; this adds what the core updater does with them.
    ///
    /// One source, in `src/Satellite.CoreUpdater.Siemens/` and compiled into each executable (both
    /// projects compile that folder), for the reason the Add-In adapters are compiled once per
    /// version - the surface it touches is the same in both, read off both assemblies, but it
    /// lives in `Siemens.Engineering` (token `d29ec89bac048f84`) and `Siemens.Engineering.Base`
    /// (token `29bfe5fdf4ba5d3b`), so one binary cannot serve both.
    ///
    /// What differs between the versions lives in a `TiaSession.Version.cs`, of which each
    /// executable compiles one: V20's own, which exports every object to read its title and
    /// needs a scratch folder for it, or the one in
    /// `src/Satellite.CoreUpdater.Siemens.TitleProperty/`, which reads a typed property. It also
    /// says how often the progress text changes.
    ///
    /// The rest is split by responsibility into `TiaSession.Map.cs`, `.Import.cs`,
    /// `.ConstantTables.cs`, `.ExternalSource.cs`, `.Sync.cs` and `.Find.cs` in this folder;
    /// what more than one of them uses stays here.
    ///
    /// > **This walk is the satellite's own, not `TiaProjectPlaces` a fourth time.** The
    /// > Add-In's version answers "where is this object", climbing upwards from something the
    /// > menu selected; this one answers "what is in this PLC", descending from a name. If it
    /// > ever grows into the same walk, **link the source file rather than keep a fourth
    /// > copy** - which the decision record already names as the mechanism for identical code
    /// > with Siemens dependencies.
    /// </summary>
    internal sealed partial class TiaSession : TiaClient, ITiaSession
    {
        private Action<string> _progress;
        private int _done;
        private int _refused;

        /// <summary>What this run was asked to keep. Never null while a walk is running.</summary>
        private MapFilter _filter = MapFilter.Everything;

        /// <summary>
        /// Counts what the map walks, which is where the saving is: the counting half costs
        /// nothing and the reading half is the expensive one (in V17-V20 an export per object),
        /// so a second pass for the numbers would have been time spent on what this one
        /// produces for free.
        ///
        /// **Core's, not this adapter's**: how many of a kind there are is not a TIA question,
        /// and two adapters keeping their own tallies would drift the first time one learned a
        /// new rule.
        /// </summary>
        private ProjectSurvey.Builder _survey;

        /// <summary>
        /// Where a clean-up that did not happen is written down - the one kind of thing this
        /// session used to drop without a word, since none of them changes what an import or a
        /// move came to, and every one of them leaves a file behind nobody knows about.
        /// </summary>
        private readonly Log _log;

        public TiaSession() : this(null)
        {
        }

        public TiaSession(Log log)
        {
            _log = log ?? Log.Nothing();
        }

        IReadOnlyList<string> ITiaSession.Plcs()
        {
            List<string> names = new List<string>();

            foreach (PlcSoftware plc in Plcs()) names.Add(plc.Name);

            return names;
        }

        /// <summary>
        /// One PLC's software units, or none.
        ///
        /// **Empty covers three different truths and that is fine here**: the PLC is an
        /// S7-1200, which has no units; the project uses none; or this is running against a
        /// TIA old enough that the type does not exist - V17 has no `PlcUnitBase` at all, and
        /// asking for it there throws while the method is being compiled rather than when it
        /// is called. None of the three is a failure, and the window still offers the general
        /// program. Anything genuinely wrong surfaces where the map is walked, which does not
        /// swallow it.
        /// </summary>
        public IReadOnlyList<string> Units(string plc)
        {
            List<string> names = new List<string>();

            try
            {
                PlcSoftware software = Plc(plc);
                if (software == null) return names;

                foreach (PlcUnitBase unit in UnitsOf(software)) names.Add(unit.Name);
            }
            catch (Exception)
            {
                return new List<string>();
            }

            return names;
        }

        // ---- Used by more than one part ---------------------------------------------------

        /// <summary>
        /// Where a source lands, decided by the extension the core gave it: <c>.scl</c> is a
        /// block, <c>.udt</c> a PLC data type, <c>.xlsx</c> a tag table of constants.
        ///
        /// **The extension is the core's own answer**, not a guess about content: the repository
        /// writes one kind per extension, and `core.json` carries the file.
        /// </summary>
        private enum Destination { Block, Type, TagTable, Unknown }

        /// <summary>
        /// The folder <c>core/adt</c> under the tag table tree, made on the way down - the same
        /// shape as the block and type trees, and found before created for the same reason: a
        /// second download into one family must not make a second folder beside the first.
        /// </summary>
        private static PlcTagTableGroup Tables(PlcTagTableGroup root, string folder)
        {
            PlcTagTableGroup group = root;

            foreach (string name in Segments(folder))
            {
                PlcTagTableUserGroupComposition groups = group.Groups;

                group = groups.Find(name) ?? (PlcTagTableGroup)groups.Create(name);
            }

            return group;
        }

        /// <summary>
        /// The old object back into the folder it was taken out of, after the new one would not
        /// go in. **Refused** when that works - the project is as it was, and the reason is TIA's;
        /// **stranded** when it does not, with the file that is now the only copy.
        /// </summary>
        private ImportedNode PutBack(PlannedNode planned, string refusal, string backup, Action restore)
        {
            try
            {
                restore();
            }
            catch (Exception exception)
            {
                return ImportedNode.Stranded(
                    planned,
                    "The core's version would not go in (" + refusal + "), and the one the project had " +
                    "would not go back in either (" + exception.Message + "). It is kept at " + backup + ".",
                    backup);
            }

            Drop(backup);

            return ImportedNode.Refused(
                planned, "The core's version would not go in, so the one the project had was put back: " + refusal);
        }

        /// <summary>
        /// Named after the object, like a move's file: when it is the only copy of something it
        /// has to be recognisable in the folder it was left in. **Born in `repo\stranded\`**, and
        /// never over a file already there - see <see cref="StrandedFiles.PathFor"/>.
        /// </summary>
        private static string Backup(string project, string name) =>
            StrandedFiles.PathFor(project, "replace", name);

        /// <summary>
        /// The folder <c>core/adt/queue</c> under the block tree, made on the way down.
        ///
        /// **Found before created**, so a second download into the same family does not make a
        /// second folder beside the first.
        /// </summary>
        private static PlcBlockUserGroup Blocks(PlcSoftware software, PlcUnitBase into, string folder)
        {
            PlcBlockGroup root = into == null ? (PlcBlockGroup)software.BlockGroup : into.BlockGroup;
            PlcBlockUserGroup group = null;

            foreach (string name in Segments(folder))
            {
                PlcBlockUserGroupComposition groups = group == null ? root.Groups : group.Groups;

                group = groups.Find(name) ?? groups.Create(name);
            }

            return group;
        }

        private static PlcTypeUserGroup Types(PlcSoftware software, PlcUnitBase into, string folder)
        {
            PlcTypeGroup root = into == null ? (PlcTypeGroup)software.TypeGroup : into.TypeGroup;
            PlcTypeUserGroup group = null;

            foreach (string name in Segments(folder))
            {
                PlcTypeUserGroupComposition groups = group == null ? root.Groups : group.Groups;

                group = groups.Find(name) ?? groups.Create(name);
            }

            return group;
        }

        private static IEnumerable<string> Segments(string folder) =>
            string.IsNullOrEmpty(folder)
                ? new string[0]
                : folder.Split(new[] { Places.Separator }, StringSplitOptions.RemoveEmptyEntries);

        private static Destination Where(string source)
        {
            string extension = (Path.GetExtension(source) ?? string.Empty).ToLowerInvariant();

            if (extension == ".udt") return Destination.Type;
            if (extension == ".xlsx") return Destination.TagTable;
            if (extension == ".scl" || extension == ".awl" || extension == ".db") return Destination.Block;

            return Destination.Unknown;
        }

        private void Drop(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception exception)
            {
                // A file TIA still holds is not a reason to report a successful import as a
                // failure. If it is an export in repo\stranded\, the window lists it and it is
                // safe to delete: the object it holds went back in.
                _log.Warn("the file " + path + " could not be removed once it was no longer needed - " + exception.Message);
            }
        }

        /// <summary>
        /// Which tree an object lives in, from the kind the map recorded.
        ///
        /// **From the kind, never from the folder the map wrote.** A folder begins with TIA's own
        /// name for its tree, which follows the interface language; the kind is
        /// `CodingStyleNames`' vocabulary, which is ours and is the same in every language.
        ///
        /// Everything that is not a data type or a tag table is a `PlcBlock` - an OB, an FC, an
        /// FB, any of the data blocks, a technology object - so that is the default rather than a
        /// list to keep in step with the object model.
        /// </summary>
        private static Destination For(string kind)
        {
            if (string.Equals(kind, CodingStyleNames.PlcStruct, StringComparison.OrdinalIgnoreCase))
                return Destination.Type;

            if (string.Equals(kind, CodingStyleNames.PlcTagTable, StringComparison.OrdinalIgnoreCase))
                return Destination.TagTable;

            return Destination.Block;
        }

        /// <summary>
        /// Whether the comparison showed the operator this entry's collision in this tree. **The
        /// comparison is matched by name only, across blocks, data types and tag tables**, so a
        /// block <c>X</c> found at Load is no consent for a tag table <c>X</c>: only an object of
        /// the same tree counts (audit H09, 2026-12-17).
        /// </summary>
        private static bool HeldAtLoad(PlannedNode planned, Destination tree) =>
            planned.Found != null && For(planned.Found.Kind) == tree;

        /// <summary>A native header field, or null when TIA will not answer for it.</summary>
        private static string Native(Func<string> read)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Units and safety units alike. Only the S7-1500 family has them; on an S7-1200 the
        /// provider service is simply not there, which is a normal answer.
        /// </summary>
        private static IEnumerable<PlcUnitBase> UnitsOf(PlcSoftware plc)
        {
            PlcUnitSystemGroup group;

            try
            {
                group = plc.GetService<PlcUnitProvider>()?.UnitGroup;
            }
            catch (Exception)
            {
                group = null;
            }

            List<PlcUnitBase> units = new List<PlcUnitBase>();
            if (group == null) return units;

            foreach (PlcUnit unit in group.Units) units.Add(unit);
            foreach (PlcSafetyUnit unit in group.SafetyUnits) units.Add(unit);

            return units;
        }

        public void Dispose()
        {
            // **Deliberately empty of disposals.** Disposing the portal closes TIA Portal. The
            // attachment belongs to `TiaClient`, which keeps its references until this process
            // ends, and this session holds nothing else that needs releasing.
        }
    }
}
