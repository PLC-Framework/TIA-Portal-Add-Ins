using System;
using System.Security.Cryptography;
using System.Text;

namespace S7PlcWebserverApi
{
    /// <summary>
    /// The identity of a CPU's TLS certificate, as the text an operator can read, store and compare.
    ///
    /// The CPU's certificate is self-signed, so there is no chain to validate and no authority to
    /// ask. What matters is that it is the same CPU as last time, which is what pinning checks:
    /// the fingerprint is kept after the first connection the operator accepts and every later
    /// one must present the same.
    ///
    /// SHA-256 of the raw certificate, and not <c>X509Certificate.GetCertHashString()</c>, which is
    /// SHA-1: a collision attack on SHA-1 is within reach, and the fingerprint is the only thing
    /// standing between the password and whoever answers on that address.
    /// </summary>
    public static class CertificateFingerprint
    {
        private const int Sha256HexDigits = 64;

        /// <summary>
        /// The fingerprint as upper-case hex pairs joined by colons (95 characters), or null when
        /// there is no certificate to fingerprint.
        /// </summary>
        public static string Of(byte[] certificate)
        {
            if (certificate == null || certificate.Length == 0) return null;

            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(certificate);
                StringBuilder text = new StringBuilder(hash.Length * 3 - 1);

                for (int index = 0; index < hash.Length; index++)
                {
                    if (index > 0) text.Append(':');
                    text.Append(hash[index].ToString("X2"));
                }

                return text.ToString();
            }
        }

        /// <summary>
        /// Whether two fingerprints are the same one. Only the hex digits count, in either case,
        /// so a value somebody typed or edited by hand - lower case, no colons - still matches.
        /// Nothing matches a missing or blank value, and a truncated one is not a SHA-256.
        /// </summary>
        public static bool Matches(string expected, string presented)
        {
            string left = Normalise(expected);
            string right = Normalise(presented);

            return left != null && right != null
                && left.Length == Sha256HexDigits
                && string.Equals(left, right, StringComparison.Ordinal);
        }

        /// <summary>The hex digits of a fingerprint in upper case, or null when it has none.</summary>
        private static string Normalise(string fingerprint)
        {
            if (string.IsNullOrWhiteSpace(fingerprint)) return null;

            StringBuilder digits = new StringBuilder(Sha256HexDigits);
            foreach (char character in fingerprint)
                if (Uri.IsHexDigit(character))
                    digits.Append(char.ToUpperInvariant(character));

            return digits.Length == 0 ? null : digits.ToString();
        }
    }
}
