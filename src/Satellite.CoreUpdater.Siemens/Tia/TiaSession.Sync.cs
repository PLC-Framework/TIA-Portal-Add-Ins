using System;
using System.IO;
using System.Linq;

using Core;
using Core.Repo;

using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The sync part of the session: moving a misplaced object into the folder its family names.
    /// The rest of the class is in the other `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// **Openness has no move.** All 2,269 types were searched for one - no `Move`, no `Cut`,
        /// no `Reparent`, no `ChangeGroup`, no `Relocate` - so this exports the object, deletes
        /// it, and imports it into the folder its family names. The order is forced rather than
        /// chosen: an object's name is unique across a PLC's software, so the copy cannot go into
        /// its new folder while the original is still in the old one.
        ///
        /// **The export is written in `repo\stranded\` from the start.** Between the delete and
        /// the import the object exists only as that file, so it is born where no clean-up
        /// reaches - it lived in `repo\tmp\` until 2026-09-22, which the next run that ended well
        /// cleared, and so did every V17-V20 Load. Deleted as soon as the object is back in.
        /// </summary>
        public SyncReport Sync(string plc, string unit, SyncPlan plan, Action<string> progress)
        {
            SyncReport report = new SyncReport();

            if (plan == null || plan.Count == 0) return report;

            PlcSoftware software = Plc(plc);

            if (software == null)
            {
                report.Add("This project holds no PLC called '" + plc + "'.");
                return report;
            }

            string wanted = Places.UnitOrNull(unit);
            PlcUnitBase into = null;

            if (wanted != null)
            {
                into = UnitsOf(software)
                    .FirstOrDefault(one => string.Equals(one.Name, wanted, StringComparison.OrdinalIgnoreCase));

                if (into == null)
                {
                    report.Add("'" + plc + "' has no software unit called '" + wanted + "'.");
                    return report;
                }
            }

            string project = AttachedProject?.Path?.DirectoryName;
            int done = 0;

            foreach (MisplacedObject one in plan.Objects)
            {
                done++;

                progress?.Invoke("Moving " + done + " of " + plan.Count + " - " + one.Name);

                report.Add(Moved(software, into, one, project));
            }

            return report;
        }

        private MovedObject Moved(
            PlcSoftware software, PlcUnitBase into, MisplacedObject planned, string project)
        {
            try
            {
                // Named after the object rather than reused like the map's read.xml: a file that
                // is the only copy of something has to be recognisable in the folder it was left
                // in. Asked for before anything is exported, so nowhere to keep it refuses the
                // move while the object is still where it was.
                string file = StrandedFiles.PathFor(project, "move", planned.Name);

                switch (For(planned.Kind))
                {
                    case Destination.Type:
                        return MovedType(software, into, planned, file);

                    case Destination.TagTable:
                        return MovedTable(software, into, planned, file);

                    default:
                        return MovedBlock(software, into, planned, file);
                }
            }
            catch (Exception exception)
            {
                // Everything past the delete is caught inside each of the three, so anything
                // arriving here happened before it: the object is still where it was.
                return MovedObject.Refused(planned, exception.Message);
            }
        }

        private MovedObject MovedBlock(
            PlcSoftware software, PlcUnitBase into, MisplacedObject planned, string file)
        {
            PlcBlockGroup root = into == null ? (PlcBlockGroup)software.BlockGroup : into.BlockGroup;
            PlcBlock block = FoundBlock(root, planned.Name);

            if (block == null) return MovedObject.Refused(planned, "It is no longer in this PLC.");

            PlcBlockUserGroup destination = Blocks(software, into, planned.Family);

            if (destination == null)
                return MovedObject.Refused(planned, "'" + planned.Family + "' is not a folder this can build.");

            // WithDefaults, not None: this is the whole object on its way back in, where the
            // coding-style check's throwaway export is read for one string and deleted.
            block.Export(new FileInfo(file), ExportOptions.WithDefaults);
            block.Delete();

            try
            {
                destination.Blocks.Import(new FileInfo(file), ImportOptions.Override);
            }
            catch (Exception exception)
            {
                return MovedObject.Stranded(planned, exception.Message, file);
            }

            Drop(file);

            return MovedObject.Went(planned);
        }

        private MovedObject MovedType(
            PlcSoftware software, PlcUnitBase into, MisplacedObject planned, string file)
        {
            PlcTypeGroup root = into == null ? (PlcTypeGroup)software.TypeGroup : into.TypeGroup;
            PlcType type = FoundType(root, planned.Name);

            if (type == null) return MovedObject.Refused(planned, "It is no longer in this PLC.");

            PlcTypeUserGroup destination = Types(software, into, planned.Family);

            if (destination == null)
                return MovedObject.Refused(planned, "'" + planned.Family + "' is not a folder this can build.");

            type.Export(new FileInfo(file), ExportOptions.WithDefaults);
            type.Delete();

            try
            {
                destination.Types.Import(new FileInfo(file), ImportOptions.Override);
            }
            catch (Exception exception)
            {
                return MovedObject.Stranded(planned, exception.Message, file);
            }

            Drop(file);

            return MovedObject.Went(planned);
        }

        /// <summary>
        /// A tag table moves the same way, **and here the SimaticML is the only door that
        /// works**: `PlcTagTableComposition.Import` reads SimaticML and refuses the workbook the
        /// core keeps, which is why a download builds a table object by object. What comes out of
        /// a project is SimaticML, so a move needs none of that.
        /// </summary>
        private MovedObject MovedTable(
            PlcSoftware software, PlcUnitBase into, MisplacedObject planned, string file)
        {
            PlcTagTableGroup root = into == null ? (PlcTagTableGroup)software.TagTableGroup : into.TagTableGroup;
            PlcTagTable table = FoundTable(root, planned.Name);

            if (table == null) return MovedObject.Refused(planned, "It is no longer in this PLC.");

            // TIA rebuilds the default table if it is deleted, and it never comes from the core.
            if (table.IsDefault)
                return MovedObject.Refused(planned, "It is the PLC's default tag table.");

            PlcTagTableGroup destination = Tables(root, planned.Family);

            table.Export(new FileInfo(file), ExportOptions.WithDefaults);
            table.Delete();

            try
            {
                destination.TagTables.Import(new FileInfo(file), ImportOptions.Override);
            }
            catch (Exception exception)
            {
                return MovedObject.Stranded(planned, exception.Message, file);
            }

            Drop(file);

            return MovedObject.Went(planned);
        }
    }
}
