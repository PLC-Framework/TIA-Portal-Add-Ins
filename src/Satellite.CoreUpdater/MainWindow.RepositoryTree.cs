using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Core.Repo;

using Satellite.CoreUpdater.Compare;
using Satellite.CoreUpdater.Controls;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The repository panel: one tick box per state, the tree of the core's nodes they filter,
    /// and the picks the operator ticks. The rest of the class is in the other
    /// `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>What the download button says with nothing ticked, as `MainWindow.xaml` has it.</summary>
        private const string DownloadLabel = "<< Download & Import";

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

            Filtered();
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
            if (_settling) return;

            Filtered();
        }

        /// <summary>
        /// The same comparison through other filters, **keeping the ticks that are still on
        /// screen**. One the filters hide is dropped, and does not come back with them: nobody
        /// should have to remember what they ticked out of sight. What a ticked node depends on
        /// still comes down with it, hidden or not.
        /// </summary>
        private void Filtered()
        {
            HashSet<string> kept = new HashSet<string>(Picked());

            Repository(_compared);

            Ticked(() =>
            {
                foreach (Pick one in _picks)
                    if (one.Node.Node?.Id != null && kept.Contains(one.Node.Node.Id)) one.Box.IsChecked = true;
            });
        }

        /// <summary>
        /// The core as a tree of its own folders, each node saying what the project has of it —
        /// and **open**, which the maintainer asked for: both panels are read side by side, and
        /// one of them folded away is one you have to go looking through. Nothing is ticked in
        /// it, and with no comparison it is empty.
        /// </summary>
        private void Repository(PlcCoreComparison result)
        {
            RepositoryTree.Items.Clear();
            _picks.Clear();
            Offer();

            if (result == null) return;

            // Only the nodes that pass make a folder, so one the filters emptied never appears.
            List<PlcCoreNodeState> wanted = new List<PlcCoreNodeState>();

            foreach (PlcCoreNodeState one in result.Repository)
                if (WantedNode(one)) wanted.Add(one);

            // Every folder before any node, which is what puts the folders inside one above the
            // nodes it holds itself.
            foreach (PlcCoreNodeState one in wanted) Under(RepositoryTree, one.Folder);
            foreach (PlcCoreNodeState one in wanted) Under(RepositoryTree, one.Folder).Items.Add(Leaf(one));

            foreach (TreeViewItem one in RepositoryTree.Items)
            {
                if (!(one.Tag is string)) continue;

                Number(one);
                Boxed(one);
            }

            Open(RepositoryTree.Items);
        }

        /// <summary>Puts a tick box in front of the header <see cref="Number"/> wrote, on every folder.</summary>
        private void Boxed(TreeViewItem folder)
        {
            UIElement name = (UIElement)folder.Header;

            FolderTick box = new FolderTick { Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };

            box.Checked += (sender, e) => FolderTicked(folder, true);
            box.Unchecked += (sender, e) => FolderTicked(folder, false);

            // Let go of first: an element cannot sit under two parents at once.
            folder.Header = null;

            StackPanel header = new StackPanel { Orientation = Orientation.Horizontal };

            header.Children.Add(box);
            header.Children.Add(name);

            folder.Header = header;

            foreach (TreeViewItem child in folder.Items)
                if (child.Tag is string) Boxed(child);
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
        /// **Only the nodes are chosen.** A folder's box sets theirs and is worked out from them
        /// again after every change, so the two cannot disagree.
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
            if (!_settling) Ticked(null);
        }

        private void FolderTicked(TreeViewItem folder, bool ticked)
        {
            if (!_settling) Ticked(() => Tick(folder, ticked));
        }

        /// <summary>Everything on screen under a folder, however deep.</summary>
        private static void Tick(TreeViewItem item, bool ticked)
        {
            if (!(item.Tag is string)) BoxOf(item).IsChecked = ticked;

            foreach (TreeViewItem child in item.Items) Tick(child, ticked);
        }

        /// <summary>
        /// Changes some boxes and brings the folders and the button up to date **once**, rather
        /// than once per box: a folder can hold eighty.
        /// </summary>
        private void Ticked(Action change)
        {
            _settling = true;

            try
            {
                change?.Invoke();

                foreach (TreeViewItem one in RepositoryTree.Items) Reflect(one);
            }
            finally
            {
                _settling = false;
            }

            Offer();
        }

        /// <summary>
        /// Sets a folder's box from what is under it, and answers it: ticked, unticked, or null
        /// when only part of it is.
        /// </summary>
        private static bool? Reflect(TreeViewItem item)
        {
            CheckBox box = BoxOf(item);

            if (!(item.Tag is string)) return box.IsChecked;

            bool any = false;
            bool all = true;

            foreach (TreeViewItem child in item.Items)
            {
                bool? state = Reflect(child);

                if (state != false) any = true;
                if (state != true) all = false;
            }

            box.IsChecked = all ? true : any ? (bool?)null : false;

            return box.IsChecked;
        }

        /// <summary>The tick box a line of this tree starts with, folder or node.</summary>
        private static CheckBox BoxOf(TreeViewItem item) => (CheckBox)((StackPanel)item.Header).Children[0];

        /// <summary>
        /// The download button, with how many nodes are ticked: one press on a folder can choose
        /// eighty, and a download that meets nothing the project has starts without asking. What
        /// they depend on is not in the number - it is worked out when the button is pressed.
        /// </summary>
        private void Offer()
        {
            int picked = Picked().Count;

            DownloadButton.IsEnabled = !_busy && picked > 0;
            DownloadButton.Content = picked == 0 ? DownloadLabel : DownloadLabel + " (" + picked + ")";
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
