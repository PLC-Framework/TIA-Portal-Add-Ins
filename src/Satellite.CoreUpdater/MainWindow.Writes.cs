using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

using Core;
using Core.Repo;
using Core.Repo.PlcCore;
using Core.Repo.PlcCore.Graph;

using Satellite.CoreUpdater.Download;
using Satellite.CoreUpdater.Sync;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The writing part of the window: downloading the ticked blocks into the project and
    /// putting a misplaced object back where its family says. The rest of the class is in the
    /// other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// Works out what the ticked blocks would do to the project, asks whenever it would meet
        /// anything the project already has, and only then writes.
        ///
        /// **The plan is made before anything is opened.** It is pure, so what the operator is
        /// shown and what the import then does come from the same answer rather than from two
        /// walks that could disagree.
        ///
        /// **A download that meets nothing the project has goes straight in**: there is nothing
        /// to overwrite and nothing to decide, and a window asking to confirm a list of imports
        /// is one the operator learns to click through - which is the habit the other case
        /// cannot afford.
        /// </summary>
        private void DownloadClicked(object sender, RoutedEventArgs e)
        {
            if (_shown?.Core?.Catalog == null || _compared == null || _worker == null) return;

            List<string> chosen = Picked();

            if (chosen.Count == 0) return;

            DownloadPlan plan = DownloadPlan.Of(_shown.Core.Catalog, _compared, chosen);

            if (plan.Nodes.Count == 0)
            {
                Told("Nothing to download: the core has none of what was ticked.", "Nothing to do.");
                return;
            }

            if (plan.Collides)
            {
                plan = DownloadWindow.Ask(this, plan);

                if (plan == null)
                {
                    StatusText.Text = "Cancelled.";
                    return;
                }
            }

            string plc = _shown.Map?.Plc;
            string unit = _shown.Map?.Unit;
            string directory = _projectDirectory;
            string readAt = _shown.Core.Fetched?.Commit;

            Download(plan, plc, unit, directory, readAt);
        }

        /// <summary>Prepares the screen and brings the sources of what the import will write.</summary>
        private void Download(DownloadPlan plan, string plc, string unit, string directory, string readAt)
        {
            Working(true);
            DownloadButton.IsEnabled = false;
            StatusText.Text = "Bringing the sources…";

            _notice = string.Empty;
            Problems(null);
            ProjectSays("Writing " + plan.Nodes.Count + " objects into the project.");

            List<Node> needed = DownloadFlow.Needed(plan);

            Dispatcher dispatcher = Dispatcher;
            Action<string> progress = text => dispatcher.BeginInvoke(new Action(() => StatusText.Text = text));

            // Off the UI thread and off the worker's: this is a folder copy or a few requests,
            // and neither is an Openness call - the worker's thread is the one Openness objects
            // belong to, and a download queued behind it would wait on nothing.
            Task.Run(() => DownloadFlow.Sources(directory, needed, progress)).ContinueWith(done =>
                dispatcher.BeginInvoke(new Action(() => Fetched(done, plan, plc, unit, readAt))));
        }

        /// <summary>
        /// Handles what the sources came to: stops when they did not all come down, and otherwise
        /// posts the import to the worker.
        /// </summary>
        private void Fetched(Task<PlcCoreSourcesResult> done, DownloadPlan plan, string plc, string unit, string readAt)
        {
            if (done.Exception != null)
            {
                Working(false);
                Failed(done.Exception.GetBaseException());
                return;
            }

            PlcCoreSourcesResult sources = done.Result;

            if (!sources.Ready)
            {
                Working(false);
                Told(DownloadFlow.NotFetched(sources), "Not imported.");
                return;
            }

            string moved = DownloadFlow.CoreMoved(readAt, sources.Commit);

            if (moved != null) _notice = moved;

            StatusText.Text = "Importing…";

            _worker.Post(
                session => session.Import(plc, unit, plan, Say),
                // Logged from the notice the window just composed rather than from the report
                // again: it is the same account, already worded for a person, and the one thing
                // the reload that follows is about to take off the screen.
                report => { Working(false); Wrote(report, plan, plc, unit); _log.Info("imported - " + _notice); },
                exception =>
                {
                    Working(false);
                    Failed(exception);
                });
        }

        private void Wrote(ImportReport report, DownloadPlan plan, string plc, string unit)
        {
            if (report == null)
            {
                Told("Nothing came back from the import.", "Not imported.");
                return;
            }

            string summary = DownloadFlow.Summary(report, plan);

            _notice = DownloadFlow.Notice(summary, _notice, report);

            // The comparison on screen described the project as it was a moment ago, and it no
            // longer does. Told empties both trees; the reload straight after fills them from
            // the project as it is now.
            Told(summary, DownloadFlow.Status(report));

            Again(plc, unit);
        }

        /// <summary>
        /// Moves every object the comparison found in a folder its family does not name.
        ///
        /// **It acts on exactly the rows the panel above it shows as misplaced**, which is why
        /// the plan comes out of the comparison rather than being worked out again: two answers
        /// to one question would eventually move something the tree called correct.
        ///
        /// **It asks first, and it is the second prompt in this window.** A move is an export, a
        /// delete and an import — Openness has no move at all — so for a moment the object exists
        /// only as a file, and that is worth saying before it happens rather than afterwards.
        /// </summary>
        private void SyncClicked(object sender, RoutedEventArgs e)
        {
            if (_compared == null || _shown == null || _worker == null) return;

            SyncPlan plan = SyncPlan.Of(_compared);

            if (plan.Count == 0)
            {
                Told("Nothing is in the wrong folder.", "Nothing to do.");
                return;
            }

            if (!Agreed(plan))
            {
                StatusText.Text = "Cancelled.";
                return;
            }

            string plc = _shown.Map?.Plc;
            string unit = _shown.Map?.Unit;

            Working(true);
            SyncButton.IsEnabled = false;
            StatusText.Text = "Moving…";

            _notice = string.Empty;
            Problems(null);
            ProjectSays("Moving " + plan.Count + " objects into the folders the core names.");

            _worker.Post(
                session => session.Sync(plc, unit, plan, Say),
                report => { Working(false); Synced(report, plan, plc, unit); _log.Info("moved - " + _notice); },
                exception =>
                {
                    Working(false);
                    Failed(exception);
                });
        }

        /// <summary>Asks before moving, with the question <see cref="SyncFlow.Question"/> words.</summary>
        private static bool Agreed(SyncPlan plan)
        {
            return MessageBox.Show(
                SyncFlow.Question(plan),
                Product.Title + " - Sync folders with core",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Warning) == MessageBoxResult.OK;
        }

        private void Synced(SyncReport report, SyncPlan plan, string plc, string unit)
        {
            if (report == null)
            {
                Told("Nothing came back from the move.", "Not moved.");
                return;
            }

            string summary = SyncFlow.Summary(report, plan);

            _notice = SyncFlow.Notice(summary, report);

            Told(summary, SyncFlow.Status(report));

            Again(plc, unit);
        }
    }
}
