using System;
using System.Security.Cryptography;
using System.Text;

using Core;

using Newtonsoft.Json.Linq;

namespace Satellite.DataBlockSnapshot.Credentials
{
    /// <summary>What was remembered for one CPU.</summary>
    public sealed class Credential
    {
        public Credential(string address, string user, string password)
        {
            Address = address;
            User = user;
            Password = password;
        }

        public string Address { get; }
        public string User { get; }

        /// <summary>In the clear. It is stored encrypted; decryption happens on the way out.</summary>
        public string Password { get; }
    }

    /// <summary>
    /// Remembers web server credentials so an afternoon of captures is not an afternoon
    /// of typing.
    ///
    /// <b>Per user, and outside the TIA project.</b> The obvious home would be the project
    /// itself, next to the exports - but TIA projects are under version control, and a
    /// file of credentials in there reaches a commit or a zipped copy sooner or later.
    /// It is also why the password is protected with DPAPI at <i>user</i> scope rather
    /// than machine scope: those two choices together mean this file is worthless to
    /// anyone but the person who wrote it, on the machine they wrote it on.
    ///
    /// The consequence, stated plainly: <b>it does not travel</b>. Copy the project to
    /// another station and the credentials are typed again. That is the price of not
    /// having a shared key, and a shared key would be obfuscation rather than encryption.
    ///
    /// Nothing here throws. A credential cache that breaks the application it is meant to
    /// smooth would be worse than no cache at all. **But a write says when it failed**: not
    /// throwing and not saying are two different things, and only the first was ever meant.
    /// </summary>
    public static class CredentialStore
    {
        // Application entropy, so a protected blob from some other program cannot be
        // dropped into this file and decrypted by it.
        private static readonly byte[] Entropy =
            Encoding.UTF8.GetBytes("PLC-Framework.Satellite.DataBlockSnapshot.credentials.v1");

        // The folder is Core's to decide - three applications write into it - while the
        // file name stays here, because nothing else reads it.
        private static string FilePath => InstallPaths.UserFile("credentials.json");

        public static Credential Find(string projectDirectory, string plc, string address)
        {
            try
            {
                JArray entries = UserEntries.Load(FilePath);
                JObject entry = UserEntries.Match(entries, projectDirectory, UserEntries.Key(plc, address));
                if (entry == null) return null;

                string password = Unprotect(entry["password"]?.Value<string>());
                if (password == null) return null;

                return new Credential(
                    entry["address"]?.Value<string>(),
                    entry["user"]?.Value<string>(),
                    password);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <returns>
        /// Null once it is stored, or why it could not be. **Still never a throw** - the capture
        /// already worked and this is a courtesy - but no longer a silence either: it used to
        /// swallow the failure, so a window whose Remember box was ticked said nothing, and the
        /// next launch asked for the password again with no way of knowing why.
        /// </returns>
        public static string Save(
            string projectDirectory, string plc, string address, string user, string password)
        {
            try
            {
                string key = UserEntries.Key(plc, address);
                if (string.IsNullOrWhiteSpace(key))
                    return "There is neither a PLC name nor an address to remember them under.";

                JArray entries = UserEntries.Load(FilePath);
                UserEntries.Remove(entries, projectDirectory, key);

                entries.Add(new JObject
                {
                    ["project"] = projectDirectory ?? string.Empty,
                    ["key"] = key,
                    ["address"] = address,
                    ["user"] = user,
                    ["password"] = Protect(password)
                });

                UserEntries.Store(FilePath, entries);
                return null;
            }
            catch (Exception exception)
            {
                return exception.Message;
            }
        }

        /// <returns>
        /// Null once nothing is kept for this CPU - including when nothing was - or why what was
        /// kept could not be removed, which matters more than it looks: a password somebody
        /// asked to forget is still on disk.
        /// </returns>
        public static string Forget(string projectDirectory, string plc, string address)
        {
            try
            {
                JArray entries = UserEntries.Load(FilePath);
                if (UserEntries.Remove(entries, projectDirectory, UserEntries.Key(plc, address))) UserEntries.Store(FilePath, entries);

                return null;
            }
            catch (Exception exception)
            {
                return exception.Message;
            }
        }

        private static string Protect(string password)
        {
            if (password == null) password = string.Empty;

            byte[] cipher = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(password), Entropy, DataProtectionScope.CurrentUser);

            return Convert.ToBase64String(cipher);
        }

        private static string Unprotect(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return null;

            try
            {
                byte[] clear = ProtectedData.Unprotect(
                    Convert.FromBase64String(stored), Entropy, DataProtectionScope.CurrentUser);

                return Encoding.UTF8.GetString(clear);
            }
            catch (Exception)
            {
                // Written by another user, or on another machine. Not an error: it just
                // means there is nothing here for whoever is running now.
                return null;
            }
        }
    }
}
