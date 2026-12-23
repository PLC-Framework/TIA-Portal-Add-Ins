using System;

namespace GitHubApi
{
    /// <summary>GitHub was not reached at all: no network, no DNS, a proxy, a closed port.</summary>
    public sealed class GitHubConnectionException : GitHubException
    {
        public GitHubConnectionException(string message, Exception inner = null)
            : base(message, null, inner) { }
    }
}
