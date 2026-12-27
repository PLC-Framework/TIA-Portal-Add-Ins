using Core.Logging;

namespace AddIn
{
    /// <summary>
    /// The V21.1-only part of the controller: the TIA version it was built for and the log it
    /// writes to. The rest is in <c>src/AddIn.Siemens/AddInController.cs</c>, which every
    /// version project compiles.
    /// </summary>
    public partial class AddInController
    {
        /// <summary>
        /// Which TIA version this Add-In was built for, which decides the executable a
        /// version-specific satellite is launched from.
        ///
        /// **A literal, because no Siemens API answers it** - neither `TiaPortal` nor the
        /// whole `Siemens.Engineering.AddIn` namespace exposes the running version. The one
        /// thing that knows is the project this file is compiled in.
        /// </summary>
        private const string TiaVersion = "V21.1";

        /// <summary>
        /// The log every click of this Add-In writes to - one per TIA version, because the
        /// Add-Ins are packages TIA loads apart, where the core updater's executables are one
        /// application built once per version and share a file.
        /// </summary>
        private const string LogName = LogPaths.AddInV21_1;
    }
}
