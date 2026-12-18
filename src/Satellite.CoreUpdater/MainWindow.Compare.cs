using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;

using Core.Config.Validation;
using Core.Repo;

using Satellite.CoreUpdater.Compare;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The comparison part of the window: running the comparison against the core and showing
    /// what it found. The rest of the class is in the other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// Brings the core up to date and holds the project's map against it — the second half
        /// of what *Load* does, and **not a button of its own**: with one Load there is nothing
        /// that wants only this half.
        ///
        /// **The map is read back off disk rather than kept from the last walk.** It is what
        /// lets the window compare a map written yesterday without walking anything, and it is
        /// what exercises the round trip through `repo\project.json` — including its format
        /// guard, which is the one thing standing between an old map and a comparison that reads
        /// it as covering everything.
        ///
        /// **Not on the worker's thread**, and that is worth saying: `TiaWorker` owns the one
        /// thread Openness objects belong to, and none of this touches TIA at all — it reads a
        /// configuration, copies a folder and parses two JSON files. Putting it there would
        /// queue a file copy behind a walk, or a walk behind it, for no reason but habit.
        /// </summary>
        private void Compare()
        {
            string directory = _projectDirectory;

            if (string.IsNullOrWhiteSpace(directory)) return;

            Working(true);
            StatusText.Text = "Reading the core…";

            // On the repository caption, because that is what is being read - and because a map
            // now always compares, so the left caption is holding the counts that walk just
            // produced and this would be the second thing in a row to wipe them.
            RepositorySays("Copying the core's graph into the project and reading it back.");

            Dispatcher dispatcher = Dispatcher;

            // A local core is one file copy and says nothing while it happens; a remote one is
            // three requests on a line that may be slow or refused, and a window that goes quiet
            // is one an operator concludes has died - which this project has paid for once.
            Action<string> progress = text => dispatcher.BeginInvoke(new Action(() => StatusText.Text = text));

            Task.Run(() => Comparison.Run(directory, progress)).ContinueWith(done =>
                dispatcher.BeginInvoke(new Action(() =>
                {
                    Working(false);

                    if (done.Exception != null)
                    {
                        Failed(done.Exception.GetBaseException());
                    }
                    else
                    {
                        _log.Info("compared - " + Comparison.Recorded(done.Result));

                        // What went wrong beside the refresh without changing its answer: the log
                        // is the only place these go, since none is a reason to refuse a comparison.
                        foreach (string note in done.Result?.Core?.Notes ?? new string[0])
                            _log.Warn(note);

                        Show(done.Result);
                    }
                })));
        }

        private void Show(Comparison done)
        {
            if (done == null)
            {
                Told("Nothing came back from the comparison.", "Not compared.");
                return;
            }

            if (done.Result == null)
            {
                // A project that names no core is a fact about the project; a repository that is
                // not on this machine is something to go and fix. The two read alike in one line,
                // so the status line is what tells them apart.
                NoCore(done.Problem, done.NamesCore ? "Not compared." : "No core.");
                return;
            }

            // The scope the *map* covers, which is not always the one the combo boxes show: a
            // comparison is of the map on disk, and that may be yesterday's unit.
            _shown = done;
            _scope = done.Map?.Unit;

            ProjectSays(Captions.Summary(done));
            RepositorySays(Captions.Offered(done));

            Chips(done.Result);
            Project(done.Result);

            RepoChips(done.Result);
            Repository(done.Result);

            // The map's own problems belong here as much as the core's. A comparison is *of* the
            // map on disk, so a folder that would not read while it was walked is a hole in what
            // is on screen right now - and a map always compares, so a comparison that showed
            // only the core's issues would have wiped the walk's a second later.
            List<string> problems = new List<string>();

            if (done.Map?.Problems != null) problems.AddRange(done.Map.Problems);

            if (done.Core.Issues != null)
                foreach (ValidationIssue issue in done.Core.Issues.Issues)
                    problems.Add(issue.Path + ": " + issue.Message);

            Problems(problems.Count == 0 ? null : Captions.Listed(problems));

            // What *Sync folders with core* would act on is exactly what the comparison just
            // found misplaced, so the button is decided here rather than kept in step by hand.
            SyncButton.IsEnabled = !_busy && done.Result.Count(Finding.Misplaced) > 0;

            StatusText.Text = "Compared.";
        }

        /// <summary>
        /// One sentence under the project tree, with both trees emptied.
        ///
        /// **A comparison that did not happen must not leave the last one on screen.** They
        /// describe different moments, and two trees nobody can date is worse than none.
        /// </summary>
        private void Told(string text, string status)
        {
            // Every dead end goes through here, so this is the one place that records what the
            // operator was left looking at - a refusal, a walk that came back with nothing, a
            // core that could not be read.
            _log.Warn(status + " - " + text);

            Scope(text);

            StatusText.Text = status;
        }

        /// <summary>
        /// There is no comparison, and why — **on the repository caption, not the project's.**
        ///
        /// It is a fact about the core: the project names none, the repository is not on this
        /// machine, `remote` is not wired up. Written on the left it would overwrite the counts a
        /// walk had just put there, which are still perfectly true — and since a map now always
        /// compares, that is what an operator mapping a project with no core would see instead of
        /// the answer they asked for.
        ///
        /// **Both trees still go.** They are drawn from a comparison, so with none there is
        /// nothing to draw on either side; only the sentence has a side.
        ///
        /// **What is under the panels is left alone**, unlike <see cref="Told"/>: a walk that
        /// just ran may have left real holes there, and "a map with holes says where they are" is
        /// the rule this whole feature is built on. Everything else that writes that line puts a
        /// caption up first, so nothing stale can reach here from another run.
        /// </summary>
        private void NoCore(string reason, string status)
        {
            Empty(ProjectTree);
            Empty(RepositoryTree);

            _compared = null;
            _shown = null;

            SyncButton.IsEnabled = false;
            DownloadButton.IsEnabled = false;

            RepositorySays(reason);

            StatusText.Text = status;
        }
    }
}
