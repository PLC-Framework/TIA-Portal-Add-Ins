using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;

using BlockTemplate.Manifest;

using Scriban.Runtime;

namespace BlockTemplate.Rendering
{
    /// <summary>
    /// The values a template is rendered with, once <see cref="ValuesCheck"/> has held them against
    /// its manifest - and what one file sees of them:
    ///
    /// - **An empty value is null.** Scriban holds an empty string true, so <c>{{ if namespace }}</c>
    ///   took the first branch with the field left empty - the opposite of what the maintainer's own
    ///   template means. Null is false, and renders as nothing. Measured on Scriban 7.5.0.
    /// - **In SimaticML, every value is escaped for XML** - a description holding <c>&lt;</c> or
    ///   <c>&amp;</c> must not break the document. The values are escaped, not the output, so the
    ///   template's own markup is untouched and a value joined to another is escaped once. Other
    ///   formats take values as they are.
    /// - **Read-only name by name**, a list's entries included - see <see cref="ReadOnlyList"/>. The
    ///   object itself still takes what the template makes for itself, <c>{{ x = 5 }}</c>. Until
    ///   2026-12-28 those went to a scope of their own on top, where <c>{{ name = "other" }}</c>
    ///   hid the form's value without a word. Measured on Scriban 7.5.0.
    /// </summary>
    internal sealed class RenderModel
    {
        /// <summary>The variables' and the chosen TIA version's values, by name.</summary>
        public Dictionary<string, object> Values { get; } = new Dictionary<string, object>(StringComparer.Ordinal);

        /// <summary>Each generated type's full name, by id.</summary>
        public Dictionary<string, string> Types { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The variable <c>name</c>, or null when the template has none that is a text.</summary>
        public string Name { get; set; }

        /// <summary>What one file sees, its values escaped for XML when it is SimaticML.</summary>
        public ScriptObject Script(bool xml, UidCounter uids)
        {
            ScriptObject types = new ScriptObject();
            foreach (KeyValuePair<string, string> type in Types) types.Add(type.Key, Text(type.Value, xml));
            types.IsReadOnly = true;

            ScriptObject global = new ScriptObject { { TemplateNames.Types, types } };

            foreach (KeyValuePair<string, object> value in Values) global.Add(value.Key, Value(value.Value, xml));

            global.Import(TemplateNames.Uid, new Func<string, int>(uids.Next));
            foreach (string name in global.Keys.ToList()) global.SetReadOnly(name, true);
            return global;
        }

        private static object Value(object value, bool xml)
        {
            switch (value)
            {
                case string text: return Text(text, xml);
                case List<string> list: return new ReadOnlyList(list.Select(entry => xml ? SecurityElement.Escape(entry) : entry));
                default: return value;
            }
        }

        /// <summary>Empty is null, so a template's <c>if</c> reads it as false.</summary>
        private static string Text(string value, bool xml) =>
            string.IsNullOrEmpty(value) ? null : xml ? SecurityElement.Escape(value) : value;
    }
}
