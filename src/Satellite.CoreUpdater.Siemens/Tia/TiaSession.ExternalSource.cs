using System;
using System.IO;

using Core.Repo;

using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.ExternalSources;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The external source part of the session: a block or a PLC data type generated from its
    /// source through an external source, moved into its family's folder when it was elsewhere. The
    /// rest of the class is in the other `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// A block or a PLC data type, through the external source folder - the only way in for
        /// an <c>.scl</c> or a <c>.udt</c>, and the mirror of how the export writes them out.
        ///
        /// **The external source is deleted again.** It is a step, not something the project
        /// should keep: one per imported block would fill a folder nobody asked to fill, and the
        /// next download would meet its own leftovers.
        ///
        /// **`KeepOnError`**, because a source that generates three blocks and fails on the
        /// fourth has still produced three the project wants; the alternative throws away work
        /// that is already correct.
        /// </summary>
        private ImportedNode FromSource(
            PlcSoftware software, PlcUnitBase into, PlannedNode planned, string project)
        {
            // Already in the project's repo\tmp\: the download brought it there before this ran,
            // and TIA is pointed at it where it landed. There used to be a copy step here, from a
            // mirror of the whole core into tmp\, because pointing TIA at the mirror would have
            // left it holding a file the next Load wanted to replace; with no mirror the file is
            // born where TIA reads it.
            string path = planned.Source;

            PlcExternalSourceSystemGroup sources =
                into == null ? software.ExternalSourceGroup : into.ExternalSourceGroup;

            PlcExternalSource source = null;

            try
            {
                // Before anything is written (audit H09, 2026-12-17): generating from a source
                // writes everything it declares and overwrites each of them unasked, so one that
                // declares more than its node, another name or the other kind is not generated at
                // all, and neither is one whose object the comparison did not include. No folder
                // and no external source is created for a refused entry; the finally below still
                // removes the downloaded file.
                Destination where = Where(planned.Source);
                string name = planned.Node.Base;
                PlcTypeGroup typeRoot = into == null ? (PlcTypeGroup)software.TypeGroup : into.TypeGroup;
                PlcBlockGroup blockRoot = into == null ? (PlcBlockGroup)software.BlockGroup : into.BlockGroup;

                string declared = DownloadGuard.SourceProblem(planned.Source, name, where == Destination.Type);

                if (declared != null) return ImportedNode.Refused(planned, declared);

                bool heldNow = where == Destination.Type
                    ? FoundType(typeRoot, name) != null
                    : FoundBlock(blockRoot, name) != null;

                string appeared = DownloadGuard.AppearedProblem(
                    HeldAtLoad(planned, where == Destination.Type ? Destination.Type : Destination.Block), heldNow, name);

                if (appeared != null) return ImportedNode.Refused(planned, appeared);

                source = sources.ExternalSources.CreateFromFile(Path.GetFileName(path), path);

                PlcExternalSource from = source;

                if (where == Destination.Type)
                {
                    PlcTypeGroup root = typeRoot;
                    PlcTypeUserGroup family = Types(software, into, planned.Folder);
                    PlcTypeGroup destination = (PlcTypeGroup)family ?? root;

                    PlcType elsewhere = destination.Types.Find(name) != null ? null : FoundType(root, name);

                    return Relocated(
                        planned, project, elsewhere != null,
                        backup => elsewhere.Export(new FileInfo(backup), ExportOptions.WithDefaults),
                        () => elsewhere.Delete(),
                        () => Generate(from, family),
                        () => destination.Types.Find(name) != null,
                        Home(elsewhere?.Parent as PlcTypeGroup, root, (group, backup) =>
                            group.Types.Import(new FileInfo(backup), ImportOptions.Override)));
                }
                else
                {
                    PlcBlockGroup root = blockRoot;
                    PlcBlockUserGroup family = Blocks(software, into, planned.Folder);
                    PlcBlockGroup destination = (PlcBlockGroup)family ?? root;

                    PlcBlock elsewhere = destination.Blocks.Find(name) != null ? null : FoundBlock(root, name);

                    return Relocated(
                        planned, project, elsewhere != null,
                        backup => elsewhere.Export(new FileInfo(backup), ExportOptions.WithDefaults),
                        () => elsewhere.Delete(),
                        () => Generate(from, family),
                        () => destination.Blocks.Find(name) != null,
                        Home(elsewhere?.Parent as PlcBlockGroup, root, (group, backup) =>
                            group.Blocks.Import(new FileInfo(backup), ImportOptions.Override)));
                }
            }
            finally
            {
                Remove(source);
                Drop(path);
            }
        }

        /// <summary>
        /// Writes one block or data type, **and puts it in the folder its family names even when
        /// the project already had it somewhere else**.
        ///
        /// **TIA overwrites an object that exists, silently and where it is** - measured on the
        /// VM: no refusal, no message, and the new block in the old block's folder. With nothing
        /// of that name elsewhere, generating into the family's folder is all there is to do, and
        /// that includes the ordinary replace of one already in the right place, still checked by
        /// name afterwards.
        ///
        /// **Found elsewhere, it is taken out first**, because Openness has no move and the name
        /// is unique across a PLC's software: exported, deleted, and generated again where it
        /// belongs. That leaves a moment in which the old object is only a file, so:
        ///
        /// - **If it will not export, nothing is deleted** and it is replaced where it stands, as
        ///   TIA would have done anyway - written, not moved, and the report says why. A know-how
        ///   protected block and an inconsistent one are both refused on the way out.
        /// - **If the new one will not generate, the old one is put back** in the folder it came
        ///   from - a failed download must not cost the project a block it already had. A source
        ///   that generates nothing of that name counts as not generating.
        /// - **If even that fails, the file is kept and named** - in <c>repo\stranded\</c>, where
        ///   it was written in the first place, so no clean-up reaches it. An object nobody can
        ///   find again is the one outcome this must never produce.
        /// </summary>
        private ImportedNode Relocated(
            PlannedNode planned,
            string project,
            bool elsewhere,
            Action<string> export,
            Action delete,
            Action generate,
            Func<bool> arrived,
            Action<string> restore)
        {
            if (!elsewhere)
            {
                generate();

                // Checked rather than trusted from a clean return (audit H08, 2026-12-16): a
                // source whose declared name is not the node's generates something else or
                // nothing, and TIA says nothing. **The limit**: when the family's folder already
                // held an object of that name it is still there whatever the source produced,
                // so this answers yes - telling the two apart needs a before-and-after
                // comparison this does not take.
                if (!arrived())
                    return ImportedNode.Refused(planned, NotProduced(planned));

                return ImportedNode.Went(planned);
            }

            string backup;

            try
            {
                // Asked for inside the try: nowhere to keep the export means it is not taken out.
                backup = Backup(project, planned.Node.Base);
                export(backup);
            }
            catch (Exception exception)
            {
                // **arrived() is not asked here**: the old object was never taken out and TIA
                // replaces it where it stands, so the family's folder never holds it (asking
                // would turn every in-place replace that worked into a refusal), and a search
                // of the whole tree would always find the old one.
                generate();

                return ImportedNode.InPlace(
                    planned,
                    "Replaced where it was rather than moved into " + planned.Folder +
                    ": TIA would not export it to move it. " + exception.Message);
            }

            delete();

            try
            {
                generate();

                if (!arrived())
                    throw new InvalidOperationException(NotProduced(planned));
            }
            catch (Exception exception)
            {
                return PutBack(planned, exception.Message, backup, () => restore(backup));
            }

            Drop(backup);

            return ImportedNode.Moved(planned, planned.From);
        }

        /// <summary>
        /// The one sentence the report gives when a source generated nothing of the node's name,
        /// kept in one place so the paths that check it say the same thing.
        /// </summary>
        private static string NotProduced(PlannedNode planned) =>
            "The source did not produce an object called '" + planned.Node.Base + "'.";

        /// <summary>
        /// How to put an object back into the folder it came from - **that folder**, found before
        /// the delete, and the tree's root when it cannot be told.
        /// </summary>
        private static Action<string> Home<TGroup>(TGroup home, TGroup root, Action<TGroup, string> import)
            where TGroup : class =>
            backup => import(home ?? root, backup);

        private static void Generate(PlcExternalSource source, PlcBlockUserGroup group)
        {
            if (group == null) source.GenerateBlocksFromSource(GenerateBlockOption.KeepOnError);
            else source.GenerateBlocksFromSource(group, GenerateBlockOption.KeepOnError);
        }

        private static void Generate(PlcExternalSource source, PlcTypeUserGroup group)
        {
            if (group == null) source.GenerateBlocksFromSource(GenerateBlockOption.KeepOnError);
            else source.GenerateBlocksFromSource(group, GenerateBlockOption.KeepOnError);
        }

        private void Remove(PlcExternalSource source)
        {
            if (source == null) return;

            string name = Native(() => source.Name) ?? "(unnamed)";

            try
            {
                source.Delete();
            }
            catch (Exception exception)
            {
                // It is a step rather than something to keep; one that will not go is untidy and
                // nothing more, and saying so in the report would bury the object's own outcome.
                // The log is where untidy things go, so the next download is not a surprise.
                _log.Warn("the external source " + name + " was left in the project after generating from it - " + exception.Message);
            }
        }
    }
}
