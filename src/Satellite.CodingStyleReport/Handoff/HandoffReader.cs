using System;
using System.Linq;

using Core.Checks;
using Core.Handoff;

using Satellite.CodingStyleReport.Export;

namespace Satellite.CodingStyleReport.Handoff
{
    /// <summary>
    /// Reads the report the Add-In hands over.
    ///
    /// Core does both halves: <see cref="HandoffInput"/> fetches the text, as for the other
    /// satellites, and <see cref="StyleReport"/> reads the document, which it also wrote - one
    /// contract, no second parser.
    /// </summary>
    public static class HandoffReader
    {
        /// <param name="handedOver">
        /// Whether anything arrived at all. A window started by hand gets nothing and says
        /// how to get a report; one that received something it could not read says that
        /// instead - two different sentences for two different situations.
        /// </param>
        /// <param name="problem">Why what arrived could not be used, or null.</param>
        /// <returns>The report, or null.</returns>
        public static StyleReport Read(string[] arguments, out bool handedOver, out string problem)
        {
            string json = HandoffInput.Read(WithoutWorkbooks(arguments), out string unread);

            return Parsed(json, unread, out handedOver, out problem);
        }

        /// <summary>
        /// Whether a report is still on its way.
        ///
        /// **The Add-In opens the window before it starts working**, so the input is
        /// redirected and empty for as long as the check runs. Redirection is the whole
        /// signal: a copy started from Explorer has none, and must show the empty state
        /// rather than wait for something nobody is going to send.
        /// </summary>
        public static bool Expected()
        {
            try
            {
                return Console.IsInputRedirected;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Waits for the report on standard input. **Called on a thread of its own**: this
        /// blocks for as long as the check takes, and the window has to be on screen and
        /// painting while it does.
        /// </summary>
        /// <param name="arrived">
        /// Whether anything came at all. Input closed with nothing in it is the Add-In saying
        /// the check did not finish - it failed, or TIA went down - and that is a different
        /// sentence from a report that could not be read.
        /// </param>
        public static StyleReport Await(out bool arrived, out string problem)
        {
            string json = HandoffInput.FromStandardInput(out string unread);

            return Parsed(json, unread, out arrived, out problem);
        }

        /// <summary>
        /// The report in what was read. **Input that was there and could not be read did arrive**:
        /// answered as nothing, the window would say the check did not finish, or that nobody sent
        /// anything, and the cause would be lost.
        /// </summary>
        /// <param name="unread">Why the input could not be read, or null.</param>
        private static StyleReport Parsed(string json, string unread, out bool arrived, out string problem)
        {
            problem = unread;
            arrived = unread != null || !string.IsNullOrWhiteSpace(json);

            if (unread != null || !arrived) return null;

            // Never throws: a window that opens and says what went wrong beats a process
            // that dies before anything is on screen.
            return StyleReport.FromJson(json, out problem);
        }

        /// <summary>
        /// The arguments without the workbooks. One is never a handoff; App imports it instead.
        /// Read as text here, it would arrive as a report that "could not be read".
        /// </summary>
        private static string[] WithoutWorkbooks(string[] arguments) =>
            arguments?.Where(argument =>
                argument == null ||
                !argument.EndsWith(ReportFile.Extension, StringComparison.OrdinalIgnoreCase)).ToArray();
    }
}
