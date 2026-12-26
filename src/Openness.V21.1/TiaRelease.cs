namespace Openness
{
    /// <summary>
    /// The TIA Portal version this build is for, V21.1: the only thing the executables that use
    /// this project have to know about it.
    ///
    /// **Constants, so the compiler copies them into the executable**: reading one loads no
    /// assembly, which matters because an executable reads them before Siemens' can be found.
    /// </summary>
    public static class TiaRelease
    {
        /// <summary>As the registry spells it, for <c>OpennessAssemblies.Install</c>.</summary>
        public const string Api = "21.1";

        /// <summary>As the windows and the logs spell it.</summary>
        public const string Name = "V21.1";
    }
}
