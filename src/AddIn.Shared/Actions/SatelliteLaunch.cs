using System.IO;

using AddIn.Shared.Adapters;

using Core;

namespace AddIn.Shared.Actions
{
    /// <summary>
    /// What every action that opens a satellite says when it cannot: the install folder is
    /// unknown, the executable is not in it, or it would not start.
    ///
    /// Only the two ends are shared. What goes in between - a payload, a command line, work the
    /// window waits for - is each action's own, and so is the overload of
    /// <see cref="IProcessLauncher"/> it needs.
    /// </summary>
    internal static class SatelliteLaunch
    {
        /// <summary>
        /// The full path of an installed satellite, or null once the operator has been told why
        /// there is none.
        /// </summary>
        /// <param name="satellite">What the satellite is called when talking to the operator.</param>
        public static string PathOf(ITiaNotifier notifier, string title, string satellite, string executable)
        {
            string path = InstallPaths.Tool(executable);

            if (string.IsNullOrEmpty(path))
            {
                notifier.Error(title,
                    "\n\nThe installation folder could not be resolved.\n\n" +
                    $"Set {InstallPaths.RootOverrideVariable} or reinstall the framework.");
                return null;
            }

            // Checked here rather than left to the launcher: "not installed" is the expected
            // failure, and it deserves a message that names the missing path instead of whatever
            // the process API happens to say.
            if (!File.Exists(path))
            {
                notifier.Error(title, $"\n\n{satellite} is not installed.\n\nExpected at:\n{path}");
                return null;
            }

            return path;
        }

        /// <summary>Tells the operator the satellite did not start; says nothing when it did.</summary>
        /// <param name="error">What the launcher answered: null on success.</param>
        public static void ReportFailure(ITiaNotifier notifier, string title, string satellite, string error)
        {
            if (error != null)
                notifier.Error(title, $"\n\n{satellite} could not be started.\n\n{error}");
        }
    }
}
