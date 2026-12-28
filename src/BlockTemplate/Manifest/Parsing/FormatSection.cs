using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// The two keys that say what a manifest is written against, both required: <c>$schema</c>, for
    /// the editor that checks it while it is typed, and <c>version</c>, the format's, as in
    /// <c>config.json</c>. **Not the template's edition**, which is in its file name.
    /// </summary>
    internal static class FormatSection
    {
        public const string SchemaKey = "$schema";
        public const string VersionKey = "version";

        /// <summary>The one format this engine reads, as the file writes it.</summary>
        private const string Format = "1";

        /// <summary>
        /// False only when the manifest names another format, which leaves nothing worth reading: its
        /// keys mean what that format says, and holding them to this one's rules would bury the one
        /// problem there is. A version left out, or written any other way, is said and the rest still read.
        /// </summary>
        public static bool Read(JsonProblems problems, JObject top)
        {
            JToken token = top[VersionKey];

            // Held against the literal and not the value: Json.NET reads 01 as octal, and a number of
            // thirty digits is another format like any other.
            string written = token != null && token.Type == JTokenType.Integer ? problems.Literal(token) : null;

            if (written != null && written != Format && ExactNumbers.IsJsonNumber(written))
            {
                problems.Add(token, VersionKey + " is " + written + ", and the only format read here is " + Format +
                                    ": the rest was not looked at.");
                return false;
            }

            Schema(problems, top);

            if (ManifestJson.Absent(token))
                problems.Add(top, "The manifest has no " + VersionKey + ": the format it follows, " + Format + ".");
            else if (written != Format)
                problems.Add(token, VersionKey + " must be written " + Format + ": no quotes, no decimals, no leading zero.");

            return true;
        }

        /// <summary>Held to saying something and **never opened**: the engine's checks are its own.</summary>
        private static void Schema(JsonProblems problems, JObject top)
        {
            JToken token = top[SchemaKey];

            if (ManifestJson.Absent(token))
                problems.Add(top, "The manifest has no " + SchemaKey + ": where its JSON schema is, in quotes.");
            else if (token.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
                problems.Add(token, SchemaKey + " must say where the JSON schema is, in quotes.");
        }
    }
}
