using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

using Openness.Shared;

namespace UI.Openness.Controls
{
    /// <summary>
    /// What a satellite shows while it attaches to TIA Portal, and when it could not: the
    /// waiting line, the reason, what was running, and the instances to pick from.
    ///
    /// **Extracted because the core updater and the import window had each grown the same two
    /// panels** (2026-12-18, audit finding H16), down to the same texts and the same one-way
    /// handling of the list. The window keeps what differs: its sizes, its status line, its log
    /// and the worker the attach is posted to - this raises <see cref="AttachRequested"/> and
    /// leaves the posting to it.
    ///
    /// **It stacks the two panels in one place**, and the window lays this out in the same cell
    /// as its own panel for the attached state: <see cref="Hide"/> is what gives the cell back.
    /// </summary>
    public partial class AttachPanel : UserControl
    {
        public AttachPanel()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Raised when the operator clicks Attach with a row picked. **The list and the button
        /// are already off by then**, so a second click cannot start a second attach; the window
        /// calls <see cref="OfferAgain"/> if the attach could not even be posted or threw.
        /// </summary>
        public event Action<RunningPortal> AttachRequested;

        /// <summary>
        /// What the panel shows while the attach is still running.
        ///
        /// **It names the project, not the process that launched the window.** It used to say
        /// "Attaching to the TIA Portal that opened this window (process 12896)" - which named
        /// a number that turned out not to identify any TIA Portal at all, and that no operator
        /// could act on either. The project is both what decides the attach and what somebody
        /// recognises on screen.
        /// </summary>
        public void ShowWaiting(string project)
        {
            Visibility = Visibility.Visible;
            ProblemPanel.Visibility = Visibility.Collapsed;
            WaitingPanel.Visibility = Visibility.Visible;

            WaitingText.Text = string.IsNullOrWhiteSpace(project)
                ? "Looking for a running TIA Portal…"
                : string.Format(CultureInfo.CurrentCulture,
                    "Attaching to the TIA Portal that has '{0}' open…", project);
        }

        /// <summary>
        /// Nothing was attached - and, when there is something to attach to, this is where the
        /// operator picks it rather than where the window gives up.
        /// </summary>
        /// <returns>Whether the operator can pick an instance, so the window can say so.</returns>
        public bool ShowRefused(TiaAttachment attachment)
        {
            if (attachment == null) throw new ArgumentNullException(nameof(attachment));

            bool choose = attachment.CanChoose;

            ShowProblemPanel(attachment.Problem);

            string considered = Considered(attachment.Considered, choose);

            ConsideredText.Text = considered;
            ConsideredText.Visibility = considered.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

            OfferChoices(choose ? attachment.Considered : null);

            return choose;
        }

        /// <summary>
        /// A reason and nothing else: no account of what was running and nothing to pick from,
        /// for a window that has nothing to attach for.
        /// </summary>
        public void ShowProblem(string problem)
        {
            ShowProblemPanel(problem);

            ConsideredText.Visibility = Visibility.Collapsed;
            OfferChoices(null);
        }

        /// <summary>
        /// Gives the cell back to the window's own panel, once something is attached.
        ///
        /// **A second attempt succeeding has to clear the first one's refusal**, or the window
        /// shows a project and the reason it could not be reached at the same time.
        /// </summary>
        public void Hide()
        {
            Visibility = Visibility.Collapsed;
            WaitingPanel.Visibility = Visibility.Collapsed;
            ProblemPanel.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// Puts the list and the button back after an attach that did not happen.
        ///
        /// **The list is put back rather than left dead**: the instance the operator picked may
        /// have closed, and the next one along is still worth a try.
        /// </summary>
        public void OfferAgain()
        {
            ChoicesList.IsEnabled = true;
            AttachButton.IsEnabled = true;
        }

        private void ShowProblemPanel(string problem)
        {
            Visibility = Visibility.Visible;
            WaitingPanel.Visibility = Visibility.Collapsed;
            ProblemPanel.Visibility = Visibility.Visible;
            ProblemText.Text = problem;
        }

        /// <summary>
        /// The running instances, as a list to choose from.
        ///
        /// **Nothing is preselected, deliberately.** A highlighted first row turns Attach into
        /// one click on whatever happened to be at the top, which is the guess this panel
        /// exists to replace with a decision. The button stays off until a row is picked.
        /// </summary>
        private void OfferChoices(IReadOnlyList<RunningPortal> choices)
        {
            ChoicesList.Items.Clear();

            if (choices != null)
                foreach (RunningPortal one in choices) ChoicesList.Items.Add(one);

            Visibility shown = choices == null ? Visibility.Collapsed : Visibility.Visible;

            ChoicesList.Visibility = shown;
            ChoicesList.IsEnabled = true;
            AttachButton.Visibility = shown;
            AttachButton.IsEnabled = false;
        }

        private void ChoiceChanged(object sender, SelectionChangedEventArgs e)
        {
            AttachButton.IsEnabled = ChoicesList.SelectedItem is RunningPortal;
        }

        private void AttachClicked(object sender, RoutedEventArgs e)
        {
            RunningPortal chosen = ChoicesList.SelectedItem as RunningPortal;

            if (chosen == null) return;

            ChoicesList.IsEnabled = false;
            AttachButton.IsEnabled = false;

            AttachRequested?.Invoke(chosen);
        }

        /// <summary>
        /// What was running, so the operator can tell "none" from "several, and not that one"
        /// - two failures that read alike and want opposite answers.
        ///
        /// **Null means nothing ever looked**, and saying "no TIA Portal was running" there
        /// would be a claim this never checked - which is exactly what it said on the VM,
        /// under an error about a missing assembly, with TIA Portal open behind the window.
        /// </summary>
        /// <param name="considered">What the attach found running, or null when nothing looked.</param>
        /// <param name="choosing">
        /// Whether the list below is about to show the same instances. It is then a heading
        /// rather than a report, and printing both would say everything twice.
        /// </param>
        private static string Considered(IReadOnlyList<RunningPortal> considered, bool choosing)
        {
            if (considered == null) return string.Empty;

            if (considered.Count == 0)
                return "No TIA Portal was running when this window opened.";

            string heading = considered.Count == 1
                ? "One TIA Portal was running:"
                : string.Format(CultureInfo.CurrentCulture, "{0} TIA Portals were running:", considered.Count);

            if (choosing) return heading;

            return heading + Environment.NewLine + "    " +
                   string.Join(Environment.NewLine + "    ", considered);
        }
    }
}
