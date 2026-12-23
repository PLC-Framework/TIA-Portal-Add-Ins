using AddIn.Shared.Adapters;

using Core;

namespace AddIn.Shared.Actions
{
    /// <summary>
    /// Opens the About window.
    ///
    /// That window is a satellite: a separate executable in the framework's install folder,
    /// because a .addin package cannot carry an .exe and TIA loads its parts as assemblies
    /// rather than as files on disk. So this action resolves a path and launches it.
    /// </summary>
    public static class AboutAction
    {
        public const string Title = "About us";

        /// <summary>
        /// Path into the assets\ folder, as "Feature/file.ico". The action names the icon;
        /// the version-specific adapter is what turns it into a real image.
        /// </summary>
        public const string IconPath = "Brand/favicon.ico";

        /// <summary>
        /// File name inside <see cref="InstallPaths.Root"/>. It is the AssemblyName of the
        /// Satellite.About project, so renaming that project breaks this at runtime rather
        /// than at compile time - the two live in different solutions' worth of layers.
        /// </summary>
        public const string ExecutableName = "PLC-Framework.Satellite.About.exe";

        public static void Execute(ITiaNotifier notifier, IProcessLauncher launcher)
        {
            if (notifier == null || launcher == null) return;

            string path = SatelliteLaunch.PathOf(notifier, Title, ExecutableName, ExecutableName);
            if (path == null) return;

            string error = launcher.Start(path);
            SatelliteLaunch.ReportFailure(notifier, Title, ExecutableName, error);
        }
    }
}
