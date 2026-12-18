using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using Core;
using Core.Repo;

using Satellite.CoreUpdater.Compare;

namespace Satellite.CoreUpdater
{
    /// <summary>
    /// The project panel: one tick box per finding and the tree of the project's objects they
    /// filter. The rest of the class is in the other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// One tick box per finding, carrying its count — the counts *are* the filter, which is
        /// the shape the coding-style report already settled on.
        ///
        /// **"Not from the core" starts off.** In a real project it is most of the rows, and this
        /// window is about the core; the box stays on screen with its count, so nothing is hidden
        /// without saying how much.
        /// </summary>
        private void Chips(PlcCoreComparison result)
        {
            ChipsPanel.Children.Clear();
            _chips.Clear();

            Chip("Up to date", null, result.Clean, true);
            Chip("Outdated", Finding.Outdated, result.Count(Finding.Outdated), true);
            Chip("Unknown version", Finding.UnknownVersion, result.Count(Finding.UnknownVersion), true);
            // "In the wrong folder", not "Split family": the finding stopped being about a family
            // spanning two folders when it became an exact comparison against what the block's
            // own TITLE says, and a tick box has to be spelled the way the rows it filters are -
            // which here read "belongs in core/node".
            Chip("In the wrong folder", Finding.Misplaced, result.Count(Finding.Misplaced), true);
            Chip("Disagreeing", Finding.Disagrees, result.Count(Finding.Disagrees), true);
            Chip("Not from the core", Finding.NotFromCore, result.Count(Finding.NotFromCore), false);
        }

        private void Chip(string label, Finding? finding, int count, bool ticked)
        {
            CheckBox box = new CheckBox
            {
                IsChecked = ticked,
                Tag = finding,
                Margin = new Thickness(0, 4, 14, 0),
                Content = new TextBlock { Text = label + " (" + count + ")" }
            };

            Brush ink = TryFindResource("Ink") as Brush;
            if (ink != null) box.Foreground = ink;

            box.Checked += ChipChanged;
            box.Unchecked += ChipChanged;

            _chips.Add(box);
            ChipsPanel.Children.Add(box);
        }

        private void ChipChanged(object sender, RoutedEventArgs e)
        {
            if (_settling) return;

            Project(_compared);
        }

        private void AllFindings(object sender, RoutedEventArgs e)
        {
            Findings(true);
        }

        private void NoFindings(object sender, RoutedEventArgs e)
        {
            Findings(false);
        }

        /// <summary>
        /// **Every box is set before the tree is rebuilt, not one rebuild per box.** Each of
        /// them redraws the whole tree on its own, so *All* over six findings would build a
        /// few hundred objects into it six times over.
        /// </summary>
        private void Findings(bool ticked)
        {
            _settling = true;

            try
            {
                foreach (CheckBox box in _chips) box.IsChecked = ticked;
            }
            finally
            {
                _settling = false;
            }

            Project(_compared);
        }

        /// <summary>
        /// The project as a tree, so the two panels read alike (the maintainer asked for it).
        ///
        /// **The shape comes out of the map, not out of a rule here.** A mapped object's folder
        /// already begins with TIA's own name for its tree — `Program blocks/03-ALL/adt`,
        /// `PLC data types/node` — because the walk starts at the software's root groups. All
        /// this adds is the one root the map covers: the software unit, or `*`.
        ///
        /// **A folder left empty by the tick boxes is not drawn.** Folders exist here only
        /// because something is in them, so filtering to the outdated blocks shows the folders
        /// that hold outdated blocks rather than the whole tree with four leaves in it.
        /// </summary>
        private void Project(PlcCoreComparison result)
        {
            _compared = result;

            ProjectTree.Items.Clear();

            if (result == null) return;

            TreeViewItem root = new TreeViewItem { Tag = Places.UnitOrGeneral(_scope) };

            foreach (ComparedObject one in result.Objects)
                if (Wanted(one)) Under(root, one.Found?.Folder).Items.Add(Leaf(one));

            ProjectTree.Items.Add(root);

            // A root holding nothing is a tree of one empty folder, which says less than an
            // empty panel does.
            if (Number(root) == 0) ProjectTree.Items.Clear();
            else Open(ProjectTree.Items);
        }

        /// <summary>
        /// The folder one object belongs in, made on the way down if it is not there yet. **A
        /// folder the map never put anything in cannot appear at all** — the map records objects
        /// with their paths, not folders, so an empty folder somebody created is invisible to
        /// this window. Worth knowing before it is read as "there is no such folder".
        /// </summary>
        private static TreeViewItem Under(TreeViewItem root, string folder)
        {
            TreeViewItem parent = root;

            if (string.IsNullOrEmpty(folder)) return parent;

            foreach (string name in folder.Split(new[] { Places.Separator }, StringSplitOptions.RemoveEmptyEntries))
                parent = Child(parent, name);

            return parent;
        }

        private static TreeViewItem Child(TreeViewItem parent, string name)
        {
            foreach (object one in parent.Items)
            {
                TreeViewItem item = one as TreeViewItem;
                string folder = item?.Tag as string;

                if (folder != null && string.Equals(folder, name, StringComparison.OrdinalIgnoreCase)) return item;
            }

            TreeViewItem made = new TreeViewItem { Tag = name };

            parent.Items.Add(made);

            return made;
        }

        /// <summary>
        /// One mapped object: <c>name v3.0 FB up to date</c>.
        ///
        /// **The kind is spelled as the map spells it** — `GlobalDB`, `InstanceDB`, `PlcStruct` —
        /// which is `CodingStyleNames`' vocabulary, the same one `config.json`, the coding-style
        /// report and the filter rows at the top of this very window use. `DB` would read faster
        /// and would hide the difference between a global and an instance data block, which the
        /// map does draw.
        /// </summary>
        private TreeViewItem Leaf(ComparedObject one)
        {
            StackPanel header = new StackPanel { Orientation = Orientation.Horizontal };

            Say(header, one.Found?.Name, "Ink");
            Say(header, string.IsNullOrWhiteSpace(one.Version) ? null : "  v" + one.Version, "Ink");
            Say(header, string.IsNullOrWhiteSpace(one.Found?.Kind) ? null : "  " + one.Found.Kind, "InkMuted");
            Say(header, "   " + ComparedRow.Message(one), ComparedRow.InkKey(one));

            return new TreeViewItem { Header = header, Tag = one };
        }

        /// <summary>
        /// Whether a row passes the tick boxes. **Any of its findings ticked is enough**: a block
        /// that is both outdated and split belongs under either, and hiding it unless *both* were
        /// ticked would lose it from the one filter somebody opened.
        /// </summary>
        private bool Wanted(ComparedObject one)
        {
            foreach (CheckBox box in _chips)
            {
                if (box.IsChecked != true) continue;

                Finding? finding = box.Tag as Finding?;

                if (finding == null)
                {
                    if (one.Clean) return true;
                }
                else if (one.Is(finding.Value)) return true;
            }

            return false;
        }
    }
}
