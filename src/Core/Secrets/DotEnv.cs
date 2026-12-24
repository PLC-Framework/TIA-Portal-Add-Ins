using System;
using System.Collections.Generic;
using System.IO;

namespace Core.Secrets
{
    /// <summary>
    /// The <c>.env</c> at <see cref="InstallPaths.EnvFile"/>: the variables a path in
    /// <c>config.json</c> may name. Only read, because somebody keeps it by hand. **Never a
    /// token**, which would be in plain text here: those are in <see cref="SecretStore"/>.
    ///
    /// **Nothing here throws.** A missing file, an unreadable one, a line that makes no
    /// sense: all of them mean "that variable is not available", which callers already have
    /// to handle. Taking TIA Portal down over a malformed text file would not.
    ///
    /// The format is the usual one, and the parser is deliberately forgiving because this
    /// file is edited by hand:
    ///
    ///     # a comment
    ///     CORE_DIR=D:\repos\code
    ///     export CORE_DIR=D:\repos\code   the export prefix is tolerated
    ///     QUOTED="value with spaces"      matching quotes are stripped
    /// </summary>
    public static class DotEnv
    {
        /// <summary>Everything in the user's .env, or an empty map if there is none.</summary>
        public static IReadOnlyDictionary<string, string> Read() => ReadFrom(InstallPaths.EnvFile);

        public static IReadOnlyDictionary<string, string> ReadFrom(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return Empty();

                return Parse(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return Empty();
            }
        }

        /// <summary>
        /// One variable by name, or null. Falls back to the process environment, which is
        /// what lets a build server or a test run override the file without editing it.
        /// </summary>
        public static string Get(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;

            string value;
            if (Read().TryGetValue(name, out value) && !string.IsNullOrEmpty(value)) return value;

            // Denied outright under partial trust, so it must not escape.
            try { return NullIfEmpty(Environment.GetEnvironmentVariable(name)); }
            catch (Exception) { return null; }
        }

        /// <summary>A lookup for <see cref="Variables.Expand"/>.</summary>
        public static Func<string, string> Lookup => Get;

        /// <summary>Parses the text of a .env. Public so it can be exercised without a file.</summary>
        public static IReadOnlyDictionary<string, string> Parse(string text)
        {
            // Ordinal, not ignore-case: environment variable names are case sensitive
            // everywhere except the Windows shell, and treating CORE_DIR and
            // core_dir as one would be a surprise the day this reads a file written
            // on another system.
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return values;

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();

                if (line.Length == 0 || line[0] == '#') continue;

                int equals = line.IndexOf('=');
                if (equals <= 0) continue;

                string name = line.Substring(0, equals).Trim();
                if (name.StartsWith("export ", StringComparison.Ordinal))
                    name = name.Substring("export ".Length).Trim();

                if (name.Length == 0) continue;

                // Last one wins, which is what a reader of the file would assume.
                values[name] = Unquote(line.Substring(equals + 1).Trim());
            }

            return values;
        }

        private static string Unquote(string value)
        {
            if (value.Length < 2) return value;

            char first = value[0];
            if ((first == '"' || first == '\'') && value[value.Length - 1] == first)
                return value.Substring(1, value.Length - 2);

            return value;
        }

        private static string NullIfEmpty(string value) =>
            string.IsNullOrEmpty(value) ? null : value;

        private static IReadOnlyDictionary<string, string> Empty() =>
            new Dictionary<string, string>(StringComparer.Ordinal);
    }
}
