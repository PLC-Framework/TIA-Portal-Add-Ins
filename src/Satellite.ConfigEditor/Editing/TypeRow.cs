using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

using Newtonsoft.Json.Linq;

using Satellite.ConfigEditor.Document;

namespace Satellite.ConfigEditor.Editing
{
    /// <summary>
    /// One entry of one of the five lists: a TIA object type and its rules.
    ///
    /// **It also serves a section of an object rule's interface**, which is the same pair -
    /// a type from a closed set and the rules it implements - with the section's closed set
    /// and the interface-rule catalogue supplied by whoever builds it. The two stay separate
    /// types in Core, where the vocabulary is what the validator checks; here the closed set
    /// arrives from outside, so one row cannot offer the other's values.
    /// </summary>
    public sealed class TypeRow : INotifyPropertyChanged
    {
        private readonly JObject _entry;
        private readonly Action _changed;
        private readonly IReadOnlyList<string> _catalogue;

        public TypeRow(JObject entry, IReadOnlyList<string> catalogue, Action changed)
        {
            _entry = entry;
            _catalogue = catalogue;
            _changed = changed;

            AvailableTypes = new ObservableCollection<string>();
            Implemented = new ObservableCollection<RuleTag>();
            AvailableRules = new ObservableCollection<string>();

            Refresh();
        }

        /// <summary>
        /// What this row's type drop-down may offer: the types nothing else in the section
        /// is using, **plus its own** — without which a row could not display the value it
        /// already holds. Kept in step by <see cref="AppliesSection.Refresh"/>.
        /// </summary>
        public ObservableCollection<string> AvailableTypes { get; }

        /// <summary>The rules this type implements, in catalogue order.</summary>
        public ObservableCollection<RuleTag> Implemented { get; }

        /// <summary>What the + button may offer: the rules this type does not have yet.</summary>
        public ObservableCollection<string> AvailableRules { get; }

        public bool CanAddRule => AvailableRules.Count > 0;

        public string Type
        {
            get => _entry["type"]?.Value<string>();
            set
            {
                if (string.Equals(Type, value, StringComparison.Ordinal)) return;

                _entry["type"] = value;
                Notify(nameof(Type));
                _changed?.Invoke();
            }
        }

        /// <summary>The entry itself, so the section can remove it from its array.</summary>
        public JObject Entry => _entry;

        public void AddRule(string id)
        {
            if (string.IsNullOrEmpty(id)) return;

            List<string> ids = Implemented.Select(tag => tag.Id).ToList();
            if (ids.Contains(id)) return;

            ids.Add(id);
            Write(ids);
        }

        public void RemoveRule(RuleTag tag)
        {
            if (tag == null) return;

            Write(Implemented.Where(other => !ReferenceEquals(other, tag))
                             .Select(other => other.Id));
        }

        private void Write(IEnumerable<string> ids)
        {
            // Written in catalogue order, with anything unrecognised kept at the end: the
            // file should not change just because two people clicked in a different
            // sequence, and a dangling reference must survive a save so it can be seen and
            // removed rather than silently dropped.
            List<string> wanted = ids.ToList();

            IEnumerable<string> ordered =
                _catalogue.Where(wanted.Contains)
                          .Concat(wanted.Where(id => !_catalogue.Contains(id)));

            CodingStyleEditor.SetImplements(_entry, ordered);

            Refresh();
            _changed?.Invoke();
        }

        /// <summary>Rebuilds the tags and what is left to offer, from the document.</summary>
        public void Refresh()
        {
            IReadOnlyList<string> implements = CodingStyleEditor.ImplementsOf(_entry);

            Implemented.Clear();
            foreach (string id in implements)
                Implemented.Add(new RuleTag(id, _catalogue.Contains(id)));

            AvailableRules.Clear();
            foreach (string id in _catalogue.Where(id => !implements.Contains(id)))
                AvailableRules.Add(id);

            Notify(nameof(CanAddRule));
        }

        private void Notify(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
