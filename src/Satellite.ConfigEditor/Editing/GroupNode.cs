using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Editing
{
    /// <summary>
    /// One folder in a hierarchy tree, bound to the <see cref="JObject"/> it came from.
    ///
    /// The node holds the entry rather than a copy of its name, so an edit lands in the
    /// document immediately and a save has nothing to reconcile.
    /// </summary>
    public sealed class GroupNode : INotifyPropertyChanged
    {
        private readonly Action _changed;
        private bool _isDuplicate;
        private bool _isExpanded = true;
        private bool _isSelected;

        public GroupNode(JObject entry, GroupNode parent, Action changed)
        {
            Entry = entry;
            Parent = parent;
            _changed = changed;

            Children = new ObservableCollection<GroupNode>();

            JArray groups = entry["groups"] as JArray;
            if (groups == null) return;

            foreach (JObject child in groups.OfType<JObject>())
                Children.Add(new GroupNode(child, this, changed));
        }

        public JObject Entry { get; }

        /// <summary>Null for a node at the root of its list.</summary>
        public GroupNode Parent { get; }

        public ObservableCollection<GroupNode> Children { get; }

        /// <summary>Expanded by default: a collapsed tree hides the thing being edited.</summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value) return;

                _isExpanded = value;
                Notify(nameof(IsExpanded));
            }
        }

        /// <summary>The row lit in the tree. Set to select a folder just added.</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;

                _isSelected = value;
                Notify(nameof(IsSelected));
            }
        }

        public string Name
        {
            get => Entry["name"]?.Value<string>() ?? string.Empty;
            set
            {
                if (string.Equals(Name, value, StringComparison.Ordinal)) return;

                Entry["name"] = value;
                Notify(nameof(Name));
                _changed?.Invoke();
            }
        }

        /// <summary>
        /// True when a sibling of the same parent has this name.
        ///
        /// Shown **on the node** rather than only in the message at the bottom: the
        /// validator reports the path, but in a tree the position of the mistake is what
        /// makes it obvious. Case-insensitive, because two folders called "core" and "Core"
        /// are the same folder to anybody reading the tree.
        /// </summary>
        public bool IsDuplicate
        {
            get => _isDuplicate;
            set
            {
                if (_isDuplicate == value) return;

                _isDuplicate = value;
                Notify(nameof(IsDuplicate));
            }
        }

        /// <summary>
        /// The folder name.
        ///
        /// Not decoration: a `TreeViewItem` takes its **automation name** from the bound
        /// object's `ToString()`, so without this every node announces itself as
        /// "Satellite.ConfigEditor.Editing.GroupNode" — to a screen reader as much as to a
        /// test. The `TextBlock` in the template is what the eye sees; this is what
        /// everything else sees.
        /// </summary>
        public override string ToString() => Name;

        /// <summary>The JSON array this node's children live in, created if needed.</summary>
        public JArray ChildArray()
        {
            JArray groups = Entry["groups"] as JArray;

            if (groups == null)
            {
                groups = new JArray();
                Entry["groups"] = groups;
            }

            return groups;
        }

        /// <summary>
        /// Drops the <c>groups</c> key once the last child is gone. `groups` is optional and
        /// most folders are leaves, so leaving an empty array behind would add noise to the
        /// file that means nothing.
        /// </summary>
        public void TidyChildArray()
        {
            if (Children.Count == 0) Entry.Remove("groups");
        }

        private void Notify(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
