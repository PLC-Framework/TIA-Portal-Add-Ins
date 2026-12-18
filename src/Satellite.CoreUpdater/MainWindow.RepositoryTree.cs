using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Core.Repo;

using Satellite.CoreUpdater.Compare;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The repository panel: one tick box per state, the tree of the core's nodes they filter,
    /// and the picks the operator ticks. The rest of the class is in the other
    /// `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        private void AllStates(object sender, RoutedEventArgs e)
        {
            States(true);
        }

        private void NoStates(object sender, RoutedEventArgs e)
        {
            States(false);
        }

        private void States(bool ticked)
        {
            _settling = true;

            try
            {
                foreach (CheckBox box in _repoChips) box.IsChecked = ticked;
            }
            finally
            {
                _settling = false;
            }

            Repository(_compared);
        }

        /// <summary>
        /// One tick box per state — how "show me what is missing" gets asked with both trees
        /// open, and the first thing importing will want.
        ///
        /// **`Not covered` appears only when there is something in it.** It can only happen on a
        /// filtered map, so on every other run it would be a box that never does anything.
        /// </summary>
        private void RepoChips(PlcCoreComparison result)
        {
            RepoChipsPanel.Children.Clear();
            _repoChips.Clear();

            RepoChip("In the project", NodeState.Held, result);
            RepoChip("At another version", NodeState.AtAnotherVersion, result);
            RepoChip("Absent", NodeState.Absent, result);

            if (Counted(result, NodeState.Unknown) > 0) RepoChip("Not covered", NodeState.Unknown, result);
        }

        private void RepoChip(string label, NodeState state, PlcCoreComparison result)
        {
            CheckBox box = new CheckBox
            {
                IsChecked = true,
                Tag = state,
                Margin = new Thickness(0, 4, 14, 0),
                Content = new TextBlock { Text = label + " (" + Counted(result, state) + ")" }
            };

            Brush ink = TryFindResource("Ink") as Brush;
            if (ink != null) box.Foreground = ink;

            box.Checked += RepoChipChanged;
            box.Unchecked += RepoChipChanged;

            _repoChips.Add(box);
            RepoChipsPanel.Children.Add(box);
        }

        private static int Counted(PlcCoreComparison result, NodeState state)
        {
            int found = 0;

            foreach (PlcCoreNodeState one in result.Repository)
                if (one.State == state) found++;

            return found;
        }

        private void RepoChipChanged(object sender, RoutedEventArgs e)
        {
            Repository(_compared);
        }

        /// <summary>
        /// The core as a tree of its own folders, each node saying what the project has of it —
        /// and **open**, which the maintainer asked for: both panels are read side by side, and
        /// one of them folded away is one you have to go looking through.
        /// </summary>
        private void Repository(PlcCoreComparison result)
        {
            RepositoryTree.Items.Clear();
            _picks.Clear();
            DownloadButton.IsEnabled = false;

            if (result == null) return;

            string folder = null;
            TreeViewItem group = null;

            foreach (PlcCoreNodeState one in result.Repository)
            {
                if (!WantedNode(one)) continue;

                // A folder is only made once something in it has passed, so one the tick boxes
                // emptied never appears.
                if (group == null || !string.Equals(one.Folder, folder, StringComparison.OrdinalIgnoreCase))
                {
                    folder = one.Folder;
                    group = new TreeViewItem { Tag = folder };

                    RepositoryTree.Items.Add(group);
                }

                group.Items.Add(Leaf(one));
            }

            foreach (object one in RepositoryTree.Items) Number((TreeViewItem)one);

            Open(RepositoryTree.Items);
        }

        private bool WantedNode(PlcCoreNodeState one)
        {
            if (_repoChips.Count == 0) return true;

            foreach (CheckBox box in _repoChips)
                if (box.IsChecked == true && (NodeState)box.Tag == one.State) return true;

            return false;
        }

        /// <summary>
        /// One core node, with the tick box that decides whether a download takes it.
        ///
        /// **The box is on the node, not on the folder.** A folder tick would be a second thing
        /// to keep in step with what is under it after every filter change; what a folder is for
        /// here is reading, and the dependency closure is what saves the clicking — ticking one
        /// block brings everything it needs with it.
        /// </summary>
        private TreeViewItem Leaf(PlcCoreNodeState one)
        {
            StackPanel header = new StackPanel { Orientation = Orientation.Horizontal };

            CheckBox box = new CheckBox { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };

            box.Checked += PickChanged;
            box.Unchecked += PickChanged;

            header.Children.Add(box);
            _picks.Add(new Pick(box, one));

            Say(header, one.Node.Base, "Ink");
            Say(header, "  v" + one.Node.Version, "Ink");
            Say(header, "   " + NodeStateText.Of(one), NodeStateText.InkKey(one.State));

            return new TreeViewItem { Header = header, Tag = one };
        }

        private void PickChanged(object sender, RoutedEventArgs e)
        {
            DownloadButton.IsEnabled = !_busy && Picked().Count > 0;
        }

        private List<string> Picked()
        {
            List<string> ids = new List<string>();

            foreach (Pick one in _picks)
                if (one.Box.IsChecked == true && one.Node.Node?.Id != null) ids.Add(one.Node.Node.Id);

            return ids;
        }

        /// <summary>One node in the repository panel and the box that chooses it.</summary>
        private sealed class Pick
        {
            public Pick(CheckBox box, PlcCoreNodeState node)
            {
                Box = box;
                Node = node;
            }

            public CheckBox Box { get; }

            public PlcCoreNodeState Node { get; }
        }
    }
}
