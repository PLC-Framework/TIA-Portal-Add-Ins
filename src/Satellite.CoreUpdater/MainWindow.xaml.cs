using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

using Core;
using Core.Logging;
using Core.Repo;
using Core.Repo.Local;
using Core.Repo.PlcCore;
using Core.Repo.PlcCore.Graph;
using Core.Repo.PlcProject;

using Openness.Shared;

using Satellite.CoreUpdater.Compare;
using Satellite.CoreUpdater.Tia;

using UI.Openness;
using UI.Shared;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// Says which TIA Portal this window is attached to, lets the operator pick a PLC and a
    /// software unit, and writes what that scope holds into <c>repo\project.json</c>.
    ///
    /// **It opens before the attach finishes**, which is the lesson the coding-style report
    /// already paid for: work that takes a noticeable moment behind a window that is not
    /// there yet reads as an application that failed to start.
    ///
    /// **Nothing here touches TIA Portal directly.** Every call goes through
    /// <see cref="TiaWorker{TSession}"/>, which owns the one thread the session belongs to, and every
    /// answer comes back on this one.
    /// </summary>
    public partial class MainWindow : Window
    {
        /// <summary>How many children of `FilterPanel` are its headings rather than its rows.</summary>
        private const int HeadingCount = 2;

        private readonly List<KindRow> _rows = new List<KindRow>();
        private readonly List<CheckBox> _chips = new List<CheckBox>();
        private readonly List<CheckBox> _repoChips = new List<CheckBox>();
        private readonly List<Pick> _picks = new List<Pick>();
        private readonly AttachWindowSize _size;

        private PlcCoreComparison _compared;

        /// <summary>The comparison on screen, kept whole: a download needs its catalogue too.</summary>
        private Comparison _shown;

        /// <summary>The unit the compared map covers, which names the project tree's root.</summary>
        private string _scope;

        private TiaWorker<ITiaSession> _worker;
        private string _projectDirectory;
        private string _plc;
        private string _unit;
        private bool _filling;
        private bool _busy;

        /// <summary>
        /// Whether the status line is currently holding a complaint about the tick boxes, so
        /// that clearing it puts back "Ready." rather than leaving the complaint on screen
        /// beside a button that now works.
        /// </summary>
        private bool _complaining;

        /// <summary>
        /// Whether a whole column of tick boxes is being set at once, so the handler on each of
        /// them does not rebuild a tree that is about to be rebuilt anyway.
        /// </summary>
        private bool _settling;

        /// <summary>
        /// Whether this window holds its project's guard. One process, one window, one claim:
        /// `SingleInstance` keeps a single mutex, and a second claim would drop the first.
        /// </summary>
        private bool _claimed;

        /// <summary>
        /// What the last import or move did, kept above whatever else is under the panels.
        ///
        /// **Because a write is followed by a reload that replaces everything else on screen.**
        /// It has to — the project is not what the comparison described any more — so without
        /// this the one thing the operator most needs to read, what went in and what refused,
        /// would be the first thing to go. Cleared when the next write starts, or by a Reload
        /// somebody asked for themselves.
        /// </summary>
        private string _notice = string.Empty;

        private Log _log = Log.Nothing();

        public MainWindow()
        {
            InitializeComponent();

            _size = new AttachWindowSize(this);
            Attach.AttachRequested += AttachChosen;

            Title = Product.Title + " - Core updater";
            StatusText.Text = "Starting…";

            // Out of the middle of the screen, where TIA centres the dialog in which it asks
            // whether this may access the project: over it, the two would wait for each other.
            _size.Corner();
        }

        /// <summary>The worker is handed over once the application has built it.</summary>
        public void Uses(TiaWorker<ITiaSession> worker)
        {
            _worker = worker;
        }

        /// <summary>
        /// Where this window records what it read and what it wrote.
        ///
        /// **Handed in rather than opened here**, because the log is older than the window:
        /// the application opens it before the resolver has found Openness, which is the part
        /// of a bad run that used to vanish when somebody closed the window. A window nobody
        /// hands one to keeps <see cref="Log.Nothing"/> and behaves exactly as before.
        /// </summary>
        public void Records(Log log)
        {
            _log = log ?? Log.Nothing();
        }

        /// <summary>
        /// Which TIA version this executable was built for, shown beside the title.
        ///
        /// **Because the two windows are otherwise identical**: one binary per version is
        /// what Openness forces, and an operator with both installed has no way to tell from
        /// looking which one they opened - or which one an Add-In opened for them.
        /// </summary>
        public void Badge(string tiaVersion)
        {
            Header.Badge = tiaVersion;
        }

        /// <summary>What the window shows while the attach is still running.</summary>
        public void ShowWaiting(string project)
        {
            Attach.ShowWaiting(project);

            StatusText.Text = string.Empty;
        }

        /// <summary>The answer to the attach, whichever of the three it is.</summary>
        public void Arrived(TiaAttachment attachment, string plc, string unit)
        {
            // Kept, because the operator may pick an instance out of the failure panel and
            // arrive back here - at which point this needs to know what to fill in again.
            _plc = plc;
            _unit = unit;

            if (attachment == null)
            {
                _log.Error("attach - nothing came back");
                Refused(TiaAttachment.Failed("Nothing came back from the attach."));
                return;
            }

            if (!attachment.Attached)
            {
                // The reason and where the resolver looked, which is the half that used to be
                // on screen only and gone the moment the window closed.
                _log.Warn("attach refused - " + attachment.Problem);
                Refused(attachment);
                return;
            }

            // Before anything is shown or read: a second window on a project that already has
            // one gives way here, having done nothing but attach. Before it is grown, too - a
            // window about to close has no business taking the screen first.
            if (!Claimed(attachment)) return;

            // TIA has answered, so its confirmation dialog is gone and the panels can have the
            // room they need.
            _size.Grow(AttachSize.Attached, 1180, 860, 880, 560);

            _projectDirectory = attachment.ProjectDirectory;

            // From here every line carries the project, and this one carries the path once.
            _log.About(attachment.ProjectName, attachment.ProjectDirectory);

            // A second attempt succeeding has to clear the first one's refusal, or the window
            // shows a project and the reason it could not be reached at the same time.
            Attach.Hide();
            AttachedPanel.Visibility = Visibility.Visible;

            Header.Subtitle = string.IsNullOrWhiteSpace(attachment.ProjectName)
                ? "(no project open)"
                : attachment.ProjectName;

            // A project that was never saved is attached and still unusable here: the map is
            // written into the project's own folder, and there is no folder to write into.
            if (!attachment.HasProjectFolder)
            {
                ProjectSays("This project has not been saved, so it has no folder - and the map is " +
                     "written inside it. Save the project and open this window again.");
                LoadButton.IsEnabled = false;
                StatusText.Text = "Attached, with nowhere to write.";
                return;
            }

            ProjectSays(attachment.ProjectDirectory);
            StatusText.Text = "Reading the PLCs…";

            Plcs(plc, unit);
        }

        /// <summary>
        /// **One window per project** — the guard that was deferred until this window could
        /// change anything, and it now can: it imports blocks and moves them between folders.
        /// Two windows over one project would each compare a map the other is about to make
        /// stale, and both write the same `repo\project.json`, the same `repo\core.json` and the
        /// same `repo\tmp\` - where a download's sources wait and a move keeps its only copy. That is the config editor's reason for its
        /// own guard — two windows over one document lose each other's changes in silence —
        /// with a project in place of a file.
        ///
        /// **Keyed on the project the attach found, not on the process that launched this.**
        /// The parent process was measured on the VM not to identify the TIA Portal at all, which
        /// is why the attach itself stopped relying on it.
        ///
        /// **Claimed after the attach, because that is the first moment the key is certain.** A
        /// window started by hand knows its project only from the attach; one whose project was
        /// not open falls to the chooser, and the operator may pick another; and the command line
        /// names the project's *file* where the attach names its *folder*. The cost is that a
        /// second launch opens, says it is attaching, and then gives way — a moment, against a
        /// guard that could be holding the wrong project.
        ///
        /// **Not per TIA version.** The V20 and V21 executables are different programs, but a
        /// folder is a folder: both would write the same `repo\`. Bringing the other window
        /// forward only finds one of the same executable, which is the only kind that could
        /// realistically be open on a folder TIA itself will open in one version at a time.
        ///
        /// **A project that was never saved takes no guard.** Everything this window writes goes
        /// inside the project's own folder, and there is none — so there is nothing to protect.
        /// </summary>
        private bool Claimed(TiaAttachment attachment)
        {
            if (_claimed || !attachment.HasProjectFolder) return true;

            if (SingleInstance.Claim("CoreUpdater." + SingleInstance.PathKey(attachment.ProjectDirectory)))
            {
                _claimed = true;
                return true;
            }

            // The window that has this project has just been brought to the front, which is what
            // the operator was reaching for. Closing this one ends the process, since it is the
            // application's main window.
            Close();
            return false;
        }

        /// <summary>
        /// One line under the project tree, with the whole of it on hover.
        ///
        /// **Each panel carries its own caption** (the maintainer's layout), which is what makes
        /// a line read as that tree's own rather than as one sentence trying to describe both.
        /// They are one line, so anything longer - a map's counts, kind by kind - is trimmed on
        /// screen and whole in the tooltip, which is what this framework already does to a cell
        /// it cannot fit.
        /// </summary>
        private void ProjectSays(string text)
        {
            ProjectStatus.Text = text ?? string.Empty;
            ProjectStatus.ToolTip = string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>The same, under the core tree.</summary>
        private void RepositorySays(string text)
        {
            RepositoryStatus.Text = text ?? string.Empty;
            RepositoryStatus.ToolTip = string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>
        /// What a run could not do, across the width of both panels — under whatever the last
        /// import or move had to say, which outlives the reload that follows it.
        ///
        /// **Never folded into a caption.** A folder that would not read, an object that would
        /// not export: a map with holes that does not say where they are reads as a whole one,
        /// which is the single outcome this feature is shaped to avoid.
        ///
        /// **What is waiting in `repo\stranded\` is asked for here rather than by the callers**,
        /// and that was a defect found on the VM: two of the seven callers composed it, so the
        /// window said nothing about a stranded object until a Load had compared - and a refusal
        /// afterwards wiped it, because every other caller writes this line without it. Asked in
        /// the one place that writes the line, no path can leave it out. It costs a directory
        /// listing of a folder that is nearly always empty.
        /// </summary>
        private void Problems(string text)
        {
            string all = Captions.Paragraphs(_notice, Captions.Stranded(_projectDirectory), text) ?? string.Empty;

            ProblemsText.Text = all;
            ProblemsText.ToolTip = all.Length == 0 ? null : all;
            ProblemsText.Visibility = all.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private static void Empty(TreeView tree)
        {
            tree.Items.Clear();
        }

        // ---- Both trees -------------------------------------------------------------------------

        private void Say(StackPanel header, string text, string ink)
        {
            if (string.IsNullOrEmpty(text)) return;

            header.Children.Add(new TextBlock { Text = text, Foreground = TryFindResource(ink) as Brush });
        }

        /// <summary>
        /// Writes each folder's header once its contents are known, so it can say how many, and
        /// answers how many leaves are under it. **Counted rather than remembered**, because a
        /// folder several levels up holds what its children hold.
        /// </summary>
        private int Number(TreeViewItem folder)
        {
            int leaves = 0;

            foreach (object child in folder.Items)
            {
                TreeViewItem item = child as TreeViewItem;

                if (item == null) continue;

                leaves += item.Tag is string ? Number(item) : 1;
            }

            string name = folder.Tag as string;

            folder.Header = new TextBlock
            {
                Text = (string.IsNullOrEmpty(name) ? "(root)" : name) + "  (" + leaves + ")",
                Foreground = TryFindResource("Ink") as Brush
            };

            return leaves;
        }

        /// <summary>**Open, all of it**, which is what the maintainer asked for on both sides.</summary>
        private static void Open(ItemCollection items)
        {
            foreach (object one in items)
            {
                TreeViewItem item = one as TreeViewItem;

                if (item == null) continue;

                item.IsExpanded = true;

                Open(item.Items);
            }
        }

        /// <summary>
        /// Where the walk has got to. Called from the worker's thread, so it marshals itself -
        /// the one place in this window that has to, and it says so rather than leaving the
        /// next reader to work it out.
        /// </summary>
        private void Say(string text)
        {
            Dispatcher.BeginInvoke(new Action(() => StatusText.Text = text));
        }

        private void Working(bool busy)
        {
            _busy = busy;

            PlcBox.IsEnabled = !busy;
            UnitBox.IsEnabled = !busy;
            FilterPanel.IsEnabled = !busy;

            DownloadButton.IsEnabled = !busy && Picked().Count > 0;

            // Sync acts on what the comparison found misplaced, so it needs one on screen —
            // and there is nothing to be found before the project has been compared.
            SyncButton.IsEnabled = !busy && _compared != null && _compared.Count(Finding.Misplaced) > 0;

            // Never `IsEnabled = !busy` on its own: what is ticked decides it too, and coming
            // back from a run must not re-enable a button the tick boxes have disabled.
            Ready();
        }

        private void Failed(Exception exception)
        {
            // The exception with its stack, and then Told writes the sentence the operator saw.
            // Two lines for one failure on purpose: what went wrong, and what was said about it.
            _log.Failed("failed", exception);

            // Through Told, which empties both trees: a failure written under a comparison
            // nobody can tell the age of is worse than one standing on its own.
            Told(exception == null ? "Something went wrong." : exception.Message, "Failed.");
        }

        /// <summary>
        /// Nothing was attached — and, when there is something to attach to, this is where the
        /// operator picks it rather than where the window gives up.
        /// </summary>
        private void Refused(TiaAttachment attachment)
        {
            // Enough for the account of where the loader looked, or for a list of instances to
            // pick from - and not the size of the panels, which this is not going to show.
            _size.Grow(AttachSize.Choosing, 720, 520, 480, 320);

            bool choose = Attach.ShowRefused(attachment);

            StatusText.Text = choose ? "Pick a TIA Portal." : "Not attached.";
        }

        /// <summary>The operator picked an instance: attach to that one, and say so.</summary>
        private void AttachChosen(RunningPortal chosen)
        {
            if (_worker == null)
            {
                Attach.OfferAgain();
                return;
            }

            StatusText.Text = "Attaching…";

            _worker.Post(
                session => session.AttachTo(chosen.Id),
                attachment => Arrived(attachment, _plc, _unit),
                exception =>
                {
                    // The list is put back rather than left dead: the instance the operator
                    // picked may have closed, and the next one along is still worth a try.
                    Attach.OfferAgain();
                    Failed(exception);
                });
        }
    }
}
