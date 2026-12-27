using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;

using Core.Config;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Satellite.ConfigEditor.Document
{
    /// <summary>
    /// Whether every value in a config.json is of the kind Core reads there: a text, a list or
    /// an object.
    ///
    /// **Asked before the form is filled**, because the form takes it for granted: a list where
    /// a text goes ended the editor, and a text where a list goes was replaced by filling the
    /// form, with no edit. Which kind goes where is read off <see cref="Config"/>, so a text, a
    /// list or an object added there is checked here without being named.
    ///
    /// Only the kind. What a value says is the validator's business, a missing or null one
    /// included, and a key Core does not know is left alone.
    /// </summary>
    internal static class DocumentShape
    {
        /// <returns>A sentence naming the first value of the wrong kind, or null.</returns>
        public static string Problem(JObject root) => Problem(root, typeof(Config));

        private static string Problem(JToken token, Type type)
        {
            if (token == null || token.Type == JTokenType.Null) return null;

            // The version, which has its own answer, and any number or flag Core may come to read.
            if (type == typeof(object) || type.IsValueType) return null;

            if (type == typeof(string)) return ReadsAsText(token) ? null : Wrong(token, "a text");

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                Type item = type.GetGenericArguments()[0];

                return token is JArray list
                    ? list.Select(entry => Problem(entry, item)).FirstOrDefault(problem => problem != null)
                    : Wrong(token, "a list");
            }

            return token is JObject section ? InSection(section, type) : Wrong(token, "an object");
        }

        private static string InSection(JObject section, Type type)
        {
            foreach (PropertyInfo property in type.GetProperties())
            {
                DataMemberAttribute member = property.GetCustomAttribute<DataMemberAttribute>();
                if (member == null) continue;

                string problem = Problem(section[member.Name], property.PropertyType);
                if (problem != null) return problem;
            }

            return null;
        }

        /// <summary>
        /// Core reads a number as a text too, and so does the form - up to a <c>long</c>: a longer
        /// one is a <see cref="BigInteger"/>, and asking Newtonsoft for its text throws.
        /// </summary>
        private static bool ReadsAsText(JToken token) => token is JValue && !IsTooLong(token);

        private static bool IsTooLong(JToken token) => (token as JValue)?.Value is BigInteger;

        /// <summary>The value itself is not repeated: it goes to the log, and may be a token.</summary>
        private static string Wrong(JToken token, string expected)
        {
            string found = token is JArray ? "a list"
                         : token is JObject ? "an object"
                         : IsTooLong(token) ? "a number too long to read"
                         : "a single value";
            IJsonLineInfo place = token;

            return token.Path + " must be " + expected + " and is " + found +
                   (place.HasLineInfo() ? ", on line " + place.LineNumber : string.Empty) + ".";
        }
    }
}
