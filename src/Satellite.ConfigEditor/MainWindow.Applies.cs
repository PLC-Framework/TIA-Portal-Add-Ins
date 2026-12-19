using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using Newtonsoft.Json.Linq;

using Satellite.ConfigEditor.Document;
using Satellite.ConfigEditor.Editing;

namespace Satellite.ConfigEditor
{
    /// <summary>
    /// The per-type part of the window: the rows of "Applies to" and of an object rule's interface
    /// sections, with the menus that add to them. The rest of the class is in the other
    /// `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        private void FillApplies()
        {
            IReadOnlyList<string> catalogue = _style.RuleIds(RuleCatalogue.Object);

            _applies.Clear();

            foreach (Applies definition in CodingStyleEditor.Sections)
            {
                AppliesSection section = new AppliesSection(definition);

                foreach (JObject entry in _style.Objects(definition.Key).OfType<JObject>())
                    section.Add(entry, catalogue, OnStyleEdited);

                // Also for a section with no rows at all, so "Add type" starts out right.
                section.Refresh();

                _applies.Add(section);
            }

            AppliesList.ItemsSource = _applies;
        }

        /// <summary>A tick or a type changed: the document already has it, so just revalidate.</summary>
        private void OnStyleEdited()
        {
            if (_loading) return;

            Revalidate();
        }

        /// <summary>
        /// Builds the interface rows for the rule on screen, or hides the block when the rule
        /// is an interface rule - which names something with nothing inside it, so has no
        /// interface to show.
        /// </summary>
        private void ShowInterface()
        {
            bool objectRule = _catalogue == RuleCatalogue.Object;

            InterfaceHeader.Visibility = objectRule ? Visibility.Visible : Visibility.Collapsed;
            InterfaceArea.Visibility = objectRule ? Visibility.Visible : Visibility.Collapsed;

            // A star row keeps its share of the height with nothing in it, so hiding the
            // content is not enough: the row itself goes to nothing.
            InterfaceRow.Height = objectRule ? new GridLength(3, GridUnitType.Star) : new GridLength(0);
            InterfaceRow.MinHeight = objectRule ? 70 : 0;

            // The floor below which the detail scrolls instead of squeezing: the fields, the
            // two headings and the two boxes at their minimum - less the interface block when
            // there is none.
            RuleDetail.MinHeight = objectRule ? 400 : 280;

            _interface = null;
            InterfaceList.ItemsSource = null;

            if (objectRule && _rule != null)
            {
                _interface = new AppliesSection(CodingStyleEditor.InterfaceSections);
                IReadOnlyList<string> catalogue = _style.RuleIds(RuleCatalogue.Interface);

                foreach (JObject section in CodingStyleEditor.InterfaceOf(_rule))
                    _interface.Add(section, catalogue, OnInterfaceEdited);

                _interface.Refresh();
                InterfaceList.ItemsSource = _interface.Rows;
            }

            ShowInterfaceState();
        }

        private void ShowInterfaceState()
        {
            bool shown = _interface != null;
            bool rulesToOffer = _style != null && _style.RuleIds(RuleCatalogue.Interface).Count > 0;

            InterfaceEmpty.Visibility = shown && _interface.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // Disabled rather than offering a section nothing could fill: it would be invalid,
            // and its + would have nothing to add.
            AddSectionButton.IsEnabled = shown && rulesToOffer && _interface.CanAdd;
            AddSectionButton.ToolTip = !rulesToOffer
                ? "Add an interface rule first: a section needs a rule to answer to."
                : shown && !_interface.CanAdd
                    ? "Every section already has a row."
                    : "Add a section, then choose the interface rules its names answer to";
        }

        private void OnInterfaceEdited()
        {
            if (_loading) return;

            ShowInterfaceState();
            Revalidate();
        }

        private void OnAddSection(object sender, RoutedEventArgs e)
        {
            if (_interface == null || _rule == null || !_interface.CanAdd) return;

            Offer(sender as Button, _interface.FreeTypes.ToList(), type =>
            {
                JObject section = CodingStyleEditor.AddSection(_rule, type);

                _interface.Add(section, _style.RuleIds(RuleCatalogue.Interface), OnInterfaceEdited);
                ShowInterfaceState();
                Revalidate();
            });
        }

        private void OnRemoveSection(object sender, RoutedEventArgs e)
        {
            TypeRow row = (sender as FrameworkElement)?.Tag as TypeRow;
            if (row == null || _interface == null || _rule == null) return;

            _interface.Remove(row);

            // The last section takes the key with it: an empty interface says what an absent
            // one already does.
            CodingStyleEditor.DropEmptyInterface(_rule);

            ShowInterfaceState();
            Revalidate();
        }

        /// <summary>
        /// Offers a short list under a button and acts on the choice - or acts at once when
        /// there is only one thing to choose. Shared by every "add" here, so they all behave
        /// alike and are learnt once.
        /// </summary>
        private static void Offer(Button button, IReadOnlyList<string> choices, Action<string> choose)
        {
            if (button == null || choices.Count == 0) return;

            // Nothing to choose between, so do not make them choose.
            if (choices.Count == 1)
            {
                choose(choices[0]);
                return;
            }

            ContextMenu menu = new ContextMenu
            {
                PlacementTarget = button,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom
            };

            foreach (string choice in choices)
            {
                string chosen = choice;

                // TextBlock rather than a string header: WPF would read an underscore as a
                // keyboard accelerator, and data_container would lose it.
                MenuItem item = new MenuItem { Header = new TextBlock { Text = choice } };
                item.Click += (s, args) => choose(chosen);

                menu.Items.Add(item);
            }

            menu.IsOpen = true;
        }

        /// <summary>
        /// Offers the types this section still has free. Only the free ones: a second row
        /// for a type that already has one says nothing the first does not, and only raises
        /// the question of which of the two counts.
        /// </summary>
        private void OnAddType(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            AppliesSection section = button?.Tag as AppliesSection;

            if (section == null || _style == null || !section.CanAdd) return;

            Offer(button, section.FreeTypes.ToList(), type => AddType(section, type));
        }

        private void AddType(AppliesSection section, string type)
        {
            JObject entry = _style.AddObject(section.Definition.Key, type);

            section.Add(entry, _style.RuleIds(RuleCatalogue.Object), OnStyleEdited);
            Revalidate();
        }

        /// <summary>
        /// Offers the rules this type does not implement yet — the same shape as "Add
        /// type", so it is learnt once. Building the menu from the catalogue is also what
        /// keeps a dangling reference from being created here in the first place.
        /// </summary>
        private void OnAddRuleToType(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            TypeRow row = button?.Tag as TypeRow;

            if (row == null || !row.CanAddRule) return;

            // A copy: adding changes what the row has left to offer.
            Offer(button, row.AvailableRules.ToList(), id => { row.AddRule(id); Revalidate(); });
        }

        /// <summary>The cross on a tag - in Applies to, or in an object rule's interface.</summary>
        private void OnRemoveRuleFromType(object sender, RoutedEventArgs e)
        {
            RuleTag tag = (sender as FrameworkElement)?.Tag as RuleTag;
            if (tag == null) return;

            IEnumerable<TypeRow> rows = _applies.SelectMany(section => section.Rows);
            if (_interface != null) rows = rows.Concat(_interface.Rows);

            // The row it belongs to is whichever holds this exact tag.
            TypeRow row = rows.FirstOrDefault(candidate => candidate.Implemented.Contains(tag));

            row?.RemoveRule(tag);
            Revalidate();
        }

        private void OnRemoveType(object sender, RoutedEventArgs e)
        {
            TypeRow row = (sender as FrameworkElement)?.Tag as TypeRow;
            if (row == null) return;

            foreach (AppliesSection section in _applies)
            {
                if (!section.Rows.Contains(row)) continue;

                // The section owns both halves: the row and the entry behind it.
                section.Remove(row);
                break;
            }

            Revalidate();
        }
    }
}
