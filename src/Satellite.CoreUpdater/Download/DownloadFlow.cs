using System;
using System.Collections.Generic;
using System.Globalization;

using Core.Repo;
using Core.Repo.PlcCore;
using Core.Repo.PlcCore.Graph;

using Satellite.CoreUpdater.Remote;

namespace Satellite.CoreUpdater.Download
{
    /// <summary>
    /// What a download does off the screen - which sources it brings, and the sentences it says
    /// before and after the import - so the window only decides when each one happens and where
    /// it goes.
    /// </summary>
    internal static class DownloadFlow
    {
        /// <summary>
        /// Only what the import will write. A skipped entry is one the project keeps as it is,
        /// and bringing its source would be a request - remotely, one of sixty an hour without
        /// a token - for a file nothing reads.
        /// </summary>
        public static List<Node> Needed(DownloadPlan plan)
        {
            List<Node> needed = new List<Node>();

            foreach (PlannedNode one in plan.Nodes)
                if (one.Action != DownloadAction.Skip) needed.Add(one.Node);

            return needed;
        }

        /// <summary>
        /// Brings the sources of <paramref name="needed"/> into the project folder. It is
        /// synchronous and touches no window: the caller decides which thread it runs on.
        /// </summary>
        public static PlcCoreSourcesResult Sources(string directory, List<Node> needed, Action<string> progress) =>
            PlcCoreRefresh.Sources(directory, needed, new GitHubPlcCore(), progress);

        /// <summary>
        /// What the operator is told when the sources did not all come down.
        ///
        /// **All of them, or none of it.** An import missing a source is one whose dependency may
        /// never arrive, and the object that needed it would fail to build as the import's fault
        /// rather than the download's. Nothing has been written yet, so stopping here costs the
        /// project nothing.
        /// </summary>
        public static string NotFetched(PlcCoreSourcesResult sources) =>
            "Nothing was imported: the core's sources did not all come down. " +
            (sources.Refusal ?? string.Join(" ", sources.Problems));

        /// <summary>
        /// The notice that the core moved between the Load and the download, or null when it did
        /// not.
        ///
        /// The head is the source of truth, and a core that moved since the Load is still imported
        /// from it - but not in silence: what is on screen was compared against another commit,
        /// and the reload after the import is what brings the two back together.
        /// </summary>
        public static string CoreMoved(string readAt, string commit)
        {
            if (!string.IsNullOrEmpty(readAt) && !string.IsNullOrEmpty(commit) &&
                !string.Equals(readAt, commit, StringComparison.OrdinalIgnoreCase))
            {
                return "The core moved since it was loaded - compared at " + Short(readAt) +
                       ", imported from " + Short(commit) + ".";
            }

            return null;
        }

        private static string Short(string commit) =>
            string.IsNullOrEmpty(commit) ? "?" : (commit.Length <= 7 ? commit : commit.Substring(0, 7));

        public static string Summary(ImportReport report, DownloadPlan plan) =>
            string.Format(
                CultureInfo.CurrentCulture,
                "{0} of {1} went in{2}, {3} left as they were, {4} refused.",
                report.Imported,
                plan.Nodes.Count - report.Skipped,
                report.Moved == 0
                    ? string.Empty
                    : string.Format(CultureInfo.CurrentCulture, " ({0} moved into their family's folder)", report.Moved),
                report.Skipped,
                report.Failed);

        /// <summary>
        /// The account the window keeps after the import: the summary, then what was said before
        /// it started and what did not go in.
        /// </summary>
        public static string Notice(string summary, string earlier, ImportReport report)
        {
            List<string> lines = new List<string> { summary };

            // Said before the import started - that the core moved since it was loaded - and it
            // outlives the import for the same reason the summary does: the reload that follows
            // rewrites everything else on screen.
            if (!string.IsNullOrEmpty(earlier)) lines.Add("    " + earlier);

            foreach (string problem in report.Problems) lines.Add("    " + problem);

            // What did not go in, and what went in and is still not as asked - a block replaced
            // where it stood because TIA would not export it to move it.
            foreach (ImportedNode one in report.Results)
                if (one.Problem != null) lines.Add("    " + one.Name + ": " + one.Problem);

            return string.Join(Environment.NewLine, lines);
        }

        public static string Status(ImportReport report) =>
            report.Failed > 0 ? "Imported, with refusals." : "Imported.";
    }
}
