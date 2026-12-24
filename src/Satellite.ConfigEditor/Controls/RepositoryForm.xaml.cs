using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

using Core.Config.Validation;
using Core.Secrets;

using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Controls
{
    /// <summary>
    /// The fields of one repository section, <c>coreRepo</c> or <c>templateRepo</c>: where it is,
    /// what that source needs, and its token. The window uses it twice, once per section.
    ///
    /// **It edits the section's own JSON object in place**, and writes a key only when its field
    /// no longer says what the key does: a key nobody touched, or that this editor has never
    /// heard of, stays as it was.
    ///
    /// **The token is never put in that object.** The object carries a reference; the window
    /// reads <see cref="Token"/> and stores it. This class neither reads nor writes the store.
    /// </summary>
    public partial class RepositoryForm : UserControl
    {
        /// <summary>The drop-down's word for a project without this repository. Never written.</summary>
        internal const string NoRepository = "none";

        private const string SourceKey = "source";
        private const string RepositoryPathKey = "repositoryPath";
        private const string ApiUrlKey = "apiUrl";
        private const string OwnerKey = "owner";
        private const string RepositoryKey = "repository";
        private const string BranchKey = "branch";
        private const string TokenKey = "token";
        private const string FolderKey = "folder";
        private const string DependencyFileKey = "dependencyFile";

        private const string UsualApiUrl = "https://api.github.com/";
        private const string UsualBranch = "main";

        /// <summary>The order a section is written in, so a key added late lands where it is looked for.</summary>
        private static readonly string[] Order =
        {
            SourceKey, RepositoryPathKey, ApiUrlKey, OwnerKey, RepositoryKey, BranchKey,
            TokenKey, FolderKey, DependencyFileKey
        };

        private readonly Dictionary<string, TextBox> _fields;

        private JObject _section = new JObject();

        /// <summary>True while the controls are being filled, so that filling them is not an edit.</summary>
        private bool _loading;

        /// <summary>What the store holds, as far as this form knows; see <see cref="TokenChanged"/>.</summary>
        private string _storedToken = string.Empty;

        /// <summary>The file held the token itself, so its field shows whatever the source is.</summary>
        private bool _tokenWasInFile;

        public RepositoryForm()
        {
            InitializeComponent();

            _fields = new Dictionary<string, TextBox>
            {
                { RepositoryPathKey, RepositoryPathBox },
                { ApiUrlKey, ApiUrlBox },
                { OwnerKey, OwnerBox },
                { RepositoryKey, RepositoryBox },
                { BranchKey, BranchBox },
                { FolderKey, FolderBox },
                { DependencyFileKey, DependencyFileBox }
            };

            ShowFields();
        }

        /// <summary>Raised after an edit, with <see cref="RepositorySection"/> and <see cref="Token"/> already up to date.</summary>
        public event EventHandler Changed;

        /// <summary>The name this section's token is stored under, such as <c>CORE_REPO_TOKEN</c>.</summary>
        public string TokenVariable { get; set; }

        /// <summary>What <c>folder</c> is filled with when a source is chosen and it is empty.</summary>
        public string UsualFolder { get; set; }

        /// <summary>What <c>dependencyFile</c> is filled with when a source is chosen and it is empty.</summary>
        public string UsualDependencyFile { get; set; }

        /// <summary>
        /// The section as it should be written, or null when the project does not use this
        /// repository. The object survives choosing "none", so choosing a source again brings
        /// everything back until the window closes.
        /// </summary>
        public JObject RepositorySection => Source == NoRepository ? null : _section;

        /// <summary>What the token field holds. A secret: not for a message or the log.</summary>
        public string Token => TokenReveal.IsChecked == true ? TokenPlain.Text : TokenBox.Password;

        /// <summary>True when <see cref="Token"/> has to be stored, or removed if it is empty.</summary>
        public bool TokenChanged => !string.Equals(Token, _storedToken, StringComparison.Ordinal);

        private string Source => SourceBox.SelectedItem as string;

        private string TokenReference => "${" + TokenVariable + "}";

        /// <summary>
        /// Shows a section, and the token stored for it.
        ///
        /// A token written in the file itself goes to the token field, over the stored one, and
        /// the section is left with the reference: saving then stores it instead of losing it.
        /// </summary>
        /// <param name="section">The live object from the document. Null when the file has none.</param>
        /// <param name="storedToken">Null or empty when there is none.</param>
        /// <param name="storeProblem">Why the stored token could not be read, or null.</param>
        public void Show(JObject section, string storedToken, string storeProblem)
        {
            _section = section ?? new JObject();
            _storedToken = storedToken ?? string.Empty;

            string written = TextOf(TokenKey);
            _tokenWasInFile = written.Trim().Length > 0 && !Variables.IsReference(written);

            bool otherReference = Variables.IsReference(written) && written.Trim() != TokenReference;

            // The stored token is not the one this file reads, so it is not shown as if it were.
            if (otherReference) _storedToken = string.Empty;

            _loading = true;
            try
            {
                SelectSource(section == null ? NoRepository : TextOf(SourceKey));

                foreach (KeyValuePair<string, TextBox> field in _fields) field.Value.Text = TextOf(field.Key);

                string token = _tokenWasInFile ? written.Trim() : _storedToken;
                TokenBox.Password = token;
                TokenPlain.Text = token;
            }
            finally
            {
                _loading = false;
            }

            if (_tokenWasInFile) Write(TokenKey, TokenReference);

            TokenNote.Text = NoteFor(otherReference ? written.Trim() : null, storeProblem);
            ShowFields();
        }

        /// <summary>The window stored <see cref="Token"/>, so there is nothing left to store.</summary>
        public void TokenStored()
        {
            _storedToken = Token;
            _tokenWasInFile = false;

            TokenNote.Text = NoteFor(null, null);
            ShowFields();
        }

        private string NoteFor(string otherReference, string storeProblem)
        {
            if (_tokenWasInFile)
                return "This file held the token itself. Saving stores it encrypted for your Windows user on this " +
                       "computer and leaves " + TokenReference + " in the file. If the file was ever shared or " +
                       "committed, revoke that token and create another.";

            if (otherReference != null)
                return "This file reads its token from " + otherReference + ". A token typed here is stored as " +
                       TokenReference + ", and the file changes to that.";

            if (storeProblem != null) return storeProblem;

            return _storedToken.Length == 0
                ? "Empty means a public repository. A token typed here is stored encrypted for your Windows user on " +
                  "this computer, never in config.json."
                : "Stored encrypted for your Windows user on this computer. config.json only carries " +
                  TokenReference + ".";
        }

        /// <summary>
        /// Shows what the file says. A value outside the set is added and shown as it is, where
        /// the validator names it. A section with no source, or with the word "none", which is
        /// this drop-down's and not the file's, is left unselected: showing it as "none" would
        /// take out of the file a section nobody asked to remove.
        /// </summary>
        private void SelectSource(string source)
        {
            SourceBox.Items.Clear();
            SourceBox.Items.Add(NoRepository);
            SourceBox.Items.Add(RepositoryValidator.Local);
            SourceBox.Items.Add(RepositoryValidator.GitHub);

            bool written = _section.Property(SourceKey) != null;

            if (source.Length == 0 || (written && source == NoRepository))
            {
                SourceBox.SelectedItem = null;
                return;
            }

            if (!SourceBox.Items.Contains(source)) SourceBox.Items.Add(source);
            SourceBox.SelectedItem = source;
        }

        /// <summary>Only the fields the source uses. The others keep what they hold, here and in the file.</summary>
        private void ShowFields()
        {
            bool gitHub = Source == RepositoryValidator.GitHub;
            bool used = Source != null && Source != NoRepository;

            LocalFields.Visibility = Shown(Source == RepositoryValidator.Local);
            RemoteFields.Visibility = Shown(gitHub);
            CommonFields.Visibility = Shown(used);
            TokenFields.Visibility = Shown(gitHub || _tokenWasInFile);
        }

        private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

        // ----------------------------------------------------------------- editing

        private void OnSourceChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            if (Source != NoRepository)
            {
                Write(SourceKey, Source);
                FillUsual();
            }

            ShowFields();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>The usual values, only into what is empty and only for the source just chosen.</summary>
        private void FillUsual()
        {
            FillEmpty(FolderKey, UsualFolder);
            FillEmpty(DependencyFileKey, UsualDependencyFile);

            if (Source != RepositoryValidator.GitHub) return;

            FillEmpty(ApiUrlKey, UsualApiUrl);
            FillEmpty(BranchKey, UsualBranch);

            if (TextOf(TokenKey).Length == 0) Write(TokenKey, TokenReference);
        }

        private void FillEmpty(string key, string usual)
        {
            if (string.IsNullOrWhiteSpace(_fields[key].Text)) SetField(key, usual ?? string.Empty);
        }

        /// <summary>Fills one field without raising an edit of its own.</summary>
        private void SetField(string key, string value)
        {
            _loading = true;
            try { _fields[key].Text = value; }
            finally { _loading = false; }

            Write(key, value);
        }

        private void OnFieldChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading) return;

            string key = _fields.First(field => ReferenceEquals(field.Value, sender)).Key;

            Write(key, _fields[key].Text.Trim());
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnBrowse(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "The repository's root folder";
                dialog.SelectedPath = RepositoryPathBox.Text.Trim();

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    RepositoryPathBox.Text = dialog.SelectedPath;
            }
        }

        // ----------------------------------------------------------------- the token

        private void OnTokenChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            // A token that is typed is only read if the file refers to it.
            if (Token.Length > 0) Write(TokenKey, TokenReference);

            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Swaps which twin is showing. A PasswordBox cannot reveal what it holds, so there are
        /// two controls with one always collapsed: the text moves across first, then the focus.
        /// </summary>
        private void OnTokenRevealChanged(object sender, RoutedEventArgs e)
        {
            bool reveal = TokenReveal.IsChecked == true;

            _loading = true;
            try
            {
                if (reveal) TokenPlain.Text = TokenBox.Password;
                else TokenBox.Password = TokenPlain.Text;
            }
            finally
            {
                _loading = false;
            }

            TokenBox.Visibility = Shown(!reveal);
            TokenPlain.Visibility = Shown(reveal);

            if (reveal)
            {
                TokenPlain.Focus();
                TokenPlain.CaretIndex = TokenPlain.Text.Length;
            }
            else
            {
                TokenBox.Focus();
            }
        }

        // ----------------------------------------------------------------- the JSON object

        /// <summary>A key's text, or an empty string when it is absent, null or not a plain value.</summary>
        private string TextOf(string key) => (_section[key] as JValue)?.Value?.ToString() ?? string.Empty;

        /// <summary>Writes a key, or takes it out when it is left empty. Nothing happens if it already says that.</summary>
        private void Write(string key, string value)
        {
            if (value == TextOf(key)) return;

            if (value.Length == 0)
            {
                _section.Remove(key);
                return;
            }

            if (_section.Property(key) != null)
            {
                _section[key] = value;
                return;
            }

            JProperty previous = Order.TakeWhile(name => name != key).Reverse()
                .Select(name => _section.Property(name)).FirstOrDefault(property => property != null);

            if (previous == null) _section.AddFirst(new JProperty(key, value));
            else previous.AddAfterSelf(new JProperty(key, value));
        }
    }
}
