using System;

namespace Core.Config.Validation
{
    /// <summary>
    /// The two repository sections, <c>coreRepo</c> and <c>templateRepo</c>: the same shape and
    /// the same rules, each checked on its own.
    /// </summary>
    public static class RepositoryValidator
    {
        /// <summary>A repository in a folder on this machine.</summary>
        public const string Local = "local";

        /// <summary>The one remote service this framework can speak to.</summary>
        public const string GitHub = "github";

        // A base address needs neither, and what follows them is another place for a secret.
        private static readonly char[] QueryOrFragment = { '?', '#' };

        /// <summary>
        /// One repository section, <c>coreRepo</c> or <c>templateRepo</c>, and nothing else: what
        /// is wrong elsewhere in the file does not stop an action that reads only this.
        ///
        /// **A missing section is no repository, not a problem.** A section that is there says
        /// where the repository is, and each <c>source</c> requires its own fields; the ones that
        /// belong to another source are left alone, whatever they hold.
        /// </summary>
        /// <param name="path">The section's name in the file, for the issues.</param>
        public static ValidationResult Validate(RepositoryConfig repository, string path)
        {
            Issues issues = new Issues();
            Collect(repository, path, issues);
            return new ValidationResult(issues.All);
        }

        internal static void Collect(RepositoryConfig repository, string path, Issues issues)
        {
            if (repository == null) return;

            // Ordinal and not trimmed, like every closed set here: a half-typed word must not be
            // read as a decision nobody made.
            if (repository.Source == Local)
            {
                // That the path exists is environmental, and checked in the other pass.
                issues.Required(Issues.Field(path, "repositoryPath"), repository.RepositoryPath);
            }
            else if (repository.Source == GitHub)
            {
                string apiUrl = Issues.Field(path, "apiUrl");
                if (issues.Required(apiUrl, repository.ApiUrl))
                {
                    // No message repeats the value, which may carry a password.
                    if (!IsHttpsUrl(repository.ApiUrl))
                        issues.Add(apiUrl, "Must be an absolute https URL, such as https://api.github.com/.");
                    else if (new Uri(repository.ApiUrl).UserInfo.Length > 0)
                        issues.Add(apiUrl, "Must not carry a user or a password. The token has its own field.");
                    else if (repository.ApiUrl.IndexOfAny(QueryOrFragment) >= 0)
                        issues.Add(apiUrl, "Must be the address alone, with nothing after a ? or a #.");
                }

                issues.Required(Issues.Field(path, "owner"), repository.Owner);
                issues.Required(Issues.Field(path, "repository"), repository.Repository);
                issues.Required(Issues.Field(path, "branch"), repository.Branch);

                // The token is optional: none means a public repository.
            }
            else
            {
                issues.Add(Issues.Field(path, "source"), "Must be " + Local + " or " + GitHub + ".");
            }

            issues.Required(Issues.Field(path, "folder"), repository.Folder);
            issues.Required(Issues.Field(path, "dependencyFile"), repository.DependencyFile);
        }

        private static bool IsHttpsUrl(string value)
        {
            Uri parsed;
            return Uri.TryCreate(value, UriKind.Absolute, out parsed) &&
                   parsed.Scheme == Uri.UriSchemeHttps;
        }
    }
}
