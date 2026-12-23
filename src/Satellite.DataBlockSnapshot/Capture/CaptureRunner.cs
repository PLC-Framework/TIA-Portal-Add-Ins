using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

using Core.Exports;
using Core.Logging;

using S7PlcWebserverApi;

using Satellite.DataBlockSnapshot.Export;

namespace Satellite.DataBlockSnapshot.Capture
{
    /// <summary>How one data block ended up.</summary>
    public enum CaptureOutcome
    {
        Pending,
        Working,
        Written,
        Missing,
        Failed,
        Cancelled
    }

    /// <summary>Progress for one block, as the window shows it.</summary>
    public sealed class CaptureProgress
    {
        public CaptureProgress(string dataBlock, CaptureOutcome outcome, string detail)
        {
            DataBlock = dataBlock;
            Outcome = outcome;
            Detail = detail;
        }

        public string DataBlock { get; }
        public CaptureOutcome Outcome { get; }
        public string Detail { get; }
    }

    public sealed class CaptureSettings
    {
        public string Address { get; set; }
        public string User { get; set; }
        public string Password { get; set; }
        public string Folder { get; set; }
        public TimeSpan Timeout { get; set; }
        public IReadOnlyList<string> DataBlocks { get; set; }

        /// <summary>
        /// The SHA-256 fingerprint trusted for this CPU's certificate, or null when none is yet.
        /// Null is not "accept anything": the client refuses, and the caller asks the operator.
        /// </summary>
        public string Fingerprint { get; set; }
    }

    /// <summary>
    /// Reads the chosen data blocks and writes one workbook per block.
    ///
    /// Synchronous, and meant to be called from a background thread: PlcClient blocks,
    /// and a capture runs for tens of seconds. Progress comes back through IProgress, which
    /// marshals to the UI thread on its own.
    /// </summary>
    public static class CaptureRunner
    {
        /// <param name="authenticated">
        /// Called once, on this thread, the moment the CPU has accepted the credentials -
        /// and never if it has not. That distinction is the whole point: it is what lets
        /// the caller remember a password only when it is known to be the right one. It is
        /// handed the fingerprint the CPU presented, which is the one that was trusted to get
        /// this far, so the caller can remember the certificate on the same terms. The runner
        /// itself stays ignorant of what the caller does with the news.
        /// </param>
        /// <param name="log">
        /// Where each block's outcome is recorded, with the counts the window has no room for.
        /// **The settings carry the password, and nothing here ever hands it to the log** - the
        /// address and the user are what a line needs to say which CPU it was, and the log's own
        /// masking is a second line of defence rather than the first.
        /// </param>
        public static void Run(
            CaptureSettings settings,
            IProgress<CaptureProgress> progress,
            CancellationToken cancellation,
            Action<string> authenticated = null,
            Log log = null)
        {
            Log said = log ?? Log.Nothing();

            using (PlcClient client = new PlcClient(
                       settings.Address, settings.User, settings.Password, settings.Timeout,
                       settings.Fingerprint))
            {
                client.Login();
                said.Info("logged in to " + settings.Address + " as " + settings.User +
                          ", certificate " + client.PresentedFingerprint);

                authenticated?.Invoke(client.PresentedFingerprint);

                // One call, before anything long starts. The block names came out of a TIA
                // project and the operator may be pointing at a different CPU entirely;
                // saying so up front beats discovering it one failed block at a time.
                HashSet<string> present = new HashSet<string>(
                    client.ListDataBlocks(), StringComparer.OrdinalIgnoreCase);

                said.Info(present.Count + " data blocks on the CPU");

                foreach (string block in settings.DataBlocks)
                {
                    // Cancellation is checked between blocks. Inside one, the work is a
                    // browse and a batched read that finish in seconds.
                    if (cancellation.IsCancellationRequested)
                    {
                        said.Info(block + " - cancelled before it was read");
                        progress?.Report(new CaptureProgress(block, CaptureOutcome.Cancelled, "Cancelled."));
                        continue;
                    }

                    if (!present.Contains(block))
                    {
                        said.Warn(block + " - not on this CPU, nothing written");
                        progress?.Report(new CaptureProgress(
                            block, CaptureOutcome.Missing, "Not present on this CPU."));
                        continue;
                    }

                    CaptureOne(client, settings, block, progress, said);
                }
            }
        }

        private static void CaptureOne(
            PlcClient client,
            CaptureSettings settings,
            string block,
            IProgress<CaptureProgress> progress,
            Log said)
        {
            progress?.Report(new CaptureProgress(block, CaptureOutcome.Working, "Reading..."));

            try
            {
                DateTime started = DateTime.Now;

                BrowseResult browse = client.BrowseDb(block);
                if (browse.Variables.Count == 0)
                {
                    said.Warn(block + " - browsed, no readable variables, nothing written");
                    progress?.Report(new CaptureProgress(
                        block, CaptureOutcome.Failed, "The block holds no readable variables."));
                    return;
                }

                List<string> paths = new List<string>(browse.Variables.Count);
                foreach (PlcVariable variable in browse.Variables) paths.Add(variable.Path);

                IReadOnlyList<PlcValue> values = client.Read(paths);
                DateTime finished = DateTime.Now;

                Snapshot snapshot = Snapshot.Create(
                    settings.Address, block, started, finished, browse, values);

                // Nothing is written unless the block was read whole. A file that is
                // missing variables but looks like any other capture is worse than no
                // file: months later nobody can tell the difference.
                if (snapshot.Truncated || snapshot.FailedCount > 0)
                {
                    said.Warn(block + " - " + Counted(snapshot) + " - " + Why(snapshot));
                    progress?.Report(new CaptureProgress(block, CaptureOutcome.Failed, Why(snapshot)));
                    return;
                }

                string target = ExportPath.Unique(
                    settings.Folder, ExportFile.NameFor(settings.Address, block, started));

                XlsxExporter.Write(snapshot, target);

                // The whole path, where the window shows only the file name: this line is read
                // when somebody is looking for the workbook, not while the folder is on screen.
                said.Info(block + " - " + Counted(snapshot) + " - written to " + target);

                progress?.Report(new CaptureProgress(
                    block,
                    CaptureOutcome.Written,
                    string.Format(
                        "{0:N0} variables in {1:N1} s  ->  {2}",
                        snapshot.Rows.Count,
                        snapshot.Duration.TotalSeconds,
                        System.IO.Path.GetFileName(target))));
            }
            catch (PlcCertificateException exception)
            {
                // The certificate changed after the login: the connection is not the one that was
                // trusted, which is the connection's problem and not this block's. Rethrown, so
                // the capture stops instead of every block left failing in the same way.
                said.Warn(block + " - " + exception.Message + " - nothing written, capture stopped");
                progress?.Report(new CaptureProgress(
                    block, CaptureOutcome.Failed, "Stopped: the PLC's certificate changed."));
                throw;
            }
            catch (PlcException exception)
            {
                // The CPU's own refusal, which is the reason and needs no stack: every one of
                // them comes up through the same few lines of PlcClient.
                said.Warn(block + " - " + exception.GetType().Name + ": " + exception.Message + " - nothing written");
                progress?.Report(new CaptureProgress(block, CaptureOutcome.Failed, exception.Message));
            }
            catch (Exception exception)
            {
                // Anything else - a workbook that would not write, above all - is the case the
                // stack is for.
                said.Failed(block + " - nothing written", exception);
                progress?.Report(new CaptureProgress(block, CaptureOutcome.Failed, exception.Message));
            }
        }

        /// <summary>What a block's read came to, in the three numbers a failed capture is judged by.</summary>
        private static string Counted(Snapshot snapshot)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} browsed{1}, {2} read, {3} failed, {4:0.0} s",
                snapshot.Rows.Count,
                snapshot.Truncated ? " (stopped at a limit)" : string.Empty,
                snapshot.Rows.Count - snapshot.FailedCount,
                snapshot.FailedCount,
                snapshot.Duration.TotalSeconds);
        }

        private static string Why(Snapshot snapshot)
        {
            if (snapshot.Truncated)
                return "Not written: the browse stopped at a limit, so variables are missing.";

            return string.Format(
                "Not written: {0:N0} of {1:N0} variables could not be read.",
                snapshot.FailedCount, snapshot.Rows.Count);
        }
    }
}
