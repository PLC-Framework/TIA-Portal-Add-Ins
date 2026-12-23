using System;
using System.Collections.Generic;

namespace Satellite.DataBlockSnapshot.Capture
{
    public sealed class CaptureSettings
    {
        public string Address { get; set; }
        public string User { get; set; }
        public string Password { get; set; }
        public string Folder { get; set; }
        public TimeSpan Timeout { get; set; }
        public IReadOnlyList<string> DataBlocks { get; set; }

        /// <summary>
        /// The SHA-256 fingerprint trusted for this CPU's certificate, or null when none is yet.
        /// Null is not "accept anything": the client refuses, and the caller asks the operator.
        /// </summary>
        public string Fingerprint { get; set; }
    }
}
