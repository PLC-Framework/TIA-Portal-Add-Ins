using System;

namespace GitHubApi
{
    /// <summary>
    /// The rate limit, with the moment it lifts - **which is the only thing worth saying
    /// about it**: sixty calls an hour unauthenticated, five thousand with a token, and a
    /// core of two hundred and fifty files is well inside the second and well outside the
    /// first.
    /// </summary>
    public sealed class GitHubLimitException : GitHubException
    {
        public GitHubLimitException(string message, DateTime? until, int? status = null)
            : base(message, status) => Until = until;

        /// <summary>When the limit resets, in UTC, when GitHub said.</summary>
        public DateTime? Until { get; }
    }
}
