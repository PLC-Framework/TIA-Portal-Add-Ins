using System;
using System.IO;
using System.Text;

namespace Core.Handoff
{
    /// <summary>
    /// The text the Add-In hands a satellite, before anybody parses it.
    ///
    /// Standard input is the route: nothing is written to disk, nothing needs cleaning up and no
    /// stale handoff survives a crash. A path passed as an argument is the fallback, and how a
    /// satellite is tried without TIA Portal.
    ///
    /// Only the satellites call this. It is in Core because it needs nothing but the framework,
    /// and the Add-In, which loads Core inside TIA Portal, never does.
    /// </summary>
    public static class HandoffInput
    {
        /// <summary>
        /// What was handed over: the first argument that names a file, or standard input. Null
        /// when there was nothing, which is a window started by hand rather than a failure.
        /// </summary>
        /// <param name="problem">Why input that was there could not be read, or null.</param>
        public static string Read(string[] arguments, out string problem)
        {
            problem = null;

            return FromArguments(arguments) ?? FromStandardInput(out problem);
        }

        /// <summary>
        /// Everything on standard input, or null when there is none. **Blocks until the other end
        /// closes it.**
        /// </summary>
        /// <param name="problem">Why input that was there could not be read, or null.</param>
        public static string FromStandardInput(out string problem)
        {
            problem = null;

            // Without this check a satellite started from Explorer would block forever waiting on
            // a console that is never going to send anything.
            if (!Console.IsInputRedirected) return null;

            try
            {
                Stream input = Console.OpenStandardInput();
                if (input == Stream.Null) return null;

                // Deliberately NOT Console.In. That property builds its reader from
                // Console.InputEncoding, which calls GetConsoleCP() - and a satellite is a GUI
                // subsystem process with no console attached, so it fails. The handle itself is
                // perfectly good: measured in a WinExe with a redirected pipe, IsInputRedirected
                // is true and the payload arrives whole through here.
                using (StreamReader reader = new StreamReader(input, new UTF8Encoding(false)))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (Exception exception)
            {
                problem = Unreadable(exception);
                return null;
            }
        }

        /// <summary>What the operator is told when what arrived is no use, whoever found out.</summary>
        public static string Unreadable(Exception exception) =>
            "What TIA Portal sent could not be read: " + exception.Message;

        private static string FromArguments(string[] arguments)
        {
            if (arguments == null) return null;

            foreach (string argument in arguments)
            {
                if (string.IsNullOrWhiteSpace(argument)) continue;

                try
                {
                    if (File.Exists(argument)) return File.ReadAllText(argument);
                }
                catch (Exception)
                {
                    // Unreadable path: fall through to standard input.
                }
            }

            return null;
        }
    }
}
