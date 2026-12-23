using System;

namespace GitHubApi
{
    /// <summary>
    /// No token where one is needed, or one GitHub will not accept.
    ///
    /// **A private repository answers 404 to an unauthenticated caller**, deliberately - it
    /// will not confirm that it exists. So a 404 with no token is reported as this rather
    /// than as "no such repository", which would send somebody to check a name that is
    /// perfectly correct.
    /// </summary>
    public sealed class GitHubAuthException : GitHubException
    {
        public GitHubAuthException(string message, int? status = null, Exception inner = null)
            : base(message, status, inner) { }
    }
}
