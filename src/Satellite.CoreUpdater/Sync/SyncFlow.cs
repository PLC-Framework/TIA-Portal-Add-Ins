using System;
using System.Collections.Generic;
using System.Globalization;

using Core.Repo;

namespace Satellite.CoreUpdater.Sync
{
    /// <summary>
    /// The sentences the folder sync says before and after the move, built from the plan and the
    /// report - so the window only decides where each one goes.
    /// </summary>
    internal static class SyncFlow
    {
        /// <summary>
        /// Says what would move, and says what a move is.
        ///
        /// **Every object is named, up to a point.** "12 objects will be moved" is not something
        /// anybody can check; a list of names against their destinations is. Past twenty the
        /// list stops being read, so it stops.
        /// </summary>
        public static string Question(SyncPlan plan)
        {
            const int Most = 20;

            List<string> lines = new List<string>
            {
                plan.Count == 1
                    ? "One object is not in the folder its family names:"
                    : plan.Count + " objects are not in the folders their families name:",
                string.Empty
            };

            for (int i = 0; i < plan.Objects.Count && i < Most; i++)
            {
                MisplacedObject one = plan.Objects[i];

                lines.Add("    " + one.Name + "   " + one.From + "  ->  " + one.Family);
            }

            if (plan.Count > Most) lines.Add("    …and " + (plan.Count - Most) + " more");

            lines.Add(string.Empty);
            lines.Add(
                "Openness cannot move an object, so each one is exported, deleted and imported " +
                "into its new folder. Anything that will not go back in is left as a file and " +
                "named here afterwards.");

            return string.Join(Environment.NewLine, lines);
        }

        public static string Summary(SyncReport report, SyncPlan plan) =>
            string.Format(
                CultureInfo.CurrentCulture,
                "{0} of {1} moved, {2} did not.", report.Moved, plan.Count, report.Failed);

        /// <summary>The account the window keeps after the move: the summary, then what did not go.</summary>
        public static string Notice(string summary, SyncReport report)
        {
            List<string> lines = new List<string> { summary };

            foreach (string problem in report.Problems) lines.Add("    " + problem);

            foreach (MovedObject one in report.Results)
                if (!one.Done) lines.Add("    " + one.Name + ": " + one.Problem);

            return string.Join(Environment.NewLine, lines);
        }

        public static string Status(SyncReport report) =>
            report.Stranded > 0
                ? "Moved, and " + report.Stranded + " left as files."
                : report.Failed > 0 ? "Moved, with refusals." : "Moved.";
    }
}
