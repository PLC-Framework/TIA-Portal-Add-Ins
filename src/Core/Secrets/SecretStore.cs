using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace Core.Secrets
{
    /// <summary>
    /// The repository tokens, by name and server, in the per-user <c>secrets.json</c>: each value
    /// encrypted by <see cref="ProtectedText"/>, the names in clear.
    ///
    ///     { "CORE_REPO_TOKEN": "AQAAANCMnd8B...", "CORE_REPO_TOKEN@git.example.com": "AQAAANCMnd8B..." }
    ///
    /// **A token is only given back for the server it was entered for.** The server comes from
    /// the project's <c>config.json</c>, which anybody may have written: without this, one that
    /// named a server of its author's would be sent the engineer's GitHub token.
    /// <see cref="UsualServer"/> is the one whose tokens carry no server in their name.
    ///
    /// **Nothing here throws**: a file that is missing, damaged or somebody else's means "that
    /// token is not available". <see cref="Problem(string)"/> says which, for a caller that is about to
    /// ask for a token that is already there.
    ///
    /// **For the satellites only**, as <see cref="ProtectedText"/> is.
    /// </summary>
    public static class SecretStore
    {
        public const string FileName = "secrets.json";

        /// <summary>The token of <c>coreRepo</c>, and the only one that section may refer to.</summary>
        public const string CoreToken = "CORE_REPO_TOKEN";

        /// <summary>The same for <c>templateRepo</c>.</summary>
        public const string TemplateToken = "TEMPLATE_REPO_TOKEN";

        /// <summary>The server of github.com's API.</summary>
        public const string UsualServer = "api.github.com";

        // Changing it loses every token already stored.
        private const string Purpose = "PLC-Framework.Core.Secrets.v1";

        // One save at a time across processes: each rewrites the whole file, so two at once would
        // lose a token. Global and named after the user, because one user's console and remote
        // desktop sessions share the file.
        private const string LockName = "Global\\" + Product.Title + ".secrets.";
        private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(5);

        private static readonly DataContractJsonSerializerSettings Format =
            new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };

        /// <summary>Where the tokens are kept, or null when the per-user folder is unknown.</summary>
        public static string FilePath => InstallPaths.UserFile(FileName);

        /// <summary>How <c>config.json</c> refers to a token: <c>${CORE_REPO_TOKEN}</c>.</summary>
        public static string ReferenceTo(string name) => "${" + name + "}";

        /// <summary>
        /// The server an API URL belongs to, with its port when it is not the usual one, or null
        /// when it is not an absolute https URL.
        ///
        /// **In its ASCII form**, `xn--` and all: this is what a message names when it asks for a
        /// token, and a host that spells github with a letter of another alphabet must not read
        /// like the real one. `Uri.Authority` would also drop the zone of an IPv6 address.
        /// </summary>
        public static string ServerOf(string apiUrl)
        {
            if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri parsed) || parsed.Scheme != Uri.UriSchemeHttps)
                return null;

            try
            {
                string host = parsed.IdnHost;
                if (parsed.HostNameType == UriHostNameType.IPv6) host = "[" + host.Trim('[', ']') + "]";

                return parsed.IsDefaultPort ? host : host + ":" + parsed.Port;
            }
            catch (UriFormatException)
            {
                // A host with no ASCII form is one nothing can connect to.
                return null;
            }
        }

        /// <summary>
        /// The token of that name for the server of <paramref name="apiUrl"/>, or null. For
        /// <see cref="UsualServer"/>, the environment variable of the same name answers when the
        /// store does not, for a build server or a test run. **The <c>.env</c> is never asked**:
        /// a token there would be in plain text.
        /// </summary>
        public static string Get(string name, string apiUrl) => Get(FilePath, name, ServerOf(apiUrl));

        /// <summary>The token of that name for <see cref="UsualServer"/>.</summary>
        public static string Get(string name) => Get(FilePath, name, UsualServer);

        /// <summary>
        /// Why a token that is stored could not be read, or null - also when there is none,
        /// which is an ordinary answer.
        /// </summary>
        public static string Problem(string name, string apiUrl) => Problem(FilePath, name, ServerOf(apiUrl));

        /// <summary>The same for <see cref="UsualServer"/>.</summary>
        public static string Problem(string name) => Problem(FilePath, name, UsualServer);

        /// <summary>
        /// Stores one token for <see cref="UsualServer"/>, or removes it when
        /// <paramref name="value"/> is empty. The others
        /// are left as they are. **A damaged file is refused, not replaced**: it may hold tokens
        /// somebody can still recover.
        /// </summary>
        /// <returns>Null on success, or a sentence naming what went wrong - never the value.</returns>
        public static string Set(string name, string value)
        {
            string path = FilePath;

            return string.IsNullOrEmpty(path)
                ? "The per-user folder could not be determined."
                : Set(path, name, UsualServer, value);
        }

        // The same three against a named file, so a test never touches the real one.

        internal static string Get(string path, string name, string server)
        {
            string key = KeyOf(name, server);
            if (key == null) return null;

            Dictionary<string, string> stored = Read(path, out _);

            if (stored != null && stored.TryGetValue(key, out string cipher))
            {
                string clear = ProtectedText.Unprotect(cipher, Purpose);
                if (!string.IsNullOrEmpty(clear)) return clear;
            }

            // It says nothing about which server it is for, so only the usual one gets it.
            if (server != UsualServer) return null;

            string variable = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(variable) ? null : variable;
        }

        internal static string Problem(string path, string name, string server)
        {
            string key = KeyOf(name, server);
            if (key == null) return null;

            Dictionary<string, string> stored = Read(path, out string error);

            if (stored == null) return "The tokens at " + path + " could not be read: " + error;

            return stored.TryGetValue(key, out string cipher) && ProtectedText.Unprotect(cipher, Purpose) == null
                ? "The stored " + key + " cannot be decrypted by this Windows user. Enter it again."
                : null;
        }

        internal static string Set(string path, string name, string server, string value)
        {
            if (!IsName(name)) return "'" + name + "' cannot be the name of a token.";

            string key = KeyOf(name, server);
            if (key == null) return "The token could not be saved: it is not known which server it is for.";

            try
            {
                using (Mutex mutex = new Mutex(false, LockName + WindowsIdentity.GetCurrent().User))
                {
                    if (!Acquire(mutex)) return "Another program is saving tokens. Try again.";

                    try { return Replace(path, key, value); }
                    finally { mutex.ReleaseMutex(); }
                }
            }
            catch (Exception exception)
            {
                return "The token could not be saved: " + exception.Message;
            }
        }

        /// <summary>What a token is stored under, or null when it cannot be stored or asked for.</summary>
        private static string KeyOf(string name, string server)
        {
            if (!IsName(name) || string.IsNullOrEmpty(server)) return null;

            return server == UsualServer ? name : name + "@" + server;
        }

        // An equals sign cannot be in the name of the environment variable that may answer for it,
        // and an at sign would be taken for the start of a server.
        private static bool IsName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.IndexOfAny(new[] { '=', '@' }) < 0;

        private static bool Acquire(Mutex mutex)
        {
            try { return mutex.WaitOne(LockWait); }
            catch (AbandonedMutexException)
            {
                // Its last owner died while saving. The lock is ours, and the file is whole:
                // SafeFile swaps it in at the end.
                return true;
            }
        }

        private static string Replace(string path, string key, string value)
        {
            Dictionary<string, string> stored = Read(path, out string error);

            if (stored == null)
                return "The tokens at " + path + " could not be read, so nothing was saved: " + error +
                       " Fix or delete that file, then save again.";

            if (!string.IsNullOrEmpty(value)) stored[key] = ProtectedText.Protect(value, Purpose);
            else if (!stored.Remove(key)) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            SafeFile.Write(path, temporary => Write(temporary, stored));

            return null;
        }

        /// <returns>What is stored, empty when there is no file, or null with the reason.</returns>
        private static Dictionary<string, string> Read(string path, out string error)
        {
            error = null;

            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new Dictionary<string, string>();

                string text = File.ReadAllText(path).Trim();

                // One flat object: its first closing brace is the last character. The serializer
                // takes a list for an empty map and stops at the end of a first object, and the
                // next save would write over whatever it had not read.
                if (!text.StartsWith("{", StringComparison.Ordinal) || text.IndexOf('}') != text.Length - 1)
                {
                    error = "it is not a single JSON object.";
                    return null;
                }

                using (MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(text), false))
                    return (Dictionary<string, string>)Serializer().ReadObject(stream);
            }
            catch (SerializationException)
            {
                // Its message can quote what it read, so it is not repeated.
                error = "it is not valid JSON.";
                return null;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return null;
            }
        }

        private static void Write(string path, Dictionary<string, string> stored)
        {
            using (FileStream stream = File.Create(path))
                Serializer().WriteObject(stream, stored);
        }

        private static DataContractJsonSerializer Serializer() =>
            new DataContractJsonSerializer(typeof(Dictionary<string, string>), Format);
    }
}
