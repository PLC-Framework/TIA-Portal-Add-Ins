using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Core;
using Core.Repo;
using Core.Repo.Paths;
using Core.Repo.PlcCore;
using Core.Repo.PlcProject;
using Core.Repo.Remote;

namespace Satellite.CoreUpdater.Compare
{
    /// <summary>
    /// The sentences the panels and the line under them say, built from what a comparison or a
    /// map holds - so the window only decides where each one goes.
    /// </summary>
    internal static class Captions
    {
        public static string Summary(Comparison done)
        {
            int all = done.Result.Objects.Count;
            int foreign = done.Result.Count(Finding.NotFromCore);

            return string.Format(
                CultureInfo.CurrentCulture,
                "Project — {0} of {1} objects come from the core",
                all - foreign, all);
        }

        /// <summary>
        /// The line under the core tree: **which core this was, whether it changed, and what is
        /// in it.**
        ///
        /// **Which core comes first**, because it is what the rest of the line is about - and
        /// because until this was written the panel could not say it at all: a local core and a
        /// remote one at a named commit read identically, which is the half-truth this window
        /// has spent six stages refusing everywhere else.
        ///
        /// **Whether it changed is only said when it did.** A remote graph whose hash already
        /// matched is the ordinary Load, and a word about it every time would bury the one Load
        /// where the core moved.
        ///
        /// It is one line, trimmed, whole in the tooltip - what this framework does to any
        /// caption it cannot fit.
        /// </summary>
        public static string Offered(Comparison done)
        {
            string counts = Counted(done.Result);
            string where = done.Core?.Source;

            if (string.IsNullOrWhiteSpace(where)) return counts;

            string cost = Cost(done.Core);

            return "Repository — " + where + (cost == null ? string.Empty : " (" + cost + ")") +
                   " — " + counts.Substring("Repository — ".Length);
        }

        /// <summary>
        /// Whether the Load found the core changed, or null when there is nothing worth saying.
        ///
        /// **A Load brings one file now, the graph**, so what used to be a count of a mirror is
        /// one fact: a remote graph that came down is a core that moved since the last Load,
        /// and that is worth a word; one whose hash already matched is the ordinary case, and
        /// saying so every time would bury the one where it is not. A local graph is copied
        /// every time - it costs nothing - so there is nothing to report either way.
        /// </summary>
        private static string Cost(PlcCoreRefreshResult core)
        {
            RemoteCopyResult fetched = core.Fetched;

            return fetched != null && fetched.Downloaded > 0 ? "core.json updated" : null;
        }

        public static string Counted(PlcCoreComparison result)
        {
            int held = 0;
            int other = 0;

            foreach (PlcCoreNodeState one in result.Repository)
            {
                if (one.State == NodeState.Held) held++;
                else if (one.State == NodeState.AtAnotherVersion) other++;
            }

            string counts = string.Format(
                CultureInfo.CurrentCulture,
                "Repository — {0} current nodes, {1} in the project, {2} at another version",
                result.Repository.Count, held, other);

            // A filtered map cannot say what is missing, and a panel that quietly showed 241
            // absent rows would be answering a question it was never asked.
            return result.AbsentKnown
                ? counts + ", " + result.Absent.Count + " absent"
                : counts + Environment.NewLine + "(the map was filtered, so what is missing is not known from it)";
        }

        /// <summary>
        /// What is waiting in <c>repo\stranded\</c>, as a paragraph of its own, or null when
        /// nothing is.
        ///
        /// **Said on every Load until somebody deals with it**, above anything else under the
        /// panels. Each file there is an export that may be the only copy of an object that is no
        /// longer in the project - a move or a download that took it out and could not put it
        /// back - and the report that named it the first time is gone the moment the window
        /// reloads. It used to sit in <c>repo\tmp\</c> and be cleared by the next run that ended
        /// well; that it survives now is only worth anything if somebody is told it is there.
        ///
        /// **Not one of <see cref="Listed"/>'s lines**: those are things that would not read, and
        /// this is the opposite - something that is there and must not be overlooked.
        /// </summary>
        public static string Stranded(string projectDirectory)
        {
            const int Most = 12;

            IReadOnlyList<string> files = StrandedFiles.In(projectDirectory);

            if (files.Count == 0) return null;

            List<string> lines = new List<string>
            {
                (files.Count == 1 ? "One export" : files.Count + " exports") + " in " +
                RepoPaths.StrandedFor(projectDirectory) +
                " may be the only copy of an object no longer in the project:"
            };

            foreach (string file in files.Take(Most)) lines.Add("    " + System.IO.Path.GetFileName(file));

            if (files.Count > Most) lines.Add("    …and " + (files.Count - Most) + " more");

            lines.Add("Import each one back in TIA Portal, or delete it once its object is back.");

            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>The parts that have something to say, a blank line between each.</summary>
        public static string Paragraphs(params string[] parts)
        {
            string joined = string.Join(
                Environment.NewLine + Environment.NewLine, parts.Where(part => !string.IsNullOrEmpty(part)));

            return joined.Length == 0 ? null : joined;
        }

        /// <summary>
        /// What was found, in the two numbers that matter: everything, and how much of it says
        /// it came from the core. The second is what a comparison has to work with.
        /// </summary>
        public static string Counted(ProjectMap map)
        {
            int all = map.Objects == null ? 0 : map.Objects.Count;
            int core = 0;

            if (map.Objects != null)
                foreach (ProjectObject found in map.Objects)
                    if (found.FromCore) core++;

            return string.Format(
                CultureInfo.CurrentCulture,
                "{0} objects in {1}, {2} of them from the core.{3}",
                all,
                map.Plc + (Places.IsGeneralProgram(map.Unit) ? string.Empty : " / " + map.Unit),
                core,

                // **A filtered map is not a map of the project**, and the heading is where
                // somebody reads the number: "18 objects" under a filter would otherwise be
                // taken for what the PLC holds.
                map.Filter == null ? string.Empty : " Of what was ticked, not of the whole scope.");
        }

        public static string Listed(IReadOnlyList<string> problems)
        {
            const int Most = 12;

            List<string> lines = new List<string> { problems.Count == 1 ? "One thing would not read:" : problems.Count + " things would not read:" };

            for (int i = 0; i < problems.Count && i < Most; i++) lines.Add("    " + problems[i]);

            if (problems.Count > Most) lines.Add("    …and " + (problems.Count - Most) + " more");

            return string.Join(Environment.NewLine, lines);
        }
    }
}
