using System;

namespace GitHubApi
{
    /// <summary>The owner, the repository, the branch or the object is not there.</summary>
    public sealed class GitHubNotFoundException : GitHubException
    {
        public GitHubNotFoundException(string message, Exception inner = null)
            : base(message, 404, inner) { }
    }
}
