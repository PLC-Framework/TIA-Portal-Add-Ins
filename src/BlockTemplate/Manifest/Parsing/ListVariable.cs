using System.Collections.Generic;
using System.Linq;

using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// A <c>list</c> variable: strings, as many as its <c>min</c> and <c>max</c> say. With no
    /// default it starts empty, which its own <c>min</c> may refuse.
    /// </summary>
    internal static class ListVariable
    {
        /// <param name="ranged">
        /// Whether the bounds make a range. When they do not, that is said already, and the default
        /// is still checked for being a list of strings.
        /// </param>
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id, decimal? min, decimal? max, bool ranged)
        {
            JToken token = entry["default"];
            List<string> entries = new List<string>();

            if (!ManifestJson.Absent(token))
            {
                JArray array = token as JArray;
                if (array == null || array.Any(item => item.Type != JTokenType.String))
                {
                    problems.Add(token, at + ".default must be a list of strings: [\"first\", \"second\"].");
                    return null;
                }

                entries.AddRange(array.Select(item => (string)item));
            }

            if (!ranged) return null;

            if (RangeText.Outside(entries.Count, min, max))
            {
                problems.Add(ManifestJson.Absent(token) ? entry : token,
                             at + ".default holds " + entries.Count + " entries, outside its own " + RangeText.Of(min, max) + ".");
                return null;
            }

            return new TemplateVariable(id, TemplateVariableType.List, min, max, entries.AsReadOnly());
        }
    }
}
