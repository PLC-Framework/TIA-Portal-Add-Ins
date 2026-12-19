using System;
using System.IO;
using System.Linq;

using Core;
using Core.Repo;
using Core.Repo.Paths;

using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The import part of the session: writing a download plan into the project, one node at a
    /// time, through the project's `repo\tmp\` folder. The rest of the class is in the other
    /// `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        public ImportReport Import(string plc, string unit, DownloadPlan plan, Action<string> progress)
        {
            ImportReport report = new ImportReport();

            if (plan == null || plan.Nodes.Count == 0) return report;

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

            string scratch = Workspace(report.Add);

            if (scratch == null) return report;

            string project = AttachedProject?.Path?.DirectoryName;
            int done = 0;

            try
            {
                foreach (PlannedNode one in plan.Nodes)
                {
                    done++;

                    progress?.Invoke("Importing " + done + " of " + plan.Nodes.Count + " - " + one.Node.Base);

                    // A dependency already at the version the core stands behind. Reported rather
                    // than left out, so the counts can be read against what was asked for.
                    if (one.Action == DownloadAction.Skip)
                    {
                        report.Add(ImportedNode.Left(one));
                        continue;
                    }

                    report.Add(One(software, into, one, project));
                }
            }
            finally
            {
                // The sources this download brought, and nothing else: an export that may be an
                // object's only copy is never in here - see StrandedFiles.
                Clear(scratch);
            }

            return report;
        }

        private ImportedNode One(PlcSoftware software, PlcUnitBase into, PlannedNode planned, string project)
        {
            // Checked rather than trusted: an import started without its sources brought down
            // would otherwise fail inside CreateFromFile with a message naming nothing.
            if (string.IsNullOrWhiteSpace(planned.Source) || !File.Exists(planned.Source))
                return ImportedNode.Refused(planned, "Its source was not brought down from the core: " + planned.Source);

            try
            {
                switch (Where(planned.Source))
                {
                    case Destination.TagTable:
                        return TagTable(software, into, planned, project);

                    case Destination.Block:
                    case Destination.Type:
                        return FromSource(software, into, planned, project);
                }

                return ImportedNode.Refused(
                    planned, "Nothing here knows what to do with a " + Path.GetExtension(planned.Source) + " file.");
            }
            catch (Exception exception)
            {
                // Know-how protected, in use, inconsistent, or a source TIA will not take. One
                // object that would not go in, not the end of a download of thirty.
                return ImportedNode.Refused(planned, exception.Message);
            }
        }

        /// <summary>
        /// Where a source is put before TIA reads it: the project's own <c>repo\tmp\</c>, which
        /// exists for exactly this. Inside the project rather than in %TEMP% for the reason the
        /// coding-style check already records - what is in these files is somebody's source code.
        /// </summary>
        private string Workspace(Action<string> problem)
        {
            string folder = RepoPaths.TmpFor(AttachedProject?.Path?.DirectoryName);

            if (folder == null)
            {
                problem("This project has no folder, so there is nowhere to put a source.");
                return null;
            }

            try
            {
                Directory.CreateDirectory(folder);
                return folder;
            }
            catch (Exception exception)
            {
                problem("The scratch folder could not be made: " + exception.Message);
                return null;
            }
        }

        private void Clear(string folder)
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception exception)
            {
                // The next run reuses it - but what is left in it is sources out of the core,
                // beside the project's own folder, and the log is the only place that knows.
                _log.Warn("the scratch folder " + folder + " could not be cleared - " + exception.Message);
            }
        }
    }
}
