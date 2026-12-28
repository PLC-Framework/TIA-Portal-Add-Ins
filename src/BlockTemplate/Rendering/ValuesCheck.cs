using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using BlockTemplate.Manifest;
using BlockTemplate.Reading;

namespace BlockTemplate.Rendering
{
    /// <summary>
    /// The values a form filled in, held against the manifest before anything is rendered: every
    /// one there, of its type and inside its range, or a problem naming it - all of them, not the
    /// first. What passes becomes the <see cref="RenderModel"/>.
    /// </summary>
    internal static class ValuesCheck
    {
        public static RenderModel Resolve(Template template, TemplateValues values, List<TemplateProblem> problems)
        {
            TemplateManifest manifest = template.Manifest;
            string file = Path.GetFileName(template.ManifestPath);
            RenderModel model = new RenderModel();

            foreach (string key in values.Variables.Keys.Where(k => !manifest.Variables.Any(v => string.Equals(v.Id, k, StringComparison.OrdinalIgnoreCase))))
                problems.Add(new TemplateProblem(file, null, "The values name a variable '" + key + "' it does not have."));

            foreach (TemplateVariable variable in manifest.Variables)
            {
                object value = values.Variables.TryGetValue(variable.Id, out object given) ? given : variable.Default;
                object resolved = Variable(variable, value, file, problems);
                if (resolved != null) model.Values[variable.Id] = resolved;
            }

            // Before the TIA version's values join them: one called name is not the object's name.
            model.Name = model.Values.TryGetValue(TemplateNames.NameVariable, out object name) ? name as string : null;

            // Null with types to name is a name that did not pass, said above.
            if (manifest.GeneratedTypes.Count > 0 && model.Name != null && string.IsNullOrWhiteSpace(model.Name))
                problems.Add(new TemplateProblem(file, null, "Variable '" + TemplateNames.NameVariable +
                                                             "' is empty, and the generated types are named after it."));

            foreach (GeneratedType type in manifest.GeneratedTypes)
                model.Types[type.Id] = type.NameFor(model.Name ?? string.Empty);

            if (manifest.TiaVersions.Count > 0)
            {
                TiaVersion version = manifest.TiaVersions.FirstOrDefault(v => v.Version == values.TiaVersion);

                if (version == null)
                    problems.Add(new TemplateProblem(file, null, (string.IsNullOrEmpty(values.TiaVersion)
                                                                     ? "Say which TIA Portal version to render for"
                                                                     : "It has nothing for TIA Portal V" + values.TiaVersion) +
                                                                 ": it lists " + Listed(manifest.TiaVersions.Select(v => v.Version)) + "."));
                else
                    foreach (TiaVersionVariable value in version.Variables)
                        model.Values[value.Id] = value.Value;
            }

            return model;
        }

        /// <summary>A variable's value as its type says, or null with the problem said.</summary>
        private static object Variable(TemplateVariable variable, object value, string file, List<TemplateProblem> problems)
        {
            string at = "Variable '" + variable.Id + "'";

            if (value == null)
            {
                problems.Add(new TemplateProblem(file, null, at + " has no value."));
                return null;
            }

            switch (variable.Type)
            {
                case TemplateVariableType.List:
                    List<string> entries = value is string || !(value is IEnumerable enumerable)
                        ? null
                        : enumerable.Cast<object>().Select(e => e as string).ToList();

                    if (entries == null || entries.Any(e => e == null))
                    {
                        problems.Add(new TemplateProblem(file, null, at + " must be a list of texts."));
                        return null;
                    }

                    if (RangeText.Outside(entries.Count, variable.Min, variable.Max))
                    {
                        problems.Add(new TemplateProblem(file, null, at + " holds " + entries.Count + " entries, outside its own " +
                                                                     RangeText.Of(variable.Min, variable.Max) + "."));
                        return null;
                    }

                    return entries;

                case TemplateVariableType.Boolean:
                    if (value is bool) return value;
                    problems.Add(new TemplateProblem(file, null, at + " must be true or false."));
                    return null;

                case TemplateVariableType.Integer:
                case TemplateVariableType.Float:
                    decimal? number = Number(value);
                    if (number == null)
                    {
                        problems.Add(new TemplateProblem(file, null, at + " must be a number."));
                        return null;
                    }

                    if (variable.Type == TemplateVariableType.Integer && number.Value != decimal.Truncate(number.Value))
                    {
                        problems.Add(new TemplateProblem(file, null, at + " is " + RangeText.Show(number.Value) + ", and must be a whole number."));
                        return null;
                    }

                    if (RangeText.Outside(number.Value, variable.Min, variable.Max))
                    {
                        problems.Add(new TemplateProblem(file, null, at + " is " + RangeText.Show(number.Value) + ", outside its own " +
                                                                     RangeText.Of(variable.Min, variable.Max) + "."));
                        return null;
                    }

                    return variable.Type == TemplateVariableType.Integer ? Whole(number.Value) : WithDecimals(number.Value);

                case TemplateVariableType.Enumeration:
                    if (variable.Choices.Contains(value as string, StringComparer.Ordinal)) return value;
                    problems.Add(new TemplateProblem(file, null, at + " must be one of its values: " + Listed(variable.Choices.Select(c => "'" + c + "'")) + "."));
                    return null;

                default:
                    if (!(value is string text))
                    {
                        problems.Add(new TemplateProblem(file, null, at + " must be a text."));
                        return null;
                    }

                    string wrong = variable.Pattern != null ? TextPattern.Mismatch(variable.Pattern, text)
                        : RangeText.Outside(text.Length, variable.Min, variable.Max)
                            ? "holds " + text.Length + " characters, outside its own " + RangeText.Of(variable.Min, variable.Max) + "."
                            : null;

                    if (wrong == null) return text;
                    problems.Add(new TemplateProblem(file, null, at + " " + wrong));
                    return null;
            }
        }

        /// <summary>
        /// An integer as Scriban counts with one: over a decimal, <c>{{ for i in 1..count }}</c> is an
        /// error. One past <see cref="long"/> stays a decimal with no decimals. Measured on 7.5.0.
        /// </summary>
        private static object Whole(decimal value) =>
            value >= long.MinValue && value <= long.MaxValue ? (object)(long)value : decimal.Truncate(value);

        /// <summary>
        /// A float with at least one decimal, so that 5 is written <c>5.0</c>; one that has them keeps
        /// them as they are. Only a number of 28 digits or more has no room left for one.
        /// </summary>
        private static decimal WithDecimals(decimal value) => value + 0.0m;

        /// <summary>
        /// A decimal, or a whole number made one. Never a <see cref="double"/>: the manifest keeps
        /// every digit a number is written with, and a double would not.
        /// </summary>
        private static decimal? Number(object value)
        {
            switch (value)
            {
                case decimal exact: return exact;
                case int whole: return whole;
                case long whole: return whole;
                case short whole: return whole;
                case byte whole: return whole;
                case uint whole: return whole;
                case ulong whole: return whole;
                case ushort whole: return whole;
                case sbyte whole: return whole;
                default: return null;
            }
        }

        private static string Listed(IEnumerable<string> names) => string.Join(", ", names);
    }
}
