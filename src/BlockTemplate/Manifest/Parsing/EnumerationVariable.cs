using System;
using System.Collections.Generic;
using System.Linq;

using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// An <c>enumeration</c> variable: one of its <c>values</c>, at least one and none twice,
    /// starting at the first.
    /// </summary>
    internal static class EnumerationVariable
    {
        /// <returns>The variable, or null with its problems said.</returns>
        public static TemplateVariable Read(JsonProblems problems, JObject entry, string at, string id)
        {
            JToken token = entry[ListVariable.ValuesKey];

            if (ManifestJson.Absent(token))
            {
                problems.Add(entry, at + " has no " + ListVariable.ValuesKey + ": an enumeration needs what to choose from.");
                return null;
            }

            at += "." + ListVariable.ValuesKey;
            IReadOnlyList<string> values = ListVariable.Strings(problems, token, at);
            if (values == null) return null;

            if (values.Count == 0)
            {
                problems.Add(token, at + " is empty: an enumeration needs what to choose from.");
                return null;
            }

            List<string> repeated = values.GroupBy(value => value, StringComparer.Ordinal).Where(same => same.Count() > 1).Select(same => same.Key).ToList();
            foreach (string value in repeated) problems.Add(token, at + " holds '" + value + "' more than once.");

            return repeated.Count > 0 ? null : new TemplateVariable(id, TemplateVariableType.Enumeration, null, null, values[0], choices: values);
        }
    }
}
