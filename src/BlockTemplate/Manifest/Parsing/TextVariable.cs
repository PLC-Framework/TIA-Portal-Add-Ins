using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// A <c>string</c> variable: a text held to a length, its <c>min</c> and <c>max</c> counting
    /// characters, or to a <c>pattern</c> - never both. With no default, or an empty one, it starts
    /// empty whatever those say: the operator fills it in.
    /// </summary>
    internal static class TextVariable
    {
        /// <param name="ranged">
        /// Whether the bounds make a range. When they do not, that is said already, and the default
        /// is still checked for being a string.
        /// </param>
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id, decimal? min, decimal? max, bool ranged)
        {
            string text = Default(problems, entry, at);
            if (text == null || !ranged) return null;

            if (text.Length > 0 && RangeText.Outside(text.Length, min, max))
            {
                problems.Add(entry["default"], at + ".default holds " + text.Length + " characters, outside its own " + RangeText.Of(min, max) + ".");
                return null;
            }

            return new TemplateVariable(id, TemplateVariableType.String, min, max, text);
        }

        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable ReadPatterned(JsonProblems problems, JObject entry, string at, string id)
        {
            string text = Default(problems, entry, at);
            string pattern = Pattern(problems, entry["pattern"], at + ".pattern");
            if (text == null || pattern == null) return null;

            string mismatch = text.Length > 0 ? TextPattern.Mismatch(pattern, text) : null;
            if (mismatch != null)
            {
                problems.Add(entry["default"], at + ".default " + mismatch);
                return null;
            }

            return new TemplateVariable(id, TemplateVariableType.String, null, null, text, pattern);
        }

        /// <summary>The text it starts with, empty when the file gives none - or null, with the problem said.</summary>
        private static string Default(JsonProblems problems, JObject entry, string at)
        {
            JToken token = entry["default"];

            if (ManifestJson.Absent(token)) return string.Empty;
            if (token.Type == JTokenType.String) return (string)token;

            problems.Add(token, at + ".default must be a string in quotes.");
            return null;
        }

        private static string Pattern(JsonProblems problems, JToken token, string at)
        {
            string pattern = token.Type == JTokenType.String ? (string)token : null;
            string problem = pattern == null ? "must be a regular expression in quotes." : TextPattern.Problem(pattern);
            if (problem == null) return pattern;

            problems.Add(token, at + " " + problem);
            return null;
        }
    }
}
