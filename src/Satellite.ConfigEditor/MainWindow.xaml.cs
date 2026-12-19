using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using Core;
using Core.Config;
using Core.Config.Validation;
using Core.Logging;
using Core.Secrets;

using Newtonsoft.Json.Linq;

using Satellite.ConfigEditor.Document;
using Satellite.ConfigEditor.Editing;
using Satellite.ConfigEditor.Handoff;

// System.Windows.Controls declares a ValidationResult of its own - WPF's, for binding
// validation - so the plain name is ambiguous in any window that also validates a
// document. Aliasing the one meant here beats renaming Core's type, which is correct
// where it lives.
using ValidationResult = Core.Config.Validation.ValidationResult;

namespace Satellite.ConfigEditor
{
    public partial class MainWindow : Window
    {
        /// <summary>
        /// The one secret this editor owns. config.json always carries the literal
        /// <c>${REPO_TOKEN}</c>; the value lives in the per-user .env, because the
        /// project folder is under version control.
        /// </summary>
        private const string TokenVariable = "REPO_TOKEN";

        /// <summary>
        /// The drop-down's word for a null coreSource. Shown, never written: the file gets a
        /// JSON null, which is what Core and the schema both read as "no repository".
        /// </summary>
        private const string NoCoreSource = "none";

        /// <summary>
        /// The core's path inside either repository, and the name it had until 2026-09-30 -
        /// renamed on opening, so the editor only ever writes the first.
        /// </summary>
        private const string CoreFolderKey = "coreFolder";
        private const string LegacyFolderKey = "folder";

        private readonly EditorRequest _request;
        private readonly ObservableCollection<Section> _sections = new ObservableCollection<Section>();

        private ConfigDocument _document;
        private string _configPath;

        /// <summary>
        /// True while the controls are being filled from the document. Without it every
        /// load would look like an edit, and the window would open already dirty.
        /// </summary>
        private bool _loading;

        private string _savedToken;
        private bool _tokenChanged;

        /// <summary>
        /// Where this window records what it opened and what it wrote. **The token is never
        /// handed to it** - only that the .env was written - which keeps the secret out of the
        /// file rather than trusting the masking to catch it.
        /// </summary>
        private readonly Log _log;

        /// <summary>The template this unsaved document started from, so Revert goes back to the same one.</summary>
        private TemplateSource _startedFrom = TemplateSource.System;

        private CodingStyleEditor _style;
        private readonly ObservableCollection<AppliesSection> _applies =
            new ObservableCollection<AppliesSection>();

        private JObject _rule;

        /// <summary>Which catalogue the rule list and the detail beside it are showing.</summary>
        private RuleCatalogue _catalogue = RuleCatalogue.Object;

        /// <summary>
        /// The rule last selected in each catalogue, so switching tabs and back returns to
        /// it rather than to the top of the list.
        /// </summary>
        private readonly Dictionary<RuleCatalogue, string> _selectedIn = new Dictionary<RuleCatalogue, string>();

        /// <summary>The selected object rule's interface sections, ready to bind. Null otherwise.</summary>
        private AppliesSection _interface;

        private HierarchyEditor _hierarchy;
        private GroupTree _tree;
        private GroupNode _group;

        /// <summary>A window with no log, for anything that builds one by hand.</summary>
        public MainWindow(EditorRequest request)
            : this(request, null)
        {
        }

        public MainWindow(EditorRequest request, Log log)
        {
            _log = log ?? Log.Nothing();

            InitializeComponent();

            // In the title bar, so it reaches every screenshot a tester sends
            // without them having to go and find it.
            Title = "Config editor " + Product.Version;

            _request = request;

            _sections.Add(new Section("Metadata", "metadata"));
            _sections.Add(new Section("Repository", "coreRemoteRepositoryConfig", "coreLocalRepositoryConfig"));
            _sections.Add(new Section("Hierarchy", "projectConfig.hierarchy"));
            _sections.Add(new Section("Coding style", "projectConfig.codingStyle"));

            Nav.ItemsSource = _sections;

            CoreSourceBox.Items.Add(MetadataValidator.Local);
            CoreSourceBox.Items.Add(MetadataValidator.Remote);
            CoreSourceBox.Items.Add(NoCoreSource);

            // One item today, and a drop-down all the same: the set is closed, so it is chosen
            // rather than typed - which is what makes a second provider a line here instead of
            // a class of typo to validate against.
            ProviderBox.Items.Add(RepositoryValidator.GitHub);

            // The tab's Checked fired before the areas it switches existed, so the hint beside
            // the tabs is set once more now that they do.
            OnCodingTab(this, null);

            Header.Subtitle = EditorStatus.Subtitle(request);

            // Handed over by the Add-In, so the column can name it from the first thing opened.
            if (!string.IsNullOrWhiteSpace(request.ProjectDirectory))
                _log.About(request.ProjectName ?? Path.GetFileName(request.ProjectDirectory.TrimEnd('\\')),
                           request.ProjectDirectory);

            Open(Resolve(request.ProjectDirectory));

            // After Open, which empties the status line: what arrived broken is the first thing
            // worth reading on a form that otherwise looks like one started by hand.
            if (request.Problem != null)
                StatusLine.Text = request.Problem + " Choose the project's folder instead.";
        }

        // ----------------------------------------------------------------- opening

        private void Open(string path)
        {
            _configPath = path;

            if (string.IsNullOrWhiteSpace(path))
            {
                _log.Info("opened with no project");
                ShowMissing("No project was handed over.",
                            "Choose the folder of a TIA project to edit its configuration.");
                return;
            }

            if (!File.Exists(path))
            {
                _log.Info("opened " + path + " - no configuration yet");
                ShowMissing("This project has no configuration yet.", path);
                return;
            }

            _document = ConfigDocument.Load(path, out string error);

            if (_document == null)
            {
                _log.Warn("opened " + path + " - it does not parse: " + error);

                // A file that exists but cannot be parsed is NOT offered a template: that
                // button would overwrite whatever is in there, and a file somebody broke by
                // hand is still a file somebody wants back.
                ShowBroken(error, path);
                return;
            }

            _log.Info("opened " + path + " - " + EditorStatus.Counted(_document.Validate()));

            Fill();
            Show(_sections[0]);
        }

        private void ShowMissing(string message, string path)
        {
            _document = null;

            MissingText.Text = message;
            MissingPath.Text = path ?? string.Empty;
            CreateButtons.Visibility = string.IsNullOrWhiteSpace(_configPath)
                ? Visibility.Collapsed
                : Visibility.Visible;

            // Asked every time the panel is shown, not once: creating from the system
            // template can leave the user file behind, and a window reopened on another
            // project should offer it.
            bool userTemplate = ConfigTemplate.UserTemplateExists;
            CreateUserButton.IsEnabled = userTemplate;
            CreateUserButton.ToolTip = userTemplate
                ? "Your own template, at " + ConfigTemplate.Path
                : "No user template at " + ConfigTemplate.Path + ". Creating from the system template leaves one there to customise.";

            NavPanel.Visibility = Visibility.Collapsed;
            OnlyVisible(MissingPanel);
            Working(false);
            StatusLine.Text = string.Empty;
        }

        private void ShowBroken(string error, string path)
        {
            _document = null;

            MissingText.Text = "This configuration could not be opened.";
            MissingPath.Text = path + Environment.NewLine + Environment.NewLine + error;

            // Deliberately no "create from template" here - see Open().
            CreateButtons.Visibility = Visibility.Collapsed;

            NavPanel.Visibility = Visibility.Collapsed;
            OnlyVisible(MissingPanel);
            Working(false);
            StatusLine.Text = "Fix the file by hand, then reopen this window.";
        }

        private void OnCreateFromSystemTemplate(object sender, RoutedEventArgs e) => CreateFrom(TemplateSource.System);

        private void OnCreateFromUserTemplate(object sender, RoutedEventArgs e) => CreateFrom(TemplateSource.User);

        /// <returns>False when that template could not be used; the status line then says why.</returns>
        private bool CreateFrom(TemplateSource source)
        {
            ConfigDocument created = ConfigDocument.FromTemplate(_configPath, source, out string note);
            string which = source == TemplateSource.User ? "user" : "system";

            if (created == null)
            {
                _log.Warn("the " + which + " template could not be used - " + (note ?? "no reason given"));

                // The panel stays as it was, so the other template is still one click away.
                StatusLine.Text = note ?? "The template could not be loaded.";
                return false;
            }

            _log.Info("started from the " + which + " template" + (note == null ? string.Empty : " - " + note));

            _document = created;
            _startedFrom = source;

            NavPanel.Visibility = Visibility.Visible;
            Fill();
            Show(_sections[0]);

            // After Fill, whose Revalidate rewrites the status line. Nothing is on disk yet:
            // this is a document in memory until Save, so backing out costs nothing.
            string started = "Started from the " + (source == TemplateSource.User ? "user" : "system") +
                             " template. Nothing is written until you save.";

            StatusLine.Text = note == null ? started : started + " " + note;
            return true;
        }

        private void OnChooseProject(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dialog =
                   new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description =
                    "The TIA project folder - the one holding " + ConfigPaths.Folder +
                    ". Picking " + ConfigPaths.Folder + " itself works too.";

                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

                // A window started by hand learns its project here, so this is where the
                // column starts naming it.
                _log.About(Path.GetFileName(dialog.SelectedPath.TrimEnd('\\')), dialog.SelectedPath);

                NavPanel.Visibility = Visibility.Visible;
                Open(Resolve(dialog.SelectedPath));
            }
        }

        private static string Resolve(string chosen) => ConfigLocation.Resolve(chosen);

        private void Fill()
        {
            // The core's path was "folder" until the templates arrived beside it. Renamed on the
            // tree, so a file migrates the first time somebody saves it and nobody has to know
            // the key ever had another name - the way `rules` became `objectRules`.
            _document.RenameKey("coreLocalRepositoryConfig", LegacyFolderKey, CoreFolderKey);
            _document.RenameKey("coreRemoteRepositoryConfig", LegacyFolderKey, CoreFolderKey);

            _loading = true;
            try
            {
                SelectCoreSource(_document.Get("metadata.coreSource"));
                VersionBox.Text = _document.Get("metadata.version") ?? string.Empty;
                AuthorBox.Text = _document.Get("metadata.author") ?? string.Empty;
                DescriptionBox.Text = _document.Get("metadata.description") ?? string.Empty;

                LocalRepositoryBox.Text = _document.Get("coreLocalRepositoryConfig.repository") ?? string.Empty;
                LocalCoreFolderBox.Text = _document.Get("coreLocalRepositoryConfig.coreFolder") ?? string.Empty;
                LocalTemplateBox.Text = _document.Get("coreLocalRepositoryConfig.templateFolder") ?? string.Empty;
                LocalDependencyBox.Text = _document.Get("coreLocalRepositoryConfig.dependencyFile") ?? string.Empty;

                SelectProvider(_document.Get("coreRemoteRepositoryConfig.provider"));

                ApiUrlBox.Text = _document.Get("coreRemoteRepositoryConfig.apiUrl") ?? string.Empty;
                OwnerBox.Text = _document.Get("coreRemoteRepositoryConfig.owner") ?? string.Empty;
                RemoteRepositoryBox.Text = _document.Get("coreRemoteRepositoryConfig.repository") ?? string.Empty;
                BranchBox.Text = _document.Get("coreRemoteRepositoryConfig.branch") ?? string.Empty;
                RemoteCoreFolderBox.Text = _document.Get("coreRemoteRepositoryConfig.coreFolder") ?? string.Empty;
                RemoteTemplateBox.Text = _document.Get("coreRemoteRepositoryConfig.templateFolder") ?? string.Empty;
                RemoteDependencyBox.Text = _document.Get("coreRemoteRepositoryConfig.dependencyFile") ?? string.Empty;

                LoadToken();
            }
            finally
            {
                _loading = false;
            }

            FillCodingStyle();
            FillHierarchy();
            Emphasise();
            Revalidate();
        }

        private string CurrentToken() =>
            TokenReveal.IsChecked == true ? TokenPlain.Text : TokenBox.Password;

        // ----------------------------------------------------------------- validation

        private void Revalidate()
        {
            if (_document == null) return;

            ValidationResult structural = _document.Validate();
            ValidationResult environmental = _document.ValidateEnvironment();

            foreach (Section section in _sections)
                section.HasIssues = structural.Issues.Any(issue => section.Owns(issue.Path));

            SaveButton.IsEnabled = structural.IsValid;
            RevertButton.IsEnabled = _document.IsDirty || _tokenChanged;

            StatusLine.Text = EditorStatus.Summarise(structural, environmental, _document.IsDirty || _tokenChanged);
        }

        // ----------------------------------------------------------------- commands

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (_document == null) return;

            ValidationResult structural = _document.Validate();

            if (!structural.IsValid)
            {
                _log.Warn("save refused - " + EditorStatus.Counted(structural));
                StatusLine.Text = "Cannot save while there are problems.";
                return;
            }

            // The secret first. If the .env cannot be written there is no point leaving a
            // config.json behind that references a variable nobody set.
            if (_tokenChanged)
            {
                string problem = DotEnv.Set(TokenVariable, CurrentToken());

                if (problem != null)
                {
                    // What went wrong with the file, never what was being written into it.
                    _log.Warn(TokenVariable + " not written to the .env - " + problem);
                    StatusLine.Text = problem;
                    return;
                }

                // That it changed, and nothing about what it became.
                _log.Info(TokenVariable + " written to the .env");

                _savedToken = CurrentToken();
                _tokenChanged = false;
            }

            string error = _document.Save(out string note);

            if (error != null) _log.Warn("save failed - " + _document.Path + " - " + error);
            else _log.Info("saved " + _document.Path + (note == null ? string.Empty : " - " + note));

            StatusLine.Text = error ?? ("Saved to " + _document.Path + (note == null ? string.Empty : "  " + note));
            Revalidate();
        }

        private void OnRevert(object sender, RoutedEventArgs e)
        {
            if (_document == null) return;

            _log.Info("reverted");

            if (File.Exists(_configPath))
            {
                Open(_configPath);
                StatusLine.Text = "Reverted to what is on disk.";
                return;
            }

            // Never saved: reverting means going back to the template it started from - the
            // same one, not whichever the editor would have picked.
            if (CreateFrom(_startedFrom))
                StatusLine.Text = "Reverted to the " + (_startedFrom == TemplateSource.User ? "user" : "system") + " template.";
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (_document == null || (!_document.IsDirty && !_tokenChanged)) return;

            MessageBoxResult answer = MessageBox.Show(
                this,
                "There are unsaved changes. Close anyway?",
                "Config editor",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes) e.Cancel = true;
            else _log.Info("closed with unsaved changes, discarded");
        }

        // ----------------------------------------------------------------- navigation

        private void OnSectionChanged(object sender, SelectionChangedEventArgs e)
        {
            Section section = Nav.SelectedItem as Section;
            if (section != null) Show(section);
        }

        private void Show(Section section)
        {
            if (!ReferenceEquals(Nav.SelectedItem, section)) Nav.SelectedItem = section;

            if (!section.Editable)
            {
                LaterTitle.Text = section.Name;
                OnlyVisible(LaterPanel);
                return;
            }

            if (section.Name == "Metadata") OnlyVisible(MetadataPanel);
            else if (section.Name == "Repository") OnlyVisible(RepositoryPanel);
            else if (section.Name == "Hierarchy") OnlyVisible(HierarchyPanel);
            else OnlyVisible(CodingStylePanel);
        }

        private void OnlyVisible(UIElement panel)
        {
            foreach (UIElement candidate in new UIElement[]
                     { MetadataPanel, RepositoryPanel, HierarchyPanel, CodingStylePanel,
                       LaterPanel, MissingPanel })
            {
                candidate.Visibility = ReferenceEquals(candidate, panel)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private void Working(bool editable)
        {
            SaveButton.IsEnabled = editable;
            RevertButton.IsEnabled = editable;
        }
    }
}
