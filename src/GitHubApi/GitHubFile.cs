namespace GitHubApi
{
    /// <summary>
    /// One file in a repository tree: where it is, what it is, and how big.
    ///
    /// **The sha is the point of this type.** It is the hash of the *content*, so two runs
    /// that answer the same sha for a path mean the file did not change - which is what lets
    /// a second download fetch nothing at all. It is also what the blob is asked for by.
    /// </summary>
    public sealed class GitHubFile
    {
        public GitHubFile(string path, string sha, long size)
        {
            Path = path;
            Sha = sha;
            Size = size;
        }

        /// <summary>The path from the repository root, with forward slashes, as GitHub gives it.</summary>
        public string Path { get; }

        /// <summary>The blob's sha - the content's hash, not the commit's.</summary>
        public string Sha { get; }

        public long Size { get; }

        public override string ToString() => Path + " (" + Size + " bytes)";
    }
}
