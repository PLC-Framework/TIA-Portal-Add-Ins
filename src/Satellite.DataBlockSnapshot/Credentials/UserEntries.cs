using System;
using System.IO;
using System.Text;

using Core;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Satellite.DataBlockSnapshot.Credentials
{
    /// <summary>
    /// A per-user JSON file, <c>{ "entries": [ { "project": ..., "key": ..., ... } ] }</c>, whose
    /// entries are keyed by project directory plus PLC. What each entry holds is up to the store
    /// that owns the file; the way they are found, replaced and written is the same for all.
    /// </summary>
    internal static class UserEntries
    {
        /// <summary>
        /// The device name from the project, which is stable when an address is not: a CPU
        /// can be readdressed, and it has several addresses anyway. The address is the
        /// fallback for a window started by hand, where no project handed a name over.
        /// </summary>
        internal static string Key(string plc, string address) =>
            string.IsNullOrWhiteSpace(plc) ? (address ?? string.Empty).Trim() : plc.Trim();

        internal static JArray Load(string path)
        {
            if (!File.Exists(path)) return new JArray();

            JObject document = JObject.Parse(File.ReadAllText(path));
            return document["entries"] as JArray ?? new JArray();
        }

        internal static void Store(string path, JArray entries)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            string text = new JObject { ["entries"] = entries }.ToString(Formatting.Indented);

            SafeFile.Write(path, temporary => File.WriteAllText(temporary, text, new UTF8Encoding(false)), refuseReadOnly: true);
        }

        internal static JObject Match(JArray entries, string projectDirectory, string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;

            foreach (JToken token in entries)
            {
                JObject entry = token as JObject;
                if (entry == null) continue;

                if (Same(entry["project"]?.Value<string>(), projectDirectory) &&
                    Same(entry["key"]?.Value<string>(), key))
                    return entry;
            }

            return null;
        }

        internal static bool Remove(JArray entries, string projectDirectory, string key)
        {
            JObject found = Match(entries, projectDirectory, key);
            if (found == null) return false;

            found.Remove();
            return true;
        }

        private static bool Same(string left, string right) =>
            string.Equals((left ?? string.Empty).Trim(), (right ?? string.Empty).Trim(),
                          StringComparison.OrdinalIgnoreCase);
    }
}
