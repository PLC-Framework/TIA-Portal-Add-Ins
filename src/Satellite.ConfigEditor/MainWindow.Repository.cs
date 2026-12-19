using System;
using System.Windows;
using System.Windows.Controls;

using Core.Config.Validation;
using Core.Secrets;

namespace Satellite.ConfigEditor
{
    /// <summary>
    /// The metadata and repository part of the window: their fields, the repository the core comes
    /// from and the token, which lives in the per-user .env and never in the file. The rest of the
    /// class is in the other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        private const string TokenReference = "${" + TokenVariable + "}";

        // ----------------------------------------------------------------- binding

        private void LoadToken()
        {
            _savedToken = DotEnv.Get(TokenVariable) ?? string.Empty;
            _tokenChanged = false;

            TokenBox.Password = _savedToken;
            TokenPlain.Text = _savedToken;

            string stored = _document.Get("coreRemoteRepositoryConfig.token");

            if (!string.IsNullOrWhiteSpace(stored) && !Variables.IsReference(stored))
            {
                // The file was written by hand with the secret in it. Worth saying loudly:
                // config.json lives inside the TIA project, and TIA projects are versioned.
                TokenNote.Text =
                    "This file holds a token literally, not as " + TokenReference + ". Saving " +
                    "will move it to the .env and leave the reference behind.";
                return;
            }

            TokenNote.Text = _savedToken.Length == 0
                ? "Empty means a public repository. Anything typed here is written to " +
                  (Core.InstallPaths.EnvFile ?? "the per-user .env") + ", never to config.json."
                : "Kept in " + (Core.InstallPaths.EnvFile ?? "the per-user .env") +
                  ". config.json only carries " + TokenReference + ".";
        }

        /// <summary>
        /// Shows what the file says. A value outside the set - a typo by hand - is added to
        /// the list and shown as it is, rather than left unselected: the next edit anywhere
        /// on the form writes the selection back, and an empty selection would have turned
        /// that typo into "no repository" without a word, where the validator now names it.
        /// </summary>
        private void SelectCoreSource(string stored)
        {
            string shown = stored ?? NoCoreSource;

            if (!CoreSourceBox.Items.Contains(shown)) CoreSourceBox.Items.Add(shown);
            CoreSourceBox.SelectedItem = shown;
        }

        /// <summary>
        /// Shows which provider the file names, and **github when it names none** - absent is
        /// not an omission but what every configuration written before the key existed says.
        ///
        /// A value outside the set is added and shown as it is, exactly as `coreSource` does:
        /// leaving the box empty would let the next edit anywhere on the form write a decision
        /// nobody made over somebody's typo, where the validator names it instead.
        /// </summary>
        private void SelectProvider(string stored)
        {
            string shown = stored ?? RepositoryValidator.GitHub;

            if (!ProviderBox.Items.Contains(shown)) ProviderBox.Items.Add(shown);
            ProviderBox.SelectedItem = shown;
        }

        private void Collect()
        {
            string coreSource = CoreSourceBox.SelectedItem as string;

            // Written as an explicit null, never removed: absent reads the same to Core, but
            // null in the file says somebody chose it.
            if (coreSource == null || coreSource == NoCoreSource) _document.SetNull("metadata.coreSource");
            else _document.Set("metadata.coreSource", coreSource);

            _document.Set("metadata.version", VersionBox.Text.Trim());
            _document.Set("metadata.author", AuthorBox.Text.Trim());
            _document.Set("metadata.description", DescriptionBox.Text);

            _document.Set("coreLocalRepositoryConfig.repository", LocalRepositoryBox.Text.Trim());
            SetCoreFolder("coreLocalRepositoryConfig", LocalCoreFolderBox.Text.Trim());

            // Optional, and emptied means none: `Set` removes the key rather than writing "",
            // which is the absence every configuration before the key existed already has.
            _document.Set("coreLocalRepositoryConfig.templateFolder", LocalTemplateBox.Text.Trim());
            _document.Set("coreLocalRepositoryConfig.dependencyFile", LocalDependencyBox.Text.Trim());

            _document.Set("coreRemoteRepositoryConfig.apiUrl", ApiUrlBox.Text.Trim());
            _document.Set("coreRemoteRepositoryConfig.owner", OwnerBox.Text.Trim());
            _document.Set("coreRemoteRepositoryConfig.repository", RemoteRepositoryBox.Text.Trim());
            _document.Set("coreRemoteRepositoryConfig.branch", BranchBox.Text.Trim());
            SetCoreFolder("coreRemoteRepositoryConfig", RemoteCoreFolderBox.Text.Trim());
            _document.Set("coreRemoteRepositoryConfig.templateFolder", RemoteTemplateBox.Text.Trim());
            _document.Set("coreRemoteRepositoryConfig.dependencyFile", RemoteDependencyBox.Text.Trim());

            // The reference, never the secret - and the provider beside it, both only when the
            // remote section is in use at all, so a purely local configuration does not grow
            // keys it will never read. The provider follows the token's rule rather than the
            // fields above it because it always has a value to write: `Set` would create the
            // whole section around it, which is the planting `ConfigDocument.Set` exists to
            // avoid for an empty one.
            if (_document.Has("coreRemoteRepositoryConfig"))
            {
                _document.Set("coreRemoteRepositoryConfig.provider", ProviderBox.SelectedItem as string);
                _document.Set("coreRemoteRepositoryConfig.token", TokenReference);
            }
        }

        /// <summary>
        /// The core's path, written under its current key.
        ///
        /// **While the former key is still in the section, an emptied box writes `""` rather
        /// than removing `coreFolder`.** The former key survives opening only when the file
        /// carried both, which is an error the operator resolves by hand; removing `coreFolder`
        /// would end that error and let the hidden `folder` stand in for a box showing nothing,
        /// with Save back on. Codex's first review found it (2026-10-01). Kept, the pair stays
        /// reported and Save stays off until `folder` is taken out.
        /// </summary>
        private void SetCoreFolder(string section, string value)
        {
            if (value.Length == 0 && _document.Has(section + "." + LegacyFolderKey))
                _document.SetEmpty(section + "." + CoreFolderKey);
            else
                _document.Set(section + "." + CoreFolderKey, value);
        }

        private void OnFieldChanged(object sender, TextChangedEventArgs e) => Touched();

        private void OnProviderChanged(object sender, SelectionChangedEventArgs e) => Touched();

        private void OnCoreSourceChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;

            Touched();
            Emphasise();
        }

        private void Touched()
        {
            if (_loading || _document == null) return;

            Collect();
            Revalidate();
        }

        /// <summary>
        /// Dims every repository section coreSource does not select - both of them when it
        /// selects none. Dimmed rather than hidden, and still editable: a project often
        /// carries both and switches between them, and hiding one would make it look lost.
        /// </summary>
        private void Emphasise()
        {
            string selected = CoreSourceBox.SelectedItem as string;

            bool local = MetadataValidator.Local.Equals(selected, StringComparison.Ordinal);
            bool remote = MetadataValidator.Remote.Equals(selected, StringComparison.Ordinal);

            LocalTitle.Opacity = local ? 1.0 : 0.45;
            LocalGrid.Opacity = local ? 1.0 : 0.45;
            RemoteTitle.Opacity = remote ? 1.0 : 0.45;
            RemoteGrid.Opacity = remote ? 1.0 : 0.45;
        }

        // ----------------------------------------------------------------- the token

        private void OnTokenChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;

            _tokenChanged = true;
            Revalidate();
        }

        /// <summary>
        /// Swap which twin is showing. Same pattern as the PLC password: a PasswordBox
        /// cannot reveal what it holds and its Password is not a dependency property, so
        /// the only way is two controls with one always collapsed. The text moves across
        /// first, then the focus and the caret - without that last part the operator is
        /// left typing into a field that is no longer there.
        /// </summary>
        private void OnTokenRevealChanged(object sender, RoutedEventArgs e)
        {
            if (TokenReveal.IsChecked == true)
            {
                _loading = true;
                try { TokenPlain.Text = TokenBox.Password; }
                finally { _loading = false; }

                TokenBox.Visibility = Visibility.Collapsed;
                TokenPlain.Visibility = Visibility.Visible;
                TokenPlain.Focus();
                TokenPlain.CaretIndex = TokenPlain.Text.Length;
            }
            else
            {
                _loading = true;
                try { TokenBox.Password = TokenPlain.Text; }
                finally { _loading = false; }

                TokenPlain.Visibility = Visibility.Collapsed;
                TokenBox.Visibility = Visibility.Visible;
                TokenBox.Focus();
            }
        }

        private void OnBrowseLocalRepository(object sender, RoutedEventArgs e)
        {
            using (System.Windows.Forms.FolderBrowserDialog dialog =
                   new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "The local core repository";
                dialog.SelectedPath = LocalRepositoryBox.Text.Trim();

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    LocalRepositoryBox.Text = dialog.SelectedPath;
            }
        }
    }
}
