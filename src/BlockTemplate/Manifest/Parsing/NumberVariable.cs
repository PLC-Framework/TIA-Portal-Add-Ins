using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// A <c>numeric</c> variable: a number inside its <c>min</c> and <c>max</c>, every digit kept as
    /// the file writes it. With no default it starts at its <c>min</c>, or at zero.
    /// </summary>
    internal static class NumberVariable
    {
        /// <param name="ranged">
        /// Whether the bounds make a range. When they do not, that is said already, and the default
        /// is still checked for being a number.
        /// </param>
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id, decimal? min, decimal? max, bool ranged)
        {
            JToken token = entry["default"];
            decimal? value = ManifestJson.Absent(token) ? min ?? 0m : ExactNumbers.Read(problems, token, at + ".default");

            if (value == null || !ranged) return null;

            if (RangeText.Outside(value.Value, min, max))
            {
                problems.Add(ManifestJson.Absent(token) ? entry : token,
                             at + ".default is " + RangeText.Show(value.Value) + ", outside its own " + RangeText.Of(min, max) + ".");
                return null;
            }

            return new TemplateVariable(id, TemplateVariableType.Numeric, min, max, value.Value);
        }
    }
}
