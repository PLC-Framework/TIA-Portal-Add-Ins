using System;

namespace GitHubApi
{
    /// <summary>
    /// A call reached GitHub and GitHub refused it.
    ///
    /// **The five kinds are kept apart because the operator does something different about
    /// each**: a token that is missing or wrong is a `.env` to fix, a repository that moved is
    /// a line of `config.json` to bring up to date, a 404 is a name in it to correct, a rate
    /// limit is a wait, and a connection failure is the network. One exception type carrying
    /// five meanings would leave the window with one sentence for all of them.
    /// </summary>
    public class GitHubException : Exception
    {
        public GitHubException(string message, int? status = null, Exception inner = null)
            : base(message, inner) => Status = status;

        /// <summary>The HTTP status GitHub answered with, when it answered.</summary>
        public int? Status { get; }
    }
}
