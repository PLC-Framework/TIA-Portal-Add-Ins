using System;
using System.Collections.Generic;

using BlockTemplate.Manifest.Json;

using Newtonsoft.Json.Linq;

namespace BlockTemplate.Manifest.Parsing
{
    /// <summary>
    /// The manifest's <c>variables</c>: typed - a list of strings, a boolean, an integer, a float,
    /// a string or an enumeration - each with the keys of its type and no other.
    /// What it starts with must meet its own rules, unless it is empty: that one is held to them when
    /// rendering. A list's bounds count entries, a string's characters, and a number's are values.
    ///
    /// **What every kind shares is read here** - the name, the type and the bounds - and the rest by
    /// a type of its own: <see cref="ListVariable"/>, <see cref="NumberVariable"/>,
    /// <see cref="TextVariable"/> and <see cref="EnumerationVariable"/>. A boolean is short enough to
    /// stay.
    /// </summary>
    internal static class VariablesSection
    {
        public const string Key = "variables";

        /// <param name="names">
        /// Every id a variable took, whatever else was wrong with it - so a TIA value named alike is
        /// said on the same read rather than once the variable's default is fixed. Codex's third
        /// review of stage 1.1 found the collision waiting for that.
        /// </param>
        public static List<TemplateVariable> Read(JsonProblems problems, JToken token, out HashSet<string> names)
        {
            List<TemplateVariable> variables = new List<TemplateVariable>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            names = seen;

            JArray array = problems.List(token, Key, "a list of { \"name\": ..., \"type\": ... }");
            if (array == null) return variables;

            for (int i = 0; i < array.Count; i++)
            {
                string at = Key + "[" + i + "]";
                JObject entry = problems.Entry(array[i], at);
                if (entry == null) continue;

                problems.Keys(entry, KeysOf(Spelled(entry["type"])), at);

                string id = NameRules.Word(problems, entry, "name", at);
                bool unique = id != null && seen.Add(id);
                if (id != null && !unique)
                    problems.Add(entry["name"], at + ".name '" + id + "' is another variable's already.");

                TemplateVariableType? type = Type(problems, entry, at);
                if (type == null) continue;

                // The rest is checked whatever became of the id: a duplicate with a bad default is two
                // problems, and saying one per read is what this reader exists not to do.
                TemplateVariable variable = Variable(problems, entry, at, id ?? string.Empty, type.Value);
                if (variable != null && unique) variables.Add(variable);
            }

            return variables;
        }

        private static TemplateVariableType? Type(JsonProblems problems, JObject entry, string at)
        {
            JToken token = entry["type"];

            if (ManifestJson.Absent(token))
            {
                problems.Add(entry, at + " has no type: list, boolean, integer, float, string or enumeration.");
                return null;
            }

            TemplateVariableType? type = Spelled(token);
            if (type == null) problems.Add(token, at + ".type must be list, boolean, integer, float, string or enumeration, spelled so.");
            return type;
        }

        /// <summary>The type a <c>type</c> key spells, or null when it spells none.</summary>
        public static TemplateVariableType? Spelled(JToken token)
        {
            switch (token?.Type == JTokenType.String ? (string)token : null)
            {
                case "list": return TemplateVariableType.List;
                case "boolean": return TemplateVariableType.Boolean;
                case "integer": return TemplateVariableType.Integer;
                case "float": return TemplateVariableType.Float;
                case "string": return TemplateVariableType.String;
                case "enumeration": return TemplateVariableType.Enumeration;
                default: return null;
            }
        }

        private static TemplateVariable Variable(JsonProblems problems, JObject entry, string at, string id, TemplateVariableType type)
        {
            if (type == TemplateVariableType.Boolean) return Boolean(problems, entry, at, id);
            if (type == TemplateVariableType.Enumeration) return EnumerationVariable.Read(problems, entry, at, id);

            if (type == TemplateVariableType.String && !ManifestJson.Absent(entry["pattern"]))
            {
                foreach (string bound in new[] { "min", "max" })
                    if (!ManifestJson.Absent(entry[bound]))
                        problems.Add(entry[bound], at + "." + bound + " means nothing for a string with a pattern: it has one or the other.");

                return TextVariable.ReadPatterned(problems, entry, at, id);
            }

            decimal? min = Bound(problems, entry, "min", at, type);
            decimal? max = Bound(problems, entry, "max", at, type);

            // Said, and the default still checked for being the right kind of value - only not against
            // a range that does not exist. Codex's second review of stage 1.1 found it stopping here.
            bool ranged = !(min > max);
            if (!ranged)
                problems.Add(entry["max"], at + ".max is " + RangeText.Show(max.Value) + ", below its min of " + RangeText.Show(min.Value) + ".");

            switch (type)
            {
                case TemplateVariableType.List: return ListVariable.Read(problems, entry, at, id, min, max, ranged);
                case TemplateVariableType.String: return TextVariable.Read(problems, entry, at, id, min, max, ranged);
                default: return NumberVariable.Read(problems, entry, at, id, type, min, max, ranged);
            }
        }

        private static TemplateVariable Boolean(JsonProblems problems, JObject entry, string at, string id)
        {
            JToken token = entry["default"];

            if (ManifestJson.Absent(token)) return new TemplateVariable(id, TemplateVariableType.Boolean, null, null, false);
            if (token.Type == JTokenType.Boolean) return new TemplateVariable(id, TemplateVariableType.Boolean, null, null, (bool)token);

            problems.Add(token, at + ".default must be true or false.");
            return null;
        }

        /// <summary>The keys a variable of this type has - or of any, when its type spells none.</summary>
        private static string[] KeysOf(TemplateVariableType? type)
        {
            switch (type)
            {
                case TemplateVariableType.List: return new[] { "name", "type", "min", "max", ListVariable.ValuesKey };
                case TemplateVariableType.Boolean: return new[] { "name", "type", "default" };
                case TemplateVariableType.Integer:
                case TemplateVariableType.Float: return new[] { "name", "type", "min", "max", "default" };
                case TemplateVariableType.String: return new[] { "name", "type", "min", "max", "pattern", "default" };
                case TemplateVariableType.Enumeration: return new[] { "name", "type", ListVariable.ValuesKey };
                default: return new[] { "name", "type", "min", "max", "pattern", "default", ListVariable.ValuesKey };
            }
        }

        /// <summary>
        /// A number's bound is a number of its own kind; a list's and a string's are a whole count,
        /// never negative. Null, with the problem said, when it is missing or is not one.
        /// </summary>
        private static decimal? Bound(JsonProblems problems, JObject entry, string key, string at, TemplateVariableType type)
        {
            JToken token = entry[key];
            bool text = type == TemplateVariableType.String;

            if (ManifestJson.Absent(token))
            {
                problems.Add(entry, at + " has no " + key + ": type " + Spelling(type) + " needs a min and a max" + (text ? ", or a pattern." : "."));
                return null;
            }

            if (!text && type != TemplateVariableType.List) return NumberVariable.Number(problems, token, at + "." + key, type);

            if (token.Type == JTokenType.Integer)
            {
                decimal? count = ExactNumbers.Read(problems, token, at + "." + key);
                if (count == null) return null;
                if (count.Value >= 0) return count;
            }

            problems.Add(token, at + "." + key + " must be a whole number of " + (text ? "characters" : "entries") + ", 0 or more.");
            return null;
        }

        private static string Spelling(TemplateVariableType type) => type.ToString().ToLowerInvariant();
    }
}
