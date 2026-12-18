using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using Core.Repo.PlcProject;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The filter part of the window: the popups over the two trees, the tick boxes for the
    /// kinds and languages, and the map filter they make. The rest of the class is in the other
    /// `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// The filters open from a button over each tree, because they are decided once per run
        /// and as three columns of tick boxes they were taking a third of the window away from
        /// the two trees somebody opened it to read.
        ///
        /// **`StaysOpen="False"` closes a popup on any click outside it - the button included -
        /// and that click would then arrive here and open it again.** <see cref="FilterPressed"/>
        /// swallows the press while a popup is open, so a second press closes it the way anybody
        /// would expect it to.
        /// </summary>
        private void ProjectFilterClicked(object sender, RoutedEventArgs e)
        {
            ProjectFilterPopup.IsOpen = true;
        }

        private void RepoFilterClicked(object sender, RoutedEventArgs e)
        {
            RepoFilterPopup.IsOpen = true;
        }

        private void FilterPressed(object sender, MouseButtonEventArgs e)
        {
            if (ProjectFilterPopup.IsOpen || RepoFilterPopup.IsOpen) e.Handled = true;
        }

        /// <summary>
        /// The tick boxes, built from the counts this very PLC gave back: one row per kind,
        /// and on that row the languages found inside it.
        ///
        /// **Everything starts ticked**, which is what the window did before there were any:
        /// somebody who ignores this panel gets the whole scope, and "empty means everything"
        /// stays true from the window down to the map.
        /// </summary>
        private void Offer(ProjectSurvey survey)
        {
            Clear();

            if (survey == null || survey.Total == 0)
            {
                FilterPanel.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (SurveyedKind kind in survey.Kinds) Add(kind);

            FilterPanel.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Takes the rows off, leaving the two headings that live in the XAML.
        ///
        /// **Counted from the front rather than remembered**, so a heading added to that file
        /// later cannot be deleted here by a number that quietly stopped matching.
        /// </summary>
        private void Clear()
        {
            _rows.Clear();

            while (FilterPanel.Children.Count > HeadingCount)
                FilterPanel.Children.RemoveAt(FilterPanel.Children.Count - 1);

            while (FilterPanel.RowDefinitions.Count > 1)
                FilterPanel.RowDefinitions.RemoveAt(FilterPanel.RowDefinitions.Count - 1);
        }

        private void Add(SurveyedKind kind)
        {
            int row = FilterPanel.RowDefinitions.Count;

            FilterPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            KindRow built = new KindRow { Kind = Box(kind.Name, kind.ToString()) };

            built.Kind.Checked += KindChanged;
            built.Kind.Unchecked += KindChanged;

            Grid.SetRow(built.Kind, row);
            Grid.SetColumn(built.Kind, 0);
            FilterPanel.Children.Add(built.Kind);

            // A WrapPanel rather than a row of columns: a kind can hold six languages and this
            // window resizes from 560 upwards, where they have to drop to the next line rather
            // than be cut off.
            WrapPanel languages = new WrapPanel { Margin = new Thickness(18, 0, 0, 0) };

            foreach (Counted one in kind.Languages)
            {
                CheckBox box = Box(one.Name, one.ToString());

                box.Checked += TickChanged;
                box.Unchecked += TickChanged;

                built.Languages.Add(box);
                languages.Children.Add(box);
            }

            Grid.SetRow(languages, row);
            Grid.SetColumn(languages, 1);
            FilterPanel.Children.Add(languages);

            _rows.Add(built);
        }

        private CheckBox Box(string name, string label)
        {
            CheckBox box = new CheckBox
            {
                IsChecked = true,
                Tag = name,
                Margin = new Thickness(0, 5, 14, 0),
                VerticalAlignment = VerticalAlignment.Center,

                // **A TextBlock, never a string in Content.** WPF reads an underscore as a
                // keyboard accelerator and hides it, so `F_DB` would render as `FDB` and
                // `Motion_DB` as `MotionDB` - and these are exact names out of the enum.
                Content = new TextBlock { Text = label }
            };

            Brush ink = TryFindResource("Ink") as Brush;
            if (ink != null) box.Foreground = ink;

            return box;
        }

        private void TickChanged(object sender, RoutedEventArgs e)
        {
            Ready();
        }

        /// <summary>
        /// A kind's own box also gates its languages: with the kind off, what it is written in
        /// decides nothing, and leaving those boxes live invites the operator to set a filter
        /// that has no effect.
        /// </summary>
        private void KindChanged(object sender, RoutedEventArgs e)
        {
            foreach (KindRow row in _rows)
                foreach (CheckBox language in row.Languages)
                    language.IsEnabled = row.Kind.IsChecked == true;

            Ready();
        }

        private void AllKinds(object sender, RoutedEventArgs e)
        {
            foreach (KindRow row in _rows) row.Kind.IsChecked = true;
        }

        private void NoKinds(object sender, RoutedEventArgs e)
        {
            foreach (KindRow row in _rows) row.Kind.IsChecked = false;
        }

        private void AllLanguages(object sender, RoutedEventArgs e)
        {
            Tick(true);
        }

        private void NoLanguages(object sender, RoutedEventArgs e)
        {
            Tick(false);
        }

        private void Tick(bool ticked)
        {
            foreach (KindRow row in _rows)
                foreach (CheckBox language in row.Languages)
                    language.IsChecked = ticked;
        }

        /// <summary>
        /// What the map is asked for, or **everything when every box is ticked** - which is the
        /// absence of a decision rather than a list of the whole project, and is what keeps a
        /// map of the whole PLC from recording a filter that narrows nothing.
        /// </summary>
        private MapFilter Chosen()
        {
            List<KindFilter> wanted = new List<KindFilter>();
            bool narrows = false;

            foreach (KindRow row in _rows)
            {
                if (row.Kind.IsChecked != true)
                {
                    narrows = true;
                    continue;
                }

                List<string> languages = new List<string>();

                foreach (CheckBox one in row.Languages)
                    if (one.IsChecked == true) languages.Add(one.Tag as string);

                // A row with every language ticked says nothing about languages at all, which
                // is what an empty list means inside a kind - and keeps the recorded filter
                // about what was narrowed rather than about what was on screen.
                bool all = languages.Count == row.Languages.Count;

                if (!all) narrows = true;

                wanted.Add(KindFilter.Of(row.Kind.Tag as string, all ? null : languages));
            }

            return narrows ? MapFilter.Of(wanted) : MapFilter.Everything;
        }

        /// <summary>
        /// Whether the Map button may be pressed, and why not when it may not.
        ///
        /// **Nothing ticked is refused rather than read as everything.** The filter's own rule
        /// is that empty means the whole scope - the safe reading of a decision nobody made -
        /// and an operator who has just cleared a panel has very much made one. The two would
        /// contradict each other in the one place it matters, so the window does not let it
        /// through.
        ///
        /// **The same rule one level down**: a kind that is ticked with none of its languages
        /// would map nothing, and it is named rather than silently skipped - a row asking for
        /// FCs and producing none is exactly the hole this design refuses elsewhere.
        /// </summary>
        private void Ready()
        {
            string empty = Empty();
            bool enough = _rows.Count == 0 || (AnyKind() && empty == null);

            LoadButton.IsEnabled = !_busy && PlcBox.SelectedItem != null && enough;

            if (_busy) return;

            if (!enough)
            {
                StatusText.Text = empty == null
                    ? "No object is ticked, so there is nothing to map."
                    : empty + " is ticked with no language, so it would map nothing.";

                _complaining = true;
                return;
            }

            if (!_complaining) return;

            StatusText.Text = "Ready.";
            _complaining = false;
        }

        private bool AnyKind()
        {
            foreach (KindRow row in _rows)
                if (row.Kind.IsChecked == true) return true;

            return false;
        }

        /// <summary>The first ticked kind that would match nothing, or null.</summary>
        private string Empty()
        {
            foreach (KindRow row in _rows)
            {
                if (row.Kind.IsChecked != true || row.Languages.Count == 0) continue;

                bool any = false;

                foreach (CheckBox one in row.Languages)
                    if (one.IsChecked == true) any = true;

                if (!any) return row.Kind.Tag as string;
            }

            return null;
        }

        /// <summary>One kind on screen: its own box, and the boxes for its languages.</summary>
        private sealed class KindRow
        {
            public CheckBox Kind;

            public readonly List<CheckBox> Languages = new List<CheckBox>();
        }
    }
}
