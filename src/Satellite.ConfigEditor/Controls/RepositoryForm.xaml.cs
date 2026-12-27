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
    /// reads <see cref="Token"/> and stores it. This class never opens the store: it asks the
    /// window what is stored for the server of <see cref="ApiUrl"/>, again when that changes.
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

        private Func<string, string> _stored = apiUrl => null;
        private Func<string, string> _storeProblem = apiUrl => null;

        /// <summary>The server <see cref="_storedToken"/> is for. Null when the URL names none.</summary>
        private string _server;

        /// <summary>What the store holds, as far as this form knows; see <see cref="TokenChanged"/>.</summary>
        private string _storedToken = string.Empty;

        /// <summary>Why the store could not answer for <see cref="_server"/>, or null.</summary>
        private string _problem;

        /// <summary>The field holds a token of the operator's or the file's, not one out of the store.</summary>
        private bool _typed;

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

        /// <summary>The API URL <see cref="Token"/> is for. An empty one is github.com's, as it is to the GitHub client.</summary>
        public string ApiUrl => string.IsNullOrWhiteSpace(ApiUrlBox.Text) ? UsualApiUrl : ApiUrlBox.Text.Trim();

        /// <summary>What the token field holds. A secret: not for a message or the log.</summary>
        public string Token => TokenReveal.IsChecked == true ? TokenPlain.Text : TokenBox.Password;

        /// <summary>
        /// True when <see cref="Token"/> has to be stored, or removed if it is empty. Not when it
        /// is out of sight and the URL names no server: nothing on screen could put that right.
        /// </summary>
        public bool TokenChanged =>
            !string.Equals(Token, _storedToken, StringComparison.Ordinal) &&
            (_server != null || TokenFields.Visibility == Visibility.Visible);

        private string Source => SourceBox.SelectedItem as string;

        private string TokenReference => SecretStore.ReferenceTo(TokenVariable);

        /// <summary>A reference in the file that is not this section's, and so is not read; or null.</summary>
        private string OtherReference
        {
            get
            {
                string written = TextOf(TokenKey).Trim();
                return Variables.IsReference(written) && written != TokenReference ? written : null;
            }
        }

        /// <summary>
        /// Shows a section, and the token stored for its server.
        ///
        /// A token written in the file itself goes to the token field, over the stored one, and
        /// the section is left with the reference: saving then stores it instead of losing it.
        /// </summary>
        /// <param name="section">The live object from the document. Null when the file has none.</param>
        /// <param name="stored">The token stored for an API URL. Null or empty when there is none.</param>
        /// <param name="storeProblem">Why the one stored for it could not be read, or null.</param>
        public void Show(JObject section, Func<string, string> stored, Func<string, string> storeProblem)
        {
            _section = section ?? new JObject();
            _stored = stored;
            _storeProblem = storeProblem;

            string written = TextOf(TokenKey).Trim();
            _tokenWasInFile = written.Length > 0 && !Variables.IsReference(written);

            _loading = true;
            try
            {
                SelectSource(section == null ? NoRepository : TextOf(SourceKey));

                foreach (KeyValuePair<string, TextBox> field in _fields) field.Value.Text = TextOf(field.Key);

                ReadStored();
                FillToken(_tokenWasInFile ? written : _storedToken, _tokenWasInFile);
            }
            finally
            {
                _loading = false;
            }

            if (_tokenWasInFile) Write(TokenKey, TokenReference);

            ShowNote();
            ShowFields();
        }

        private void ReadStored()
        {
            _server = SecretStore.ServerOf(ApiUrl);
            _problem = _storeProblem(ApiUrl);

            // The file refers to something else, so what is stored is not shown as if it were its value.
            _storedToken = OtherReference == null ? _stored(ApiUrl) ?? string.Empty : string.Empty;
        }

        /// <summary>
        /// The API URL may name another server now, whose token is another. **A stored token never
        /// follows the URL to a server it was not entered for**; one that is typed and not stored
        /// yet stays, because the URL is often written after it.
        /// </summary>
        private void FollowServer()
        {
            if (SecretStore.ServerOf(ApiUrl) == _server) return;

            ReadStored();

            if (!_typed)
            {
                _loading = true;
                try { FillToken(_storedToken, false); }
                finally { _loading = false; }

                _tokenWasInFile = false;
                ShowFields();
            }

            ShowNote();
        }

        private void FillToken(string token, bool typed)
        {
            TokenBox.Password = token;
            TokenPlain.Text = token;
            _typed = typed;
        }

        /// <summary>The window stored <see cref="Token"/>, so there is nothing left to store.</summary>
        public void TokenStored()
        {
            _storedToken = Token;
            _problem = null;
            _typed = false;
            _tokenWasInFile = false;

            ShowNote();
            ShowFields();
        }

        private void ShowNote() => TokenNote.Text = Note();

        private string Note()
        {
            const string noServer = "A token is stored for the server in the API URL, and that is not an https address.";

            if (_tokenWasInFile)
                return "This file held the token itself. " +
                       (_server == null
                           ? noServer
                           : "Saving stores it for " + _server + ", encrypted for your Windows user on this computer, " +
                             "and leaves " + TokenReference + " in the file.") +
                       " If the file was ever shared or committed, revoke that token and create another.";

            if (_server == null) return noServer;

            if (OtherReference != null)
                return "This file refers to " + OtherReference + ", which is not read. A token typed here is stored " +
                       "for " + _server + " as " + TokenReference + ", and the file changes to that.";

            if (_problem != null) return _problem;

            if (_storedToken.Length > 0 && TokenChanged)
                return Token.Length == 0
                    ? "Saving removes the token stored for " + _server + " from this computer."
                    : "Saving stores this token for " + _server + " in place of the one stored for it now.";

            return _storedToken.Length == 0
                ? "Empty means a public repository. A token typed here is stored for " + _server + " and sent to no " +
                  "other server, encrypted for your Windows user on this computer, never in config.json."
                : "Stored for " + _server + " and sent to no other server, encrypted for your Windows user on this " +
                  "computer. config.json only carries " + TokenReference + ".";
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
            ApiUrlFields.Visibility = Shown(gitHub || _tokenWasInFile);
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
            if (key == ApiUrlKey) FollowServer();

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

            // A stored one with something added is still that one, and stays with its server. So is
            // one that only loses the spaces around it, which nothing that reads it counts.
            string stored = _storedToken.Trim();
            _typed = Token.Length > 0 && (stored.Length == 0 || !Token.Contains(stored));

            ShowNote();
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
