using System;
using System.IO;

namespace Core
{
    /// <summary>
    /// Decides whether a node's <c>file</c>, a path relative to the repository, can be trusted
    /// to stay inside it. It is the one place the rule lives: <c>PlcCoreCatalog</c> asks it
    /// before resolving a node, and <c>LocalCopy</c> asks it again before joining a path to
    /// the repository root (for the remote source too, which names its files the same way), so
    /// neither can drift from the other. It sits here, beside <see cref="SafeFile"/>, because
    /// both of those namespaces use it and <c>Core.Repo.PlcCore</c> already uses
    /// <c>Core.Repo.Local</c>: in either of them it would close a cycle.
    ///
    /// **Strings only, on purpose.** This runs inside TIA's partial-trust sandbox, where
    /// <c>Path.GetFullPath</c> throws, and a check that has to touch the file system would also
    /// make the validator depend on the machine it runs on. The path is judged by what it says,
    /// not by where it would land.
    ///
    /// **A name made only of dots and spaces is refused**, not just <c>..</c>: Windows drops
    /// trailing dots and spaces from a name, so <c>.. </c> and <c>...</c> are read as <c>..</c>
    /// by the time they reach the file system.
    /// </summary>
    internal static class NodePath
    {
        /// <summary>
        /// Null when the repository-relative <paramref name="path"/> is safe, otherwise a short
        /// reason it is not.
        /// </summary>
        internal static string Problem(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "it is empty";

            string normal = path.Replace('\\', '/');

            if (normal.StartsWith("/", StringComparison.Ordinal)) return "it starts at a root";

            if (normal.IndexOf(':') >= 0) return "it names a drive or a stream";

            if (normal.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return "it holds a character a path cannot hold";

            foreach (string segment in normal.Split('/'))
                if (segment.Length > 0 && segment.Trim(' ', '.').Length == 0)
                    return "it has a '.' or '..' segment";

            return null;
        }
    }
}
