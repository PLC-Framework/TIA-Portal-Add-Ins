using System;
using System.Windows.Controls;

using Core.Secrets;

using Satellite.ConfigEditor.Controls;

namespace Satellite.ConfigEditor
{
    /// <summary>
    /// The metadata and the two repositories: their place in the document, and their tokens,
    /// which live encrypted in the per-user store and never in the file. The rest of the class
    /// is in the other `MainWindow.*.cs` files.
    /// </summary>
    public partial class MainWindow
    {
        private const string CoreSection = "coreRepo";
        private const string TemplateSection = "templateRepo";

        /// <summary>Something here that is neither in the file nor in the token store yet.</summary>
        private bool HasUnsaved => _document.IsDirty || HasNewToken(CoreForm) || HasNewToken(TemplateForm);

        // A repository taken out of the project takes no token with it.
        private static bool HasNewToken(RepositoryForm form) => form.RepositorySection != null && form.TokenChanged;

        private void ShowRepositories()
        {
            ShowRepository(CoreForm, CoreSection);
            ShowRepository(TemplateForm, TemplateSection);
        }

        private void ShowRepository(RepositoryForm form, string section) =>
            form.Show(
                _document.ObjectAt(section),
                apiUrl => SecretStore.Get(form.TokenVariable, apiUrl),
                apiUrl => SecretStore.Problem(form.TokenVariable, apiUrl));

        private void OnCoreChanged(object sender, EventArgs e) => PutRepository(CoreForm, CoreSection);

        private void OnTemplateChanged(object sender, EventArgs e) => PutRepository(TemplateForm, TemplateSection);

        private void PutRepository(RepositoryForm form, string section)
        {
            if (_loading || _document == null) return;

            _document.SetSection(section, form.RepositorySection);
            Revalidate();
        }

        /// <returns>False when the token could not be stored; the status line then says why.</returns>
        private bool StoreToken(RepositoryForm form)
        {
            if (!HasNewToken(form)) return true;

            string problem = SecretStore.Set(form.TokenVariable, form.ApiUrl, form.Token);

            if (problem != null)
            {
                // What went wrong with the store, never what was being written into it.
                _log.Warn(form.TokenVariable + " not stored - " + problem);
                StatusLine.Text = problem;
                return false;
            }

            // That it changed, and nothing about what it became.
            _log.Info(form.TokenVariable + (form.Token.Length == 0 ? " removed from the token store" : " stored") +
                      " for " + SecretStore.ServerOf(form.ApiUrl));

            form.TokenStored();
            return true;
        }

        private void OnFieldChanged(object sender, TextChangedEventArgs e)
        {
            if (_loading || _document == null) return;

            _document.Set("metadata.version", VersionBox.Text.Trim());
            _document.Set("metadata.author", AuthorBox.Text.Trim());
            _document.Set("metadata.description", DescriptionBox.Text);

            Revalidate();
        }
    }
}
