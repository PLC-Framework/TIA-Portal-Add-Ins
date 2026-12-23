using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Editing
{
    /// <summary>
    /// One of the seven trees: a JSON array of groups, and the operations on it.
    ///
    /// Add, rename and remove — **no moving**, decided deliberately. The folder names carry
    /// numeric prefixes (`00-OB`, `01-FSL`) and TIA orders them by name, so a reordering
    /// gesture would cost a fair amount of work to change nothing anybody sees.
    /// </summary>
    public sealed class GroupTree
    {
        private readonly JArray _array;
        private readonly Action _changed;

        public GroupTree(JArray array, Action changed)
        {
            _array = array;
            _changed = changed;

            Roots = new ObservableCollection<GroupNode>();

            foreach (JObject entry in array.OfType<JObject>())
                Roots.Add(new GroupNode(entry, null, changed));

            MarkDuplicates();
        }

        public ObservableCollection<GroupNode> Roots { get; }

        /// <summary>Adds a folder at the top of this concern.</summary>
        public GroupNode AddRoot()
        {
            JObject entry = new JObject { ["name"] = Unused(Roots) };
            _array.Add(entry);

            GroupNode node = new GroupNode(entry, null, _changed);
            Roots.Add(node);

            MarkDuplicates();
            _changed?.Invoke();

            return node;
        }

        /// <summary>Adds a folder inside another.</summary>
        public GroupNode AddChild(GroupNode parent)
        {
            if (parent == null) return AddRoot();

            JObject entry = new JObject { ["name"] = Unused(parent.Children) };
            parent.ChildArray().Add(entry);

            GroupNode node = new GroupNode(entry, parent, _changed);
            parent.Children.Add(node);
            parent.IsExpanded = true;

            MarkDuplicates();
            _changed?.Invoke();

            return node;
        }

        /// <summary>
        /// Removes a folder **and everything under it**. That is what deleting a folder
        /// means, and the button says so.
        /// </summary>
        public void Remove(GroupNode node)
        {
            if (node == null) return;

            node.Entry.Remove();

            if (node.Parent == null)
            {
                Roots.Remove(node);
            }
            else
            {
                node.Parent.Children.Remove(node);
                node.Parent.TidyChildArray();
            }

            MarkDuplicates();
            _changed?.Invoke();
        }

        /// <summary>
        /// Flags every node that shares a name with a sibling. Recomputed after any change,
        /// and while typing — a rule enforced only at save time is one the operator meets
        /// at the worst moment.
        /// </summary>
        public void MarkDuplicates()
        {
            Mark(Roots);
        }

        private static void Mark(IReadOnlyList<GroupNode> siblings)
        {
            // Among siblings only: the same name in a different branch is a different
            // folder, and flagging it would be wrong.
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> twice = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (GroupNode node in siblings)
                if (!seen.Add(node.Name.Trim())) twice.Add(node.Name.Trim());

            foreach (GroupNode node in siblings)
            {
                node.IsDuplicate = twice.Contains(node.Name.Trim());
                Mark(node.Children);
            }
        }

        private static string Unused(IReadOnlyList<GroupNode> siblings)
        {
            const string wanted = "New group";

            List<string> taken = siblings.Select(node => node.Name).ToList();
            if (!taken.Contains(wanted)) return wanted;

            for (int n = 2; ; n++)
            {
                string candidate = wanted + " " + n;
                if (!taken.Contains(candidate)) return candidate;
            }
        }
    }
}
