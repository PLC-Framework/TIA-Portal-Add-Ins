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
    /// One of the five lists, ready to bind.
    ///
    /// **A type appears at most once per section.** A second row for the same type would
    /// say nothing the first does not: the pairing of a TIA object type with the rules it
    /// accepts is already complete, and two of them only raise the question of which one
    /// counts. So a type in use is offered nowhere it could be duplicated — neither by
    /// "Add type" nor by another row's drop-down.
    /// </summary>
    public sealed class AppliesSection : INotifyPropertyChanged
    {
        public AppliesSection(Applies definition)
        {
            Definition = definition;
            Rows = new ObservableCollection<TypeRow>();
            FreeTypes = new ObservableCollection<string>();
        }

        public Applies Definition { get; }

        public string Title => Definition.Title;

        public ObservableCollection<TypeRow> Rows { get; }

        /// <summary>The types no row is using, which is what "Add type" may offer.</summary>
        public ObservableCollection<string> FreeTypes { get; }

        /// <summary>False when every type of the closed set already has a row.</summary>
        public bool CanAdd => FreeTypes.Count > 0;

        /// <summary>
        /// Adds a row and keeps the drop-downs honest.
        ///
        /// The section wraps the caller's callback rather than leaving the window to
        /// remember: every change to a row can change what the *other* rows may offer, and
        /// a refresh that depends on somebody remembering is one that eventually is not
        /// done.
        /// </summary>
        public TypeRow Add(JObject entry, IReadOnlyList<string> catalogue, Action changed)
        {
            TypeRow row = new TypeRow(entry, catalogue, () =>
            {
                Refresh();
                changed?.Invoke();
            });

            Rows.Add(row);
            Refresh();

            return row;
        }

        public void Remove(TypeRow row)
        {
            if (!Rows.Remove(row)) return;

            row.Entry.Remove();
            Refresh();
        }

        /// <summary>
        /// Recomputes what every type drop-down may show. Called after anything that
        /// changes which types are taken: adding a row, removing one, or changing one's
        /// type.
        /// </summary>
        public void Refresh()
        {
            HashSet<string> used = new HashSet<string>(
                Rows.Select(row => row.Type).Where(type => type != null), StringComparer.Ordinal);

            Sync(FreeTypes, Definition.Types.Where(type => !used.Contains(type)));

            foreach (TypeRow row in Rows)
            {
                // Its own value first, so the drop-down opens on what the row actually
                // holds rather than on whatever happens to be free.
                IEnumerable<string> offered = Definition.Types
                    .Where(type => !used.Contains(type) ||
                                   string.Equals(type, row.Type, StringComparison.Ordinal));

                Sync(row.AvailableTypes, offered);
            }

            Notify(nameof(CanAdd));
        }

        /// <summary>
        /// Brings a bound collection to a wanted state **in place**.
        ///
        /// Clearing and refilling would be shorter and wrong: a ComboBox whose ItemsSource
        /// empties loses its selection, and the row would come back blank — which then
        /// writes an empty type into the document.
        /// </summary>
        private static void Sync(ObservableCollection<string> target, IEnumerable<string> wanted)
        {
            List<string> list = wanted.ToList();

            for (int i = target.Count - 1; i >= 0; i--)
                if (!list.Contains(target[i])) target.RemoveAt(i);

            for (int i = 0; i < list.Count; i++)
            {
                int at = target.IndexOf(list[i]);

                if (at < 0) target.Insert(i, list[i]);
                else if (at != i) target.Move(at, i);
            }
        }

        private void Notify(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public event PropertyChangedEventHandler PropertyChanged;
    }
}
