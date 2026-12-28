using System.Collections.Generic;

namespace BlockTemplate.Manifest
{
    /// <summary>
    /// One entry of the manifest's <c>variables</c>: a value the operator fills in on the form,
    /// with a type that decides the field and a default it starts from - or none, and then what
    /// its rules ask for has to be filled in before anything is rendered.
    /// </summary>
    public sealed class TemplateVariable
    {
        internal TemplateVariable(string id, TemplateVariableType type, decimal? min, decimal? max, object @default,
                                  string pattern = null, IReadOnlyList<string> choices = null)
        {
            Id = id;
            Type = type;
            Min = min;
            Max = max;
            Default = @default;
            Pattern = pattern;
            Choices = choices;
        }

        /// <summary>The name the template uses for it: <c>{{ sensors }}</c>.</summary>
        public string Id { get; }

        public TemplateVariableType Type { get; }

        /// <summary>
        /// The fewest entries of a list, the fewest characters of a string, or the smallest number.
        /// Null for a boolean, an enumeration, and a string that has a <see cref="Pattern"/>.
        /// </summary>
        public decimal? Min { get; }

        /// <summary>The most entries, the most characters, or the largest number. Null as <see cref="Min"/> is.</summary>
        public decimal? Max { get; }

        /// <summary>
        /// The regular expression a whole string has to match, instead of a <see cref="Min"/> and a
        /// <see cref="Max"/>. Null for a string that has those, and for every other type.
        /// </summary>
        public string Pattern { get; }

        /// <summary>What an enumeration offers, in the file's order. Null for every other type.</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>
        /// What the field starts with: an <c>IReadOnlyList&lt;string&gt;</c> for a list, a
        /// <see cref="bool"/>, a <see cref="decimal"/> or a <see cref="string"/>. A file that sets
        /// none gets an empty list, <c>false</c>, **null for a number**, or an empty string; an
        /// enumeration always starts at the first of its <see cref="Choices"/>. An empty
        /// one may be outside its own range: it says nothing yet, and is held to it when rendering.
        /// </summary>
        public object Default { get; }
    }
}
