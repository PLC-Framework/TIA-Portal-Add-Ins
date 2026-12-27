using System;
using System.Text.RegularExpressions;

namespace Core.Secrets
{
    /// <summary>
    /// Keeps the value of a <c>${VARIABLE}</c> from a server that the file it is written in
    /// chose. Looking for a folder on <c>\\server\share\${NAME}</c> tells that server the value,
    /// and a project's <c>config.json</c> may have come from anybody.
    ///
    /// Pure, as <see cref="Variables"/> is: it is handed a lookup and opens nothing.
    /// </summary>
    public static class NetworkPath
    {
        private static readonly Regex TwoSeparators = new Regex(@"^[\\/]{2}", RegexOptions.CultureInvariant);

        /// <summary>
        /// A server's name after them, whole: a separator closes it, in the value or right after
        /// it. Not a dot first, which is a device: <c>\\.\UNC\</c> leaves the server to come.
        /// </summary>
        private static readonly Regex WithServer = new Regex(@"^[\\/]{2}[^\\/.][^\\/]*([\\/]|$)", RegexOptions.CultureInvariant);

        private static readonly Regex Leading = new Regex(@"^\$\{[^}]*\}", RegexOptions.CultureInvariant);

        /// <summary>
        /// Why one part of a path cannot be used, or null.
        ///
        /// **A variable that holds the whole server is trusted**, whatever follows: the user set
        /// it, so <c>${CORE_DIR}</c> may well be a network folder. One that only completes the
        /// name is not: <c>${LOGONSERVER}.example.com</c> is a server of whoever wrote the rest.
        ///
        /// **Nor is anything with a question mark**, wherever it is: <c>\??\UNC\server\</c> and
        /// <c>\\?\UNC\server\</c> are a network server too, the first can be written across two
        /// parts, and no folder has one in its name.
        /// </summary>
        /// <param name="written">The part, as the file has it.</param>
        /// <param name="whole">Every part of the path together: a variable in another ends up on the same server.</param>
        public static string Refusal(string written, string whole, Func<string, string> lookup)
        {
            if (string.IsNullOrWhiteSpace(written) || Variables.References(whole).Count == 0) return null;

            string part = written.Trim();

            string expanded = Variables.Expand(part, lookup).Trim();

            if (expanded.IndexOf('?') >= 0)
                return "A ${VARIABLE} cannot be used when the path, or its own value, has a ?: such a path can name a " +
                       "network server. Write it without the ?, or without variables.";

            if (!TwoSeparators.IsMatch(expanded) || StartsWithOwnServer(part, lookup)) return null;

            return "A ${VARIABLE} cannot be used with a network server written in the file, because its value could be " +
                   "sent to that server. Write the path without variables, or put the server in the variable too.";
        }

        private static bool StartsWithOwnServer(string part, Func<string, string> lookup)
        {
            Match leading = Leading.Match(part);
            if (!leading.Success) return false;

            Match server = WithServer.Match(Variables.Expand(leading.Value, lookup).TrimStart());
            if (!server.Success) return false;

            if (server.Groups[1].Length > 0) return true;

            // The value ends with the name, so what comes next must not add to it.
            string rest = Variables.Expand(part.Substring(leading.Length), lookup);

            return rest.Length == 0 || rest[0] == '\\' || rest[0] == '/';
        }
    }
}
