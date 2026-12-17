using System;
using System.IO;

using Core;

using Newtonsoft.Json.Linq;

using S7PlcWebserverApi;

namespace Satellite.DataBlockSnapshot.Credentials
{
    /// <summary>
    /// Remembers the SHA-256 fingerprint of each CPU's web server certificate, so a capture
    /// connects only to the CPU the operator trusted the first time.
    ///
    /// <b>Not protected, and not in credentials.json.</b> A fingerprint is not a secret - it is
    /// what the CPU shows to anyone who connects - so DPAPI would add nothing. It has a file of
    /// its own because it must outlive the password: <see cref="CredentialStore.Forget"/> removes
    /// the whole entry when Remember is unticked, and the certificate decision is not the
    /// password's to take with it.
    ///
    /// <b>Unlike the credential store, a file that cannot be read is not "nothing here".</b> Read
    /// that way, every CPU would be a first use again and the question would become a habit that
    /// is answered without looking - which is the attack this exists to stop. So the reason is
    /// handed back and the capture is refused: it fails closed.
    ///
    /// Nothing here throws. A write says when it failed, as the credential store's does.
    /// </summary>
    public static class CertificateStore
    {
        // The folder is Core's to decide, the file name stays here, as with the credentials.
        private static string FilePath => InstallPaths.UserFile("known-certificates.json");

        /// <inheritdoc cref="FindIn"/>
        public static string Find(string projectDirectory, string plc, string address, out string problem) =>
            FindIn(FilePath, projectDirectory, plc, address, out problem);

        /// <param name="path">The file to read. Public so the battery can try it on a temporary one.</param>
        /// <param name="problem">
        /// Null when the answer can be trusted - including "nothing is trusted yet". Otherwise why
        /// it cannot: the file could not be read, it does not hold a list of entries, or the entry
        /// for this CPU holds no valid fingerprint.
        /// </param>
        /// <returns>
        /// The trusted fingerprint, or null when none is: no file, no entry for this CPU, or a
        /// <paramref name="problem"/>.
        /// </returns>
        public static string FindIn(
            string path, string projectDirectory, string plc, string address, out string problem)
        {
            problem = null;

            try
            {
                string key = UserEntries.Key(plc, address);
                JArray entries = Load(path);
                JObject entry = UserEntries.Match(entries, projectDirectory, key);
                if (entry == null) return null;

                // Matches accepts only a well-formed fingerprint, so one compared with itself
                // says whether it is one.
                string fingerprint = entry["fingerprint"]?.Value<string>();
                if (CertificateFingerprint.Matches(fingerprint, fingerprint)) return fingerprint;

                // An entry blanked or cut short is damage, not a first use - nor a changed
                // certificate to be asked about: reading it as either would make the question a habit.
                problem = "The entry for " + key + " in " + path + " holds no valid fingerprint.";
                return null;
            }
            catch (Exception exception)
            {
                problem = path + " could not be read: " + exception.Message;
                return null;
            }
        }

        /// <inheritdoc cref="SaveIn"/>
        public static string Save(string projectDirectory, string plc, string address, string fingerprint) =>
            SaveIn(FilePath, projectDirectory, plc, address, fingerprint);

        /// <param name="path">The file to write. Public so the battery can try it on a temporary one.</param>
        /// <returns>
        /// Null once it is stored, or why it could not be. Never a throw - the capture already
        /// worked and this is a courtesy - and never an overwrite of a file that cannot be parsed.
        /// </returns>
        public static string SaveIn(
            string path, string projectDirectory, string plc, string address, string fingerprint)
        {
            try
            {
                string key = UserEntries.Key(plc, address);
                if (string.IsNullOrWhiteSpace(key))
                    return "There is neither a PLC name nor an address to trust the certificate under.";

                if (string.IsNullOrWhiteSpace(fingerprint))
                    return "There is no certificate fingerprint to remember.";

                JArray entries = Load(path);

                // Already trusted: nothing to write. A file somebody made read-only on purpose
                // would otherwise warn on every capture for no change at all.
                JObject existing = UserEntries.Match(entries, projectDirectory, key);
                if (CertificateFingerprint.Matches(existing?["fingerprint"]?.Value<string>(), fingerprint))
                    return null;

                UserEntries.Remove(entries, projectDirectory, key);

                entries.Add(new JObject
                {
                    ["project"] = projectDirectory ?? string.Empty,
                    ["key"] = key,
                    ["address"] = address,
                    ["fingerprint"] = fingerprint
                });

                UserEntries.Store(path, entries);
                return null;
            }
            catch (Exception exception)
            {
                return exception.Message;
            }
        }

        /// <summary>
        /// Stricter than <see cref="UserEntries.Load"/>, which the credential store can afford. Only
        /// a file that is not there means nothing is trusted: one that is there but cannot be opened -
        /// <see cref="File.Exists"/> answers false for that too, so it is not asked - or that does
        /// not hold a list of entries throws, and the caller turns that into a problem.
        /// </summary>
        private static JArray Load(string path)
        {
            string text;

            try
            {
                text = File.ReadAllText(path);
            }
            catch (FileNotFoundException)
            {
                return new JArray();
            }
            catch (DirectoryNotFoundException)
            {
                return new JArray();
            }

            JArray entries = JObject.Parse(text)["entries"] as JArray;
            if (entries == null) throw new InvalidDataException("The file does not hold a list of entries.");

            foreach (JToken entry in entries)
                if (!(entry is JObject)) throw new InvalidDataException("The file holds an entry that is not an object.");

            return entries;
        }
    }
}
