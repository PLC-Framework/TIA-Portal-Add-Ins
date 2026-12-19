using Core.Logging;

using S7PlcWebserverApi;

using Satellite.DataBlockSnapshot.Credentials;

namespace Satellite.DataBlockSnapshot.Capture
{
    /// <summary>
    /// What runs once the CPU has accepted the login: it remembers the certificate and the
    /// credentials, on the worker's thread, and keeps what the stores could not do for the
    /// window to say afterwards. **The password is read from the settings to be saved and is
    /// never logged or exposed.**
    /// </summary>
    internal sealed class CaptureLogin
    {
        private readonly CaptureSettings _settings;
        private readonly string _project;
        private readonly string _plc;
        private readonly string _cpu;
        private readonly string _trusted;
        private readonly bool _remember;
        private readonly Log _log;

        public CaptureLogin(
            CaptureSettings settings,
            string project,
            string plc,
            string cpu,
            string trusted,
            bool remember,
            Log log)
        {
            _settings = settings;
            _project = project;
            _plc = plc;
            _cpu = cpu;
            _trusted = trusted;
            _remember = remember;
            _log = log;
        }

        /// <summary>
        /// Whether the CPU has accepted the login yet: a certificate refusal before it was sent
        /// nothing, one after it stops a capture already under way.
        /// </summary>
        public bool LoggedIn { get; private set; }

        /// <summary>
        /// What the credential store could not do, or null. Kept here because the callback runs on
        /// the worker's thread, and put in the status line once the capture is over - the capture
        /// itself is not affected by it, and saying so mid-read would be overwritten anyway.
        /// </summary>
        public string Unremembered { get; private set; }

        /// <summary>What the certificate store could not do, or null; kept for the same reason.</summary>
        public string Uncertified { get; private set; }

        /// <summary>The callback for <see cref="CaptureRunner.Run"/>, given the fingerprint the CPU presented.</summary>
        public void Accepted(string presented)
        {
            LoggedIn = true;

            // Always, whether or not Remember is ticked: the fingerprint is not a secret, and
            // Remember is about the password. And only here, once the CPU has accepted the
            // login, like the credentials - a certificate is not trusted on a refused login.
            string uncertifiedReason = CertificateStore.Save(_project, _plc, _settings.Address, presented);
            if (uncertifiedReason != null)
            {
                Uncertified = "The PLC's certificate could not be remembered, so the next capture asks again: " +
                              uncertifiedReason;
                _log.Warn(Uncertified);
            }
            else if (!CertificateFingerprint.Matches(_trusted, presented))
            {
                _log.Info("certificate of " + _cpu + " trusted from now on - " + presented);
            }

            string problem = _remember
                ? CredentialStore.Save(_project, _plc, _settings.Address, _settings.User, _settings.Password)
                : CredentialStore.Forget(_project, _plc, _settings.Address);

            if (problem == null)
            {
                _log.Info(_remember
                    ? "credentials remembered for " + _cpu + " - user " + _settings.User
                    : "credentials not remembered for " + _cpu + ", and any kept before forgotten");
                return;
            }

            Unremembered = _remember
                ? "The credentials could not be remembered: " + problem
                : "The credentials kept for this PLC could not be forgotten: " + problem;

            _log.Warn(Unremembered);
        }
    }
}
