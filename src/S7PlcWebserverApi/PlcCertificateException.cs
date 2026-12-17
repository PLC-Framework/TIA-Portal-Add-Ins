using System;

namespace S7PlcWebserverApi
{
    /// <summary>
    /// The CPU's certificate is not the one this computer trusts, so the connection was refused
    /// before anything was sent - the password never left. This is not "cannot reach the PLC":
    /// the CPU answered, and the operator has to decide whether it is the CPU they mean.
    ///
    /// <see cref="IsFirstUse"/> says whether nothing was trusted yet. The caller shows
    /// <see cref="Presented"/> to the operator and, if accepted, connects again with a new client
    /// given that fingerprint.
    /// </summary>
    public sealed class PlcCertificateException : PlcException
    {
        /// <param name="ip">The address that was connected to.</param>
        /// <param name="presented">The fingerprint the CPU presented, or null if it presented none.</param>
        /// <param name="expected">
        /// The fingerprint trusted before, or null on first use. A blank one is nothing trusted
        /// too - it matches nothing - so it reads as a first use, not as a changed certificate.
        /// </param>
        public PlcCertificateException(string ip, string presented, string expected, Exception inner = null)
            : base(BuildMessage(ip, presented, Trusted(expected)), null, inner)
        {
            Presented = presented;
            Expected = Trusted(expected);
        }

        /// <summary>The SHA-256 fingerprint the CPU presented, or null if it presented no certificate.</summary>
        public string Presented { get; }

        /// <summary>The fingerprint trusted before, or null when nothing was trusted yet.</summary>
        public string Expected { get; }

        /// <summary>True when this computer has never trusted a certificate for this CPU.</summary>
        public bool IsFirstUse => Expected == null;

        private static string Trusted(string expected) =>
            string.IsNullOrWhiteSpace(expected) ? null : expected;

        private static string BuildMessage(string ip, string presented, string expected)
        {
            if (presented == null)
                return $"The PLC at {ip} presented no certificate, so the connection was refused.";

            if (expected == null)
                return $"The PLC at {ip} presented a certificate this computer has not trusted before. "
                    + $"Its SHA-256 fingerprint is {presented}.";

            return $"The certificate of the PLC at {ip} does not match the one trusted before. "
                + $"Presented: {presented}. Trusted: {expected}. "
                + "A reset or a firmware update of the CPU changes its certificate legitimately, "
                + "but so would someone in between.";
        }
    }
}
