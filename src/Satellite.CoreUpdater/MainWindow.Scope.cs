using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

using Core;
using Core.Repo.PlcProject;

using Satellite.CoreUpdater.Compare;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The scope part of the window: choosing the PLC and the software unit, loading the
    /// project's map for that scope, and filling the pickers from it. The rest of the class is
    /// in the other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        private void Plcs(string plc, string unit)
        {
            _worker.Post(
                session => session.Plcs(),
                found =>
                {
                    Fill(PlcBox, found, plc);

                    StatusText.Text = found.Count == 0
                        ? "This project holds no PLC."
                        : "Ready.";

                    // **Said before anything is read, because it is not about TIA.** An object
                    // waiting in repo\stranded\ is a fact about the project's own folder, and
                    // the window opens without reading the project at all - so it would have
                    // gone unsaid until somebody pressed Load, which is exactly how it was
                    // missed on the VM.
                    Problems(null);

                    // The unit list belongs to whichever PLC ended up selected, which
                    // PlcChanged is already the one place that knows.
                    Units(unit);
                },
                Failed);
        }

        private void PlcChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filling) return;

            Units(Places.GeneralProgram);
        }

        private void UnitChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filling) return;

            Scoped();
        }

        private void Units(string unit)
        {
            string plc = PlcBox.SelectedItem as string;

            if (plc == null)
            {
                Fill(UnitBox, new string[0], null);

                // Still through Scoped, which is the one place that clears the tick boxes and
                // settles the button. Returning here instead left a project with no PLC
                // showing an enabled Load button.
                Scoped();
                return;
            }

            _worker.Post(
                session => session.Units(plc),
                found =>
                {
                    // The general program is always first: it is what the Add-In asks for,
                    // and a PLC without units still needs something in the list.
                    List<string> choices = new List<string> { Places.GeneralProgram };
                    choices.AddRange(found);

                    Fill(UnitBox, choices, unit);

                    // Filling suppresses the selection event, so whatever ended up selected is
                    // settled here rather than left to fire by itself.
                    Scoped();
                },
                Failed);
        }

        /// <summary>
        /// Both panels emptied for the scope now chosen, and the tick boxes offered from the
        /// last map of that scope — **without reading the project at all**.
        ///
        /// **This used to be a walk, and removing it is the whole of 2026-09-23** (the
        /// maintainer's decision, in his words: *"si para hacer filtro hay que recorrer una vez y
        /// luego con el load se recorre otra vez el project, es una tontería"*). A survey of its
        /// own ran when the window opened and again on every change of PLC or unit, so a window
        /// somebody opened to look at another scope spent a pass over the tree on a question
        /// nobody had asked — and the Load that followed walked it a second time. The map's own
        /// walk now counts what it visits, so the numbers cost nothing and travel in
        /// <c>repo\project.json</c>; here they are read back off that file, which is a parse
        /// rather than a walk.
        ///
        /// **A scope never mapped simply has no boxes, and Load is the fuller price for it**
        /// (the maintainer chose that too: *"pagamos el peso del load completo"*). No boxes means
        /// no filter, which is what "empty means everything" already says — and the load that
        /// follows is what fills them, so the choice is there from the second run on. The
        /// alternative was a count button, which is the pass over the tree this removed.
        ///
        /// **And it empties both panels** (2026-09-21, the maintainer asked for it of the
        /// project tree): what is on them was read out of another PLC or another unit, and a
        /// tree that stays while the scope above it changes is the one thing this window has
        /// spent every stage refusing - two panels nobody can date. The core tree goes with it,
        /// because every line on that side says what *this* project has of a node.
        /// </summary>
        private void Scoped()
        {
            string plc = PlcBox.SelectedItem as string;
            string unit = UnitBox.SelectedItem as string;

            if (plc == null)
            {
                Offer(null);
                Scope("This project holds no PLC.");
                Ready();
                return;
            }

            ProjectSurvey last = LastCounts(plc, unit);
            string scope = Places.UnitOrNull(unit) == null ? plc : plc + " / " + unit;

            Offer(last);
            Scope(last == null
                ? "Press Load to read " + scope + " and compare it with the core."
                : "Press Load to read " + scope + " and compare it with the core. The tick boxes " +
                  "are what the last load of this scope found.");

            StatusText.Text = "Ready.";
            Ready();
        }

        /// <summary>
        /// What the last load of this very scope counted, or null when there has not been one.
        ///
        /// **Read off <c>repo\project.json</c>, and only when it covers this scope.** A map of
        /// another PLC, or of the whole program where a unit is now chosen, says nothing about
        /// what is in front of the operator — and offering its counts would put numbers on
        /// screen that belong to somewhere else. A map this version cannot read answers null
        /// through the same door, since <see cref="ProjectMapFile"/> refuses an older format
        /// rather than half-reading it.
        ///
        /// **Nothing is reported when it is not there.** A project that has never been mapped is
        /// the ordinary state of this window, not a problem to put under the panels.
        /// </summary>
        private ProjectSurvey LastCounts(string plc, string unit)
        {
            if (string.IsNullOrWhiteSpace(_projectDirectory)) return null;

            string problem;
            ProjectMap map = ProjectMapFile.Read(_projectDirectory, out problem);

            if (map == null || map.Counts == null || map.Counts.Total == 0) return null;

            return Same(map.Plc, plc) && Same(map.Unit, Places.UnitOrGeneral(unit))
                ? map.Counts
                : null;
        }

        /// <summary>One TIA name against another, as TIA itself compares them.</summary>
        private static bool Same(string one, string other) =>
            string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Both panels emptied, with one sentence under the project tree.
        ///
        /// **Nothing on either side outlives the scope it was read from.** A walk and a
        /// comparison describe one PLC at one moment, so a tree left standing while the combo
        /// boxes above it change is a panel nobody can date - the half-truth this window has
        /// refused at every stage. It is what a scope change, a failure and a run with nothing
        /// to show all do.
        /// </summary>
        private void Scope(string caption)
        {
            Empty(ProjectTree);
            Empty(RepositoryTree);

            _compared = null;
            _shown = null;

            SyncButton.IsEnabled = false;
            DownloadButton.IsEnabled = false;

            RepositorySays(string.Empty);
            ProjectSays(caption);

            // The caption carries the whole of it here, so anything still under the panels came
            // from a run that is now gone. Callers that do have something to list - an import,
            // a move - set it straight after this returns.
            Problems(null);
        }

        /// <summary>
        /// **One button for both halves** (the maintainer's layout, 2026-09-18): it walks the
        /// project, brings the project's copy of the core up to date, and compares the two.
        ///
        /// It was drawn as two — *Reload Project* and *Reload Core* — and dropped before it was
        /// built, because a reload of the core that did not re-walk TIA would still have had to
        /// re-read the map and compare, and one that did re-walk was *Reload Project* under
        /// another name. In V17-V20 that second reading costs one export per object, which is a
        /// price nobody should pay for wanting a repository change picked up. A comparison is
        /// only worth anything with both sides current, so one button brings both.
        ///
        /// **It is the only thing that reads anything** (2026-09-21, the maintainer's decision:
        /// *"el usuario quiere tener control de cuando se carga"*). Opening the window counts
        /// what the scope holds and stops there; a walk of a few hundred objects is minutes in
        /// V17-V20, and starting one because somebody opened a window - or looked at another
        /// unit - spends their time on a question they may not have asked. Hence *Load* rather
        /// than *Reload*: the first press is the one that fills the panels.
        /// </summary>
        private void LoadClicked(object sender, RoutedEventArgs e)
        {
            string plc = PlcBox.SelectedItem as string;
            string unit = UnitBox.SelectedItem as string;

            if (plc == null) return;

            // A load somebody asked for themselves is not about the last import.
            _notice = string.Empty;

            Map(plc, unit, Chosen());
        }

        /// <summary>
        /// The same load, run because something just changed the project rather than because
        /// anybody pressed the button.
        ///
        /// **This is the one thing that still runs by itself**, and it is not the window
        /// deciding to read a project: it is the window showing what an import or a move just
        /// did to one it was already showing. The comparison has to go — it described a project
        /// that no longer exists — and stopping at two empty trees with a sentence asking for a
        /// click is the defect the walk itself had one step earlier: what was just written is
        /// the whole reason for looking.
        ///
        /// **What the write had to say survives it**, in <see cref="_notice"/>: the reload
        /// replaces every caption and the status line, so that is the only place it could.
        /// </summary>
        private void Again(string plc, string unit)
        {
            if (plc == null) return;

            Map(plc, unit, Chosen());
        }

        /// <summary>
        /// The walk, and then the comparison that reads what it just wrote.
        ///
        /// **A map on its own leaves nothing on screen, and that is why it always compares.**
        /// The trees are drawn from a comparison, and a walk has to empty them because they
        /// described the project a moment ago; so a walk that stopped there took the window
        /// apart and left somebody to put it back, which is the bug this pairing fixed before
        /// the two buttons became one. The comparison is a folder copy and two JSON files, next
        /// to a walk that can take minutes.
        /// </summary>
        private void Map(string plc, string unit, MapFilter filter)
        {
            _log.Info("load - walking " + plc + " / " + Places.UnitOrGeneral(unit) +
                      (filter.Narrows ? ", keeping what is ticked" : ", the whole scope"));

            Working(true);
            StatusText.Text = "Reading " + plc + "…";

            // A walk is about to replace whatever a comparison said, and the two describe
            // different moments: leaving the trees up would show a comparison of the scope
            // before this one, with nothing saying so.
            Empty(ProjectTree);
            Empty(RepositoryTree);

            RepositorySays(string.Empty);
            Problems(null);
            ProjectSays(filter.Narrows
                ? "Walking the project, keeping what is ticked."
                : "Walking the project. A PLC of a few thousand objects takes a moment.");

            _worker.Post(
                session => session.Map(plc, unit, filter, Say),
                map =>
                {
                    Mapped(map);

                    // Only when there is something to compare against: a walk that came back
                    // with nothing has already said so, and comparing would replace that
                    // sentence with one about a map file this run never wrote.
                    if (map != null) Compare();
                },
                exception =>
                {
                    Working(false);
                    Failed(exception);
                });
        }

        private void Mapped(ProjectMap map)
        {
            Working(false);

            if (map == null)
            {
                Told("Nothing came back from the walk.", "Not mapped.");
                return;
            }

            string problem = ProjectMapFile.Write(map, _projectDirectory);

            _log.Info("mapped - " + map.Objects.Count + " objects, " + map.Counts.Total + " visited" +
                      (problem == null ? ", written" : ", NOT written: " + problem));

            // Every hole by name. A folder that would not read is the one thing a comparison
            // must never be handed silently, and it is gone from the screen on the next run.
            if (map.Problems != null)
                foreach (string one in map.Problems) _log.Warn("mapped - " + one);

            // **Only when there are none**, which is the first load of a scope: the walk counted
            // the whole scope whatever the filter kept, so rebuilding would be right about the
            // numbers and would throw away the ticks the operator just loaded with - and the
            // second press of Load would quietly be a full one again.
            if (_rows.Count == 0) Offer(map.Counts);

            ProjectSays(Captions.Counted(map));
            StatusText.Text = problem == null ? "Mapped." : "Mapped, but not written.";

            // Whatever would not read while walking, and whatever kept the file from being
            // written. Never folded into the counts: a map with holes has to say where they
            // are, or it reads as a whole one.
            List<string> problems = new List<string>();

            if (problem != null) problems.Add(problem);
            if (map.Problems != null) problems.AddRange(map.Problems);

            Problems(problems.Count == 0 ? null : Captions.Listed(problems));
        }

        /// <summary>
        /// **Filled in place, never cleared and refilled.** A ComboBox whose ItemsSource
        /// empties loses its selection and comes back blank - the trap the config editor
        /// already records.
        /// </summary>
        private void Fill(ComboBox box, IReadOnlyList<string> values, string wanted)
        {
            _filling = true;

            try
            {
                box.Items.Clear();

                foreach (string value in values) box.Items.Add(value);

                int index = wanted == null ? -1 : IndexOf(values, wanted);

                box.SelectedIndex = index >= 0 ? index : (values.Count > 0 ? 0 : -1);
            }
            finally
            {
                _filling = false;
            }
        }

        private static int IndexOf(IReadOnlyList<string> values, string wanted)
        {
            for (int i = 0; i < values.Count; i++)
                if (string.Equals(values[i], wanted, StringComparison.OrdinalIgnoreCase)) return i;

            return -1;
        }
    }
}
