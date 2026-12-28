using System.Collections.Generic;
using System.Linq;

using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// A <c>list</c> variable: strings, as many as its <c>min</c> and <c>max</c> say, starting with
    /// its <c>values</c>. With none it starts empty whatever its <c>min</c>: the operator fills it in.
    /// </summary>
    internal static class ListVariable
    {
        public const string ValuesKey = "values";

        /// <param name="ranged">
        /// Whether the bounds make a range. When they do not, that is said already, and the values
        /// are still checked for being strings.
        /// </param>
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id, decimal? min, decimal? max, bool ranged)
        {
            JToken token = entry[ValuesKey];
            IReadOnlyList<string> values = ManifestJson.Absent(token) ? new string[0] : Strings(problems, token, at + "." + ValuesKey);
            if (values == null || !ranged) return null;

            if (values.Count > 0 && RangeText.Outside(values.Count, min, max))
            {
                problems.Add(token, at + "." + ValuesKey + " holds " + values.Count + " entries, outside its own " + RangeText.Of(min, max) + ".");
                return null;
            }

            return new TemplateVariable(id, TemplateVariableType.List, min, max, values);
        }

        /// <summary>A list of strings, or null with the problem said.</summary>
        public static IReadOnlyList<string> Strings(JsonProblems problems, JToken token, string at)
        {
            JArray array = token as JArray;
            if (array != null && array.All(item => item.Type == JTokenType.String))
                return array.Select(item => (string)item).ToList().AsReadOnly();

            problems.Add(token, at + " must be a list of strings: [\"first\", \"second\"].");
            return null;
        }
    }
}
