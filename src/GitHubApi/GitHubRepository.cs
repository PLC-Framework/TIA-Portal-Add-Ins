using System;

namespace GitHubApi
{
    /// <summary>
    /// Which repository, on which host, as which caller: the four things a repository section
    /// of `config.json` carries, plus the token that never goes in it.
    ///
    /// **The token is handed in rather than read here.** The section only names it, and
    /// reading a secret is `Core.Secrets`' job - this project knows
    /// nothing about where the framework keeps anything. It is also why this type is the
    /// only place the token appears: one field, passed in once.
    ///
    /// **No token is a legal state**, and it is how a public repository is read. What it is
    /// not is a way to read a private one: GitHub answers 404 rather than 401 to an
    /// unauthenticated caller, which the client turns back into something an operator can act
    /// on.
    ///
    /// **The API URL must be https**, because the token goes in a header on every request: an
    /// http URL would send it in clear text, so it is refused here whoever the caller is.
    /// </summary>
    public sealed class GitHubRepository
    {
        /// <summary>The public API, which is what `config.json` carries unless somebody runs Enterprise.</summary>
        public const string PublicApi = "https://api.github.com/";

        public GitHubRepository(string owner, string repository, string branch, string apiUrl = null, string token = null)
        {
            if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("An owner is required.", nameof(owner));
            if (string.IsNullOrWhiteSpace(repository)) throw new ArgumentException("A repository is required.", nameof(repository));
            if (string.IsNullOrWhiteSpace(branch)) throw new ArgumentException("A branch is required.", nameof(branch));

            Owner = owner.Trim();
            Repository = repository.Trim();
            Branch = branch.Trim();
            Token = string.IsNullOrWhiteSpace(token) ? null : token.Trim();

            string api = string.IsNullOrWhiteSpace(apiUrl) ? PublicApi : apiUrl.Trim();

            // The message never repeats the value: a URL can carry `user:password@`.
            if (!Uri.TryCreate(api, UriKind.Absolute, out Uri parsed) || parsed.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("The API URL must be an absolute https URL, such as " + PublicApi + ".", nameof(apiUrl));

            // Everything after this names the URL in its messages, and they reach the log.
            if (parsed.UserInfo.Length > 0)
                throw new ArgumentException("The API URL must not carry a user or a password.", nameof(apiUrl));

            // A secret can be there too, and a path joined after either would never be asked for.
            if (api.IndexOfAny(new[] { '?', '#' }) >= 0)
                throw new ArgumentException("The API URL must be the address alone, with nothing after a ? or a #.", nameof(apiUrl));

            // HttpClient's BaseAddress drops everything after the last slash when a relative
            // address is combined with it, so an api URL without one loses its last segment -
            // which on Enterprise is a path that matters.
            ApiUrl = api.EndsWith("/", StringComparison.Ordinal) ? api : api + "/";
        }

        public string Owner { get; }

        public string Repository { get; }

        public string Branch { get; }

        public string ApiUrl { get; }

        /// <summary>A personal access token, or null to read as nobody.</summary>
        public string Token { get; }

        public bool HasToken => Token != null;

        /// <summary>What a message calls this repository: <c>owner/repo@branch</c>.</summary>
        public override string ToString() => Owner + "/" + Repository + "@" + Branch;
    }
}
