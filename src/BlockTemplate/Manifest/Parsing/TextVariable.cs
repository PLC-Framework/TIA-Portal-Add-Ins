using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>A <c>string</c> variable: a text, empty when the file gives no default.</summary>
    internal static class TextVariable
    {
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id)
        {
            JToken token = entry["default"];

            if (ManifestJson.Absent(token)) return new TemplateVariable(id, TemplateVariableType.String, null, null, string.Empty);
            if (token.Type == JTokenType.String) return new TemplateVariable(id, TemplateVariableType.String, null, null, (string)token);

            problems.Add(token, at + ".default must be a string in quotes.");
            return null;
        }
    }
}
