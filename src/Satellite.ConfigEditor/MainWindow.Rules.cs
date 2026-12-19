using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using Newtonsoft.Json.Linq;

using Satellite.ConfigEditor.Document;

namespace Satellite.ConfigEditor
{
    /// <summary>
    /// The rules part of the window: the coding style's two rule catalogues, the list, the detail
    /// beside it and the pattern check. The rest of the class is in the other `MainWindow.*.cs`
    /// files.
    /// </summary>
    public partial class MainWindow
    {
        // ----------------------------------------------------------------- coding style

        private void FillCodingStyle()
        {
            _style = new CodingStyleEditor(_document);

            _loading = true;
            try
            {
                FillRuleList(RuleList.SelectedItem as string);
                FillApplies();
            }
            finally
            {
                _loading = false;
            }

            ShowRule(RuleList.SelectedItem as string);
        }

        private void FillRuleList(string chosen)
        {
            IReadOnlyList<string> ids = _style.RuleIds(_catalogue);

            RuleList.ItemsSource = null;
            RuleList.ItemsSource = ids;

            // Keep the operator where they were: rebuilding the list after an edit would
            // otherwise throw them back to the top every keystroke.
            if (chosen != null && ids.Contains(chosen)) RuleList.SelectedItem = chosen;
            else if (RuleList.Items.Count > 0) RuleList.SelectedIndex = 0;
        }

        private void ShowRule(string id)
        {
            _rule = id == null ? null : _style.Rule(_catalogue, id);

            bool any = _rule != null;
            RuleDetail.IsEnabled = any;
            RemoveRuleButton.IsEnabled = any;

            _loading = true;
            try
            {
                RuleIdBox.Text = any ? id : string.Empty;
                RuleRegexBox.Text = any ? _rule["regex"]?.Value<string>() ?? string.Empty : string.Empty;
                RuleDescriptionBox.Text = any ? CodingStyleEditor.DescriptionsOf(_rule) : string.Empty;
            }
            finally
            {
                _loading = false;
            }

            ShowRegexState();
            ShowInterface();
        }

        private void OnRuleSelected(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            ShowRule(RuleList.SelectedItem as string);
        }

        private void OnAddRule(object sender, RoutedEventArgs e)
        {
            if (_style == null) return;

            JObject added = _style.AddRule(_catalogue);
            string id = added["id"].Value<string>();

            FillCodingStyle();
            RuleList.SelectedItem = id;
            ShowRule(id);

            RuleIdBox.Focus();
            RuleIdBox.SelectAll();

            Revalidate();
        }

        private void OnRemoveRule(object sender, RoutedEventArgs e)
        {
            string id = RuleList.SelectedItem as string;
            if (_style == null || id == null) return;

            // The references go with it. A rule removed but still implemented somewhere is
            // exactly the dangling reference this section exists to prevent.
            _style.RemoveRule(_catalogue, id);

            FillCodingStyle();
            Revalidate();
        }

        /// <summary>
        /// Renaming is committed on leaving the field, not per keystroke: an id is a key,
        /// and rewriting every reference on the way from "type" to "typeName" would churn
        /// the document through a dozen half-typed names.
        /// </summary>
        private void OnRuleIdCommitted(object sender, RoutedEventArgs e)
        {
            if (_loading || _style == null || _rule == null) return;

            string oldId = _rule["id"]?.Value<string>();
            string wanted = RuleIdBox.Text.Trim();

            if (wanted.Length == 0 || string.Equals(wanted, oldId, StringComparison.Ordinal))
            {
                _loading = true;
                try { RuleIdBox.Text = oldId ?? string.Empty; }
                finally { _loading = false; }
                return;
            }

            string used = _style.RenameRule(_catalogue, oldId, wanted);

            FillCodingStyle();
            RuleList.SelectedItem = used;
            ShowRule(used);

            Revalidate();

            // After Revalidate, which rewrites the status line: the other way round, the
            // one sentence explaining why the name is not what was typed never showed.
            if (!string.Equals(used, wanted, StringComparison.Ordinal))
                StatusLine.Text = "'" + wanted + "' was already taken, so the rule is called '" + used + "'.";
        }

        private void OnRuleIdKey(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter) OnRuleIdCommitted(sender, e);
        }

        private void OnRuleRegexChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _rule == null) return;

            _rule["regex"] = RuleRegexBox.Text;

            ShowRegexState();
            Revalidate();
        }

        private void OnRuleSampleChanged(object sender, TextChangedEventArgs e) => ShowRegexState();

        private void OnRuleDescriptionChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _rule == null) return;

            CodingStyleEditor.SetDescriptions(_rule, RuleDescriptionBox.Text);
            Revalidate();
        }

        private void ShowRegexState()
        {
            string pattern = RuleRegexBox.Text;
            string problem = CodingStyleEditor.RegexProblem(pattern);

            if (_rule == null)
            {
                RegexState.Text = string.Empty;
                SampleState.Text = string.Empty;
                return;
            }

            RegexState.Text = problem == null ? "compiles" : problem;
            RegexState.Foreground = problem == null ? Ok : Bad;

            bool? matches = CodingStyleEditor.Matches(pattern, RuleSampleBox.Text);

            if (matches == null)
            {
                SampleState.Text = string.Empty;
                return;
            }

            SampleState.Text = matches.Value ? "matches" : "does not match";
            SampleState.Foreground = matches.Value ? Ok : Bad;
        }

        private static readonly System.Windows.Media.Brush Ok =
            new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x7F, 0xC9, 0x8A));

        private static readonly System.Windows.Media.Brush Bad =
            new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xE2, 0x6D, 0x6D));

        private void OnCodingTab(object sender, RoutedEventArgs e)
        {
            // Checked fires while InitializeComponent is still building the tabs.
            if (RulesArea == null || AppliesArea == null || CatalogueHint == null) return;

            bool applies = AppliesTab.IsChecked == true;

            RulesArea.Visibility = applies ? Visibility.Collapsed : Visibility.Visible;
            AppliesArea.Visibility = applies ? Visibility.Visible : Visibility.Collapsed;

            RuleCatalogue wanted = InterfaceRulesTab.IsChecked == true ? RuleCatalogue.Interface : RuleCatalogue.Object;

            CatalogueHint.Text = applies
                ? "Which object rules each TIA type accepts. A name passes if it matches any of them."
                : wanted == RuleCatalogue.Interface
                    ? "Names of what lives inside an object: interface members, tags, constants. An object rule's interface says where each applies."
                    : "Names of TIA objects: blocks, tag tables, data types, text lists. Applies to says which types accept each.";

            if (applies || wanted == _catalogue) return;

            // A rename still being typed has already been committed by the time this runs:
            // clicking the tab took the focus from the id box first.
            _selectedIn[_catalogue] = RuleList.SelectedItem as string;
            _catalogue = wanted;

            if (_style == null) return;

            _selectedIn.TryGetValue(wanted, out string remembered);

            _loading = true;
            try { FillRuleList(remembered); }
            finally { _loading = false; }

            ShowRule(RuleList.SelectedItem as string);
        }
    }
}
