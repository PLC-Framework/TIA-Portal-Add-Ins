using System;

using Core.Repo;
using Core.Repo.PlcCore;
using Core.Repo.PlcProject;

using Satellite.CoreUpdater.Remote;

namespace Satellite.CoreUpdater.Compare
{
    /// <summary>One comparison, and why there is none when there is not.</summary>
    internal sealed class Comparison
    {
        private Comparison(ProjectMap map, PlcCoreRefreshResult core, PlcCoreComparison result, string problem, bool names)
        {
            Map = map;
            Core = core;
            Result = result;
            Problem = problem;
            NamesCore = names;
        }

        /// <summary>The map as it was read back — which names the scope the panels are of.</summary>
        public ProjectMap Map { get; }

        public PlcCoreRefreshResult Core { get; }

        public PlcCoreComparison Result { get; }

        public string Problem { get; }

        public bool NamesCore { get; }

        public static Comparison Of(ProjectMap map, PlcCoreRefreshResult core, PlcCoreComparison result) =>
            new Comparison(map, core, result, null, true);

        public static Comparison Without(PlcCoreRefreshResult core) =>
            new Comparison(null, core, null, core.Problem, core.NamesCore);

        public static Comparison Failed(string problem) =>
            new Comparison(null, null, null, problem, true);

        /// <summary>
        /// The whole comparison, off the UI thread: the map as it was written, the core as the
        /// project now holds it, and the one held against the other.
        ///
        /// **The map is read back off disk rather than kept from the last walk.** It makes
        /// *Compare* work on a window reopened tomorrow, and it is what exercises the round trip
        /// through `repo\project.json` — including its format guard, which is the one thing that
        /// stands between an old map and a comparison that reads it as covering everything.
        /// </summary>
        public static Comparison Run(string directory, Action<string> progress)
        {
            string problem;
            ProjectMap map = ProjectMapFile.Read(directory, out problem);

            if (map == null)
                return Failed(problem ?? "This project has no map yet. Press Load first.");

            // The GitHub client travels with the window, because `Core` may not hold it: it is
            // loaded inside TIA Portal's process and cannot take `System.Net.Http`. A project
            // with a local core never touches it.
            PlcCoreRefreshResult core = PlcCoreRefresh.Run(directory, new GitHubPlcCore(), progress);

            if (!core.Ready) return Without(core);

            return Of(map, core, PlcCoreComparison.Of(core.Catalog, map));
        }

        /// <summary>
        /// One line for the log: which core it was against, and whether it compared at all.
        ///
        /// **The core's own `Source` is what makes a result datable** - a folder for a local
        /// core, an owner, branch and commit for a remote one - which is the whole reason that
        /// string exists.
        /// </summary>
        public static string Recorded(Comparison done)
        {
            if (done == null) return "nothing came back";

            if (done.Result == null)
                return "not compared - " + (done.Problem ?? (done.NamesCore ? "no result" : "this project names no core"));

            return "against " + (done.Core?.Source ?? "an unnamed core") +
                   ", " + done.Result.Objects.Count + " objects held against " +
                   done.Result.Repository.Count + " core nodes, " +
                   done.Result.Absent.Count + " absent";
        }
    }
}
