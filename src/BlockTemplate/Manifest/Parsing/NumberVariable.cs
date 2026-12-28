using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// An <c>integer</c> or a <c>float</c> variable: a number inside its <c>min</c> and <c>max</c>,
    /// both required, every digit kept as the file writes it. With no default it starts with no
    /// number, not at its <c>min</c>: the operator fills it in.
    /// </summary>
    internal static class NumberVariable
    {
        /// <summary>
        /// A number of the variable's kind, or null with the problem said. An integer is its
        /// digits alone, neither <c>5.0</c> nor <c>1e1</c>; a float may be written without decimals.
        /// </summary>
        public static decimal? Number(JsonProblems problems, JToken token, string at, TemplateVariableType type)
        {
            if (type == TemplateVariableType.Integer && token.Type == JTokenType.Float)
            {
                problems.Add(token, at + " must be a whole number, written with no decimals and no exponent.");
                return null;
            }

            return ExactNumbers.Read(problems, token, at);
        }

        /// <param name="min">Null when it is missing or did not read, said already.</param>
        /// <param name="max">Null when it is missing or did not read, said already.</param>
        /// <param name="ranged">
        /// Whether the bounds make a range. When they do not, that is said already, and the default
        /// is still checked for being a number.
        /// </param>
        /// <returns>The variable, or null with its problem said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id, TemplateVariableType type,
                                            decimal? min, decimal? max, bool ranged)
        {
            JToken token = entry["default"];
            decimal? value = null;

            if (!ManifestJson.Absent(token))
            {
                value = Number(problems, token, at + ".default", type);
                if (value == null) return null;
            }

            if (!ranged) return null;

            if (value.HasValue && RangeText.Outside(value.Value, min, max))
            {
                problems.Add(token, at + ".default is " + RangeText.Show(value.Value) + ", outside its own " + RangeText.Of(min, max) + ".");
                return null;
            }

            return new TemplateVariable(id, type, min, max, value);
        }
    }
}
