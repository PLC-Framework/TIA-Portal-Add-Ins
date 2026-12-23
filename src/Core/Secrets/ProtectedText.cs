using System;
using System.Security.Cryptography;
using System.Text;

namespace Core.Secrets
{
    /// <summary>
    /// Text encrypted with Windows' DPAPI at **user** scope: only the Windows user who wrote
    /// it can read it back, normally on the same machine. Windows manages the keys; this
    /// framework keeps none.
    ///
    /// **For the satellites only.** DPAPI asks for a permission TIA's partial trust does not
    /// grant, so an Add-In that called this would get a SecurityException.
    /// </summary>
    public static class ProtectedText
    {
        /// <param name="purpose">
        /// What the text is for. It goes into the encryption, so text protected for one purpose
        /// cannot be pasted into another file and read there. Changing it loses what is stored.
        /// </param>
        /// <returns>The encrypted text in base64. Null is protected as an empty string.</returns>
        public static string Protect(string clear, string purpose)
        {
            byte[] cipher = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(clear ?? string.Empty),
                Encoding.UTF8.GetBytes(purpose),
                DataProtectionScope.CurrentUser);

            return Convert.ToBase64String(cipher);
        }

        /// <returns>
        /// The original text, or null when it cannot be read: it is damaged, or it was written
        /// for another purpose, by another user or on another machine.
        /// </returns>
        public static string Unprotect(string stored, string purpose)
        {
            if (string.IsNullOrEmpty(stored)) return null;

            try
            {
                byte[] clear = ProtectedData.Unprotect(
                    Convert.FromBase64String(stored),
                    Encoding.UTF8.GetBytes(purpose),
                    DataProtectionScope.CurrentUser);

                return Encoding.UTF8.GetString(clear);
            }
            catch (Exception exception) when (exception is CryptographicException || exception is FormatException)
            {
                return null;
            }
        }
    }
}
