using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Core;
using Core.Config;
using Core.Repo.PlcProject;
using Core.Repo.PlcCore;

using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.TechnologicalObjects;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The map part of the session: walking one PLC or software unit into a `ProjectMap`, with the
    /// filter, the counts and each object's metadata. The rest of the class is in the other
    /// `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// Deep enough for any folder tree an engineer builds by hand, and a guarantee that a
        /// tree which somehow loops cannot hold the worker thread forever.
        /// </summary>
        private const int MaxDepth = 32;

        /// <summary>How many objects a run may name before it only counts the rest.</summary>
        private const int ListedProblems = 10;

        public ProjectMap Map(string plc, string unit, MapFilter filter, Action<string> progress)
        {
            _filter = filter ?? MapFilter.Everything;
            _progress = progress;
            _survey = ProjectSurvey.Building();
            _done = 0;
            _refused = 0;

            ProjectMap map = ProjectMap.Of(
                AttachedProject?.Name, plc, unit,
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));

            // Recorded only when it narrowed something. A map of the whole PLC carrying a
            // filter that keeps everything would say nothing, and null already means that.
            map.Filter = _filter.Narrows ? _filter : null;

            Walk(plc, unit, map);

            // What the walk **visited**, whatever the filter then kept - which is what lets the
            // window offer the tick boxes next time without walking the project again.
            map.Counts = _survey.Done();

            // Each version's own closing remarks: what it counted that would not be read.
            Noted(map);
            return map;
        }

        /// <summary>
        /// One PLC, or one of its software units, top to bottom.
        ///
        /// **It counts every object it reaches and reads the ones the filter wants**, which
        /// is one walk where there were two: a survey of its own ran when the window opened and
        /// again on every change of scope, for numbers this pass produces for nothing.
        /// </summary>
        private void Walk(string plc, string unit, ProjectMap map)
        {
            PlcSoftware software = Plc(plc);

            if (software == null)
            {
                map.Problems.Add("This project holds no PLC called '" + plc + "'.");
                return;
            }

            string wanted = Places.UnitOrNull(unit);

            if (wanted == null)
            {
                // The PLC's own program. Technology objects live only here - a software unit
                // exposes blocks, tag tables and types and nothing else.
                Blocks(software.BlockGroup, null, map);
                TechnologyObjects(software.TechnologicalObjectGroup, null, map);
                TagTables(software.TagTableGroup, null, map);
                Types(software.TypeGroup, null, map);

                return;
            }

            PlcUnitBase found = UnitsOf(software)
                .FirstOrDefault(one => string.Equals(one.Name, wanted, StringComparison.OrdinalIgnoreCase));

            if (found == null)
            {
                map.Problems.Add("'" + plc + "' has no software unit called '" + wanted + "'.");
                return;
            }

            Blocks(found.BlockGroup, null, map);
            TagTables(found.TagTableGroup, null, map);
            Types(found.TypeGroup, null, map);
        }

        // ---- What happens at a leaf -----------------------------------------------------------

        /// <summary>
        /// **The filter is applied here, before anything is read.** The kind and the language
        /// are typed properties that cost nothing; in V17-V20 the line below them exports the
        /// object. Filtering after the read would keep the cost and throw the answer away.
        /// </summary>
        private void Mapped(PlcBlock block, string folder, ProjectMap map)
        {
            string kind = Kind(block);
            string language = Language(block);

            // **Counted before the filter is asked, and that is the whole of the change**
            // (2026-09-23): the walk reaches every object either way, and a kind and a language
            // are property reads. What costs is the line below - one export per object in
            // V17-V20 - so the numbers an operator narrows with are free, and they describe the
            // scope rather than the last narrowing of it.
            _survey.Found(kind, language);

            if (!_filter.Wants(kind, language)) return;

            map.Objects.Add(Of(block, kind, folder, map));
            Tick();
        }

        private void Mapped(PlcTagTable table, string folder, ProjectMap map)
        {
            _survey.Found(CodingStyleNames.PlcTagTable, null);

            if (!_filter.Wants(CodingStyleNames.PlcTagTable, null)) return;

            map.Objects.Add(Of(table, folder, map));
            Tick();
        }

        private void Mapped(PlcType type, string folder, ProjectMap map)
        {
            _survey.Found(CodingStyleNames.PlcStruct, null);

            if (!_filter.Wants(CodingStyleNames.PlcStruct, null)) return;

            map.Objects.Add(Of(type, folder, map));
            Tick();
        }

        /// <summary>
        /// A block's programming language as the enum spells it - <c>SCL</c>, <c>LAD</c>,
        /// <c>GRAPH</c>, <c>DB</c>, <c>F_DB</c> - or null when TIA will not answer for it.
        ///
        /// **Null keeps the object.** It passes every language filter, so a block whose
        /// language could not be read is mapped rather than silently dropped by a choice the
        /// operator made about something else.
        /// </summary>
        private static string Language(PlcBlock block)
        {
            try
            {
                return block.ProgrammingLanguage.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ---- The walk -----------------------------------------------------------------------

        private void Blocks(PlcBlockGroup group, string parent, ProjectMap map, int depth = 0)
        {
            if (group == null || Deep(depth, parent, map)) return;

            string here = Join(parent, group.Name);

            Each(map, here, () =>
            {
                foreach (PlcBlock block in group.Blocks) Mapped(block, here, map);
            });

            foreach (PlcBlockUserGroup child in Children(group.Groups, here, map)) Blocks(child, here, map, depth + 1);

            // SystemBlockGroups is deliberately not walked: TIA fills and names it, and no
            // core block is ever in it.
        }

        private void TechnologyObjects(TechnologicalInstanceDBGroup group, string parent, ProjectMap map, int depth = 0)
        {
            if (group == null || Deep(depth, parent, map)) return;

            string here = Join(parent, group.Name);

            Each(map, here, () =>
            {
                // A technology object is a PlcBlock, so it is filtered and counted like one -
                // its kind is TechnologicalInstanceDB and its language is whatever TIA gave it.
                foreach (TechnologicalInstanceDB found in group.TechnologicalObjects) Mapped(found, here, map);
            });

            foreach (TechnologicalInstanceDBUserGroup child in Children(group.Groups, here, map))
                TechnologyObjects(child, here, map, depth + 1);
        }

        private void TagTables(PlcTagTableGroup group, string parent, ProjectMap map, int depth = 0)
        {
            if (group == null || Deep(depth, parent, map)) return;

            string here = Join(parent, group.Name);

            Each(map, here, () =>
            {
                foreach (PlcTagTable table in group.TagTables) Mapped(table, here, map);
            });

            foreach (PlcTagTableUserGroup child in Children(group.Groups, here, map)) TagTables(child, here, map, depth + 1);
        }

        private void Types(PlcTypeGroup group, string parent, ProjectMap map, int depth = 0)
        {
            if (group == null || Deep(depth, parent, map)) return;

            string here = Join(parent, group.Name);

            Each(map, here, () =>
            {
                foreach (PlcType type in group.Types) Mapped(type, here, map);
            });

            foreach (PlcTypeUserGroup child in Children(group.Groups, here, map)) Types(child, here, map, depth + 1);
        }

        // ---- One object ---------------------------------------------------------------------

        private ProjectObject Of(PlcBlock block, string kind, string folder, ProjectMap map)
        {
            ProjectObject found = Described(block.Name, kind, folder, TitleOf(block, map));

            // TIA's own VERSION and FAMILY headers, which the core writes alongside its TITLE
            // and which a comparison can fall back on when the TITLE cannot be read.
            found.HeaderVersion = Native(() => block.HeaderVersion?.ToString());
            found.HeaderFamily = Native(() => block.HeaderFamily);

            return found;
        }

        private ProjectObject Of(PlcType type, string folder, ProjectMap map) =>
            Described(type.Name, CodingStyleNames.PlcStruct, folder, TitleOf(type, map));

        /// <summary>
        /// Says where the walk has got to, every `ProgressEvery` objects. **Not every one**:
        /// each is a call across to the UI thread, and a number changing that often is not a
        /// number anybody reads. The rate is each version's own, in its `TiaSession.Version.cs`.
        /// </summary>
        private void Tick()
        {
            _done++;

            if (_progress == null || _done % ProgressEvery != 0) return;

            _progress("Read " + _done + " objects...");
        }

        /// <summary>
        /// One object that would not be read. **Named for the first ten and counted after**: a
        /// PLC where every block is know-how protected, or where TIA refuses every title, would
        /// otherwise bury the map's other problems under a line per object.
        /// </summary>
        private void Refused(ProjectMap map, string problem)
        {
            _refused++;

            if (_refused <= ListedProblems) map.Problems.Add(problem);
        }

        /// <summary>
        /// A tag table's metadata is not on the table: it is in the **comment of the constant
        /// named after it**, which is how the core's `.xlsx` carries it and what TIA imports
        /// that workbook into. `PlcTagTable` has a `Name` and nothing else - no `Title`, no
        /// `Comment` - so there is nowhere else it could be.
        /// </summary>
        private ProjectObject Of(PlcTagTable table, string folder, ProjectMap map)
        {
            string title = null;

            try
            {
                PlcUserConstant marker = table.UserConstants
                    .FirstOrDefault(one => string.Equals(one.Name, table.Name, StringComparison.OrdinalIgnoreCase));

                if (marker != null) title = Title(() => marker.Comment, table.Name, map);
            }
            catch (Exception exception)
            {
                map.Problems.Add(table.Name + ": its constants could not be read - " + exception.Message);
            }

            return Described(table.Name, CodingStyleNames.PlcTagTable, folder, title);
        }

        private static ProjectObject Described(string name, string kind, string folder, string title)
        {
            string problem;
            BlockMetadata metadata = BlockMetadata.Read(title, out problem);

            ProjectObject found = new ProjectObject
            {
                Name = name,
                Kind = kind,
                Folder = folder,
                Problem = problem
            };

            if (metadata == null) return found;

            found.Version = metadata.Number;
            found.Status = metadata.Status;
            found.DeprecatedBy = metadata.DeprecatedBy;
            found.Family = metadata.Family;
            found.Dependencies = metadata.Dependencies;

            return found;
        }

        /// <summary>
        /// **Most specific first**, or every technology object reports as an instance DB:
        /// `TechnologicalInstanceDB` derives from `InstanceDB`, which derives from `DataBlock`.
        /// The names are `CodingStyleNames`', so one vocabulary serves the check, the
        /// configuration and this.
        /// </summary>
        private static string Kind(PlcBlock block)
        {
            if (block is TechnologicalInstanceDB) return CodingStyleNames.TechnologicalInstanceDB;
            if (block is InstanceDB) return CodingStyleNames.InstanceDB;
            if (block is ArrayDB) return CodingStyleNames.ArrayDB;
            if (block is GlobalDB) return CodingStyleNames.GlobalDB;
            if (block is OB) return CodingStyleNames.OB;
            if (block is FB) return CodingStyleNames.FB;
            if (block is FC) return CodingStyleNames.FC;

            return block.GetType().Name;
        }

        /// <summary>
        /// The first thing a multilingual text actually says. **Any language will do**: the
        /// metadata is JSON, the same in every one of them, and demanding a particular
        /// language would make the map depend on which the project was edited in.
        ///
        /// **A title that will not come back is a problem of the map, not a silence.** It is
        /// still not a reason to lose the object, which arrives with no metadata - but that is
        /// exactly what "not from the core" looks like, and that filter starts off, so a core
        /// object TIA would not describe used to vanish from the one panel meant to show it
        /// with nothing anywhere saying why. Counted with the other objects that would not be
        /// read, under the same limit of ten named.
        /// </summary>
        private string Title(Func<MultilingualText> read, string name, ProjectMap map)
        {
            try
            {
                MultilingualText text = read();
                if (text == null) return null;

                foreach (MultilingualTextItem item in text.Items)
                    if (!string.IsNullOrWhiteSpace(item.Text)) return item.Text;
            }
            catch (Exception exception)
            {
                Refused(map, name + ": its title would not be read, so it is mapped as not from the core - " + exception.Message);
            }

            return null;
        }

        // ---- Plumbing -----------------------------------------------------------------------

        /// <summary>
        /// **The objects of one folder are guarded; the tree is not walked past a failure.**
        /// A folder that silently failed to read would drop out of the map and leave it
        /// looking complete, which is the one outcome a comparison must never be handed.
        /// </summary>
        private static void Each(ProjectMap map, string folder, Action read)
        {
            try
            {
                read();
            }
            catch (Exception exception)
            {
                map.Problems.Add((folder ?? "(root)") + ": " + exception.Message);
            }
        }

        /// <summary>
        /// A folder's own folders, read into a list before anything walks them.
        ///
        /// **Typed, not `dynamic`.** The four compositions share no base worth naming, so a
        /// dynamic call looked tempting - and would have traded a compile-time check plus a
        /// `Microsoft.CSharp` reference for four saved lines, in the one method that decides
        /// whether the walk reaches the rest of the tree.
        /// </summary>
        private static IEnumerable<T> Children<T>(IEnumerable<T> groups, string folder, ProjectMap map)
        {
            try
            {
                return new List<T>(groups);
            }
            catch (Exception exception)
            {
                map.Problems.Add((folder ?? "(root)") + ": its folders could not be read - " + exception.Message);
                return new List<T>();
            }
        }

        private static bool Deep(int depth, string folder, ProjectMap map)
        {
            if (depth < MaxDepth) return false;

            map.Problems.Add("Stopped at " + MaxDepth + " folders deep: " + folder);
            return true;
        }

        private static string Join(string parent, string name)
        {
            if (string.IsNullOrEmpty(name)) return parent ?? string.Empty;

            return string.IsNullOrEmpty(parent) ? name : parent + Places.Separator + name;
        }
    }
}
