using System;
using System.IO;

using Core.Secrets;

namespace Core.Config.Validation
{
    /// <summary>
    /// The checks that depend on the machine rather than on the file: a path that exists,
    /// a <c>${VAR}</c> that resolves.
    ///
    /// **Kept apart from the structural validator on purpose, and the distinction is not
    /// pedantry.** A configuration is not wrong because it is being read on a station where
    /// a drive is not mapped or the token has not been entered yet — it is *unusable here,
    /// now*, which is a different sentence and often a temporary one. The structural pass
    /// is pure and safe to run inside TIA Portal; this one touches disk, so it runs when
    /// somebody asks rather than on every load.
    ///
    /// What it deliberately does **not** do is reach the network. Whether GitHub answers is
    /// a question with a timeout attached, and a validator that can hang for thirty seconds
    /// is one nobody runs.
    /// </summary>
    public static class EnvironmentValidator
    {
        /// <param name="variables">
        /// Where a <c>${VAR}</c> in a path is resolved from. Defaults to the user's .env with
        /// the process environment behind it; a caller passes its own to test without a file.
        /// </param>
        /// <param name="tokens">
        /// The same for a token, asked by its name and the API URL it is for. Defaults to
        /// <see cref="SecretStore"/>.
        /// </param>
        public static ValidationResult Validate(
            Config config, Func<string, string> variables = null, Func<string, string, string> tokens = null)
        {
            Issues issues = new Issues();

            if (config == null) return ValidationResult.Valid;

            Func<string, string> paths = variables ?? DotEnv.Lookup;
            Func<string, string, string> secrets = tokens ?? SecretStore.Get;

            Repository(config.CoreRepo, "coreRepo", SecretStore.CoreToken, paths, secrets, issues);
            Repository(config.TemplateRepo, "templateRepo", SecretStore.TemplateToken, paths, secrets, issues);

            return new ValidationResult(issues.All);
        }

        private static void Repository(
            RepositoryConfig repository, string path, string tokenName, Func<string, string> paths,
            Func<string, string, string> tokens, Issues issues)
        {
            // No section is no repository, and a source outside the set has already been
            // reported by the structural pass.
            if (repository?.Source == RepositoryValidator.GitHub) Token(repository, path, tokenName, tokens, issues);
            else if (repository?.Source == RepositoryValidator.Local) Local(repository, path, paths, issues);
        }

        /// <summary>
        /// An absent token is a public repository, which is legitimate. A token that names one
        /// nobody has stored is the failure worth catching: it looks configured and produces an
        /// unexplained 401 much later. So is one that names something else, which nobody reads.
        /// </summary>
        private static void Token(
            RepositoryConfig repository, string path, string name, Func<string, string, string> tokens, Issues issues)
        {
            if (Variables.References(repository.Token).Count == 0) return;

            string field = Issues.Field(path, "token");
            string reference = SecretStore.ReferenceTo(name);

            if (repository.Token.Trim() != reference)
            {
                issues.Add(field, "Must be " + reference + ". Nothing else is read.");
                return;
            }

            // Not an https address: the structural pass has already said so.
            string server = SecretStore.ServerOf(repository.ApiUrl);
            if (server == null) return;

            if (string.IsNullOrEmpty(Safe(asked => tokens(asked, repository.ApiUrl), name)))
                issues.Add(field, reference + " has no token stored for " + server + ". Enter it in the config editor.");
        }

        private static void Local(
            RepositoryConfig local, string path, Func<string, string> lookup, Issues issues)
        {
            string repositoryField = Issues.Field(path, "repositoryPath");
            string folderField = Issues.Field(path, "folder");
            string indexField = Issues.Field(path, "dependencyFile");

            // Before anything is looked for: looking is what would tell a server the value.
            string whole = local.RepositoryPath + local.Folder + local.DependencyFile;

            bool refused = Refused(local.RepositoryPath, whole, repositoryField, lookup, issues);
            refused |= Refused(local.Folder, whole, folderField, lookup, issues);
            refused |= Refused(local.DependencyFile, whole, indexField, lookup, issues);

            if (refused) return;

            string unset = "is not set. Add it to the .env at " + (InstallPaths.EnvFile ?? "the per-user folder") + ".";

            // **Every ${VAR} first, in every path field, before the disk is asked anything.**
            // Whether a variable is set does not depend on whether a folder exists, so a missing
            // repository must not hide an unset variable below it. Left literal, an unset one
            // came out as "'…\${CORE_DIR}' does not exist" - true and useless - or as nothing
            // where a folder of that literal name happened to exist. Codex's first two reviews
            // found it (2026-10-01).
            bool repositoryUnset = Unresolved(local.RepositoryPath, repositoryField, lookup, unset, issues);
            bool folderUnset = Unresolved(local.Folder, folderField, lookup, unset, issues);
            bool indexUnset = Unresolved(local.DependencyFile, indexField, lookup, unset, issues);

            if (repositoryUnset) return;

            string repository = Variables.Expand(local.RepositoryPath, lookup);
            if (string.IsNullOrWhiteSpace(repository)) return;

            if (!DirectoryExists(repository))
            {
                issues.Add(repositoryField, "'" + repository + "' does not exist.");
                return;
            }

            // Only worth walking further once the root is there; otherwise every level below
            // reports the same absence again. A field whose variable is unset has been said and
            // is not looked for.
            if (folderUnset || string.IsNullOrWhiteSpace(local.Folder)) return;

            string folder = Beneath(repository, local.Folder, folderField, lookup, issues);
            if (folder == null) return;

            if (!DirectoryExists(folder))
            {
                issues.Add(folderField, "'" + folder + "' does not exist.");
                return;
            }

            if (indexUnset || string.IsNullOrWhiteSpace(local.DependencyFile)) return;

            string index = Beneath(folder, local.DependencyFile, indexField, lookup, issues);

            if (index != null && !FileExists(index))
                issues.Add(indexField, "'" + index + "' does not exist.");
        }

        private static bool Refused(
            string written, string whole, string field, Func<string, string> lookup, Issues issues)
        {
            string refusal = NetworkPath.Refusal(written, whole, lookup);
            if (refusal == null) return false;

            issues.Add(field, refusal);
            return true;
        }

        /// <summary>
        /// A path from the file joined onto one that exists, or null when it cannot be one -
        /// reported against the field it came from. Its variables have already been asked about
        /// by the caller, so only set ones arrive here.
        ///
        /// **`Path.Combine` throws on a character Windows refuses**, where `Directory.Exists`
        /// quietly answers false, and the editor runs this pass on every keystroke with nothing
        /// around it. Measured on 2026-09-30: one `|` typed into the
        /// core's folder box ended the config editor, *"Illegal characters in path"* out of
        /// `Path.Combine` in its log as the last line it wrote.
        /// </summary>
        private static string Beneath(
            string root, string relative, string field, Func<string, string> lookup, Issues issues)
        {
            string expanded = Variables.Expand(relative, lookup);

            try
            {
                // The file writes forward slashes, as a node's `file` does; the message names
                // a Windows path, as `LocalSource` resolves one, rather than half of each.
                return Path.Combine(root, expanded.Replace('/', Path.DirectorySeparatorChar));
            }
            catch (Exception)
            {
                issues.Add(field, "'" + expanded + "' is not a path Windows accepts.");
                return null;
            }
        }

        /// <summary>
        /// Reports any <c>${VAR}</c> the lookup cannot answer.
        /// </summary>
        /// <param name="problem">What to say about it, after its name.</param>
        /// <returns>True when something was left unresolved, so the caller can stop.</returns>
        private static bool Unresolved(
            string value, string path, Func<string, string> lookup, string problem, Issues issues)
        {
            bool any = false;

            foreach (string name in Variables.References(value))
            {
                if (!string.IsNullOrEmpty(Safe(lookup, name))) continue;

                issues.Add(path, "${" + name + "} " + problem);
                any = true;
            }

            return any;
        }

        private static string Safe(Func<string, string> lookup, string name)
        {
            try { return lookup(name); }
            catch (Exception) { return null; }
        }

        // A path on a disconnected share throws rather than returning false, and a
        // validator that reports "does not exist" beats one that takes the caller down.
        private static bool DirectoryExists(string path)
        {
            try { return Directory.Exists(path); }
            catch (Exception) { return false; }
        }

        private static bool FileExists(string path)
        {
            try { return File.Exists(path); }
            catch (Exception) { return false; }
        }
    }
}
