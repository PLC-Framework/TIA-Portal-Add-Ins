using System.Globalization;
using System.Text;

namespace AddIn.Shared.Handoff
{
    /// <summary>
    /// The JSON handed to a satellite, in ASCII alone.
    ///
    /// **Siemens' process wrapper chooses the encoding of the input it writes, and it is not the
    /// UTF-8 the satellite reads.** Measured on the VM on 2026-12-27, in V20 and V21.1: a project
    /// under a folder with accents reached the config editor as a folder that does not exist.
    /// JSON has its own way to write any character in ASCII, so that is how it goes, and no
    /// encoding on the way can change it.
    /// </summary>
    public static class HandoffText
    {
        /// <summary>
        /// The same JSON with every character outside ASCII written as its <c>\uXXXX</c>. Only
        /// for JSON: there such a character is always inside a string, where the escape means it.
        /// Null stays null.
        /// </summary>
        public static string Ascii(string json)
        {
            if (json == null) return null;

            StringBuilder text = new StringBuilder(json.Length);

            foreach (char c in json)
            {
                if (c < 128) text.Append(c);
                else text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }
    }
}
