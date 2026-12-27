using System;

namespace Openness.Shared
{
    /// <summary>
    /// The version of the Openness API an executable was built against: how the registry and the
    /// folders spell it, and which assemblies can stand for it.
    /// </summary>
    internal sealed class ApiVersion
    {
        /// <summary>
        /// The first TIA Portal whose API talks to that TIA Portal and no other. **From here on an
        /// assembly of another version is never an answer**: V21 and V21.1 share assembly names and
        /// public key token, so the wrong one loads without a word and then finds no TIA Portal.
        /// </summary>
        private const int FirstTiedToItsPortal = 21;

        private readonly Version _version;

        private ApiVersion(string registry, Version version)
        {
            Registry = registry;
            _version = version;
        }

        /// <summary>As the registry spells it: <c>20.0</c>, <c>21.1</c>.</summary>
        public string Registry { get; }

        /// <summary>As a folder spells it: <c>V20</c>, <c>V21.1</c> - no minor when it is zero.</summary>
        public string Segment => "V" + _version.ToString(_version.Minor == 0 ? 1 : 2);

        public static ApiVersion Parse(string text)
        {
            Version parsed;

            if (string.IsNullOrWhiteSpace(text) || !Version.TryParse(text.Trim(), out parsed) || parsed.Major < 1)
                throw new ArgumentException("A TIA version as the registry spells it, such as 20.0 or 21.1.", nameof(text));

            return new ApiVersion(text.Trim(), parsed);
        }

        /// <summary>
        /// Whether an assembly of this version can be loaded in place of the one built against:
        /// the same version, or for the V17-V20 build an older API, which is how one executable
        /// serves V17, V18 and V19 too.
        /// </summary>
        public bool Accepts(Version found)
        {
            if (found == null) return false;
            if (found.Major == _version.Major && found.Minor == _version.Minor) return true;

            return _version.Major < FirstTiedToItsPortal && found.Major < _version.Major;
        }
    }
}
