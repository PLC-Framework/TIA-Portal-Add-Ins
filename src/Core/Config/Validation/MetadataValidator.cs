using System.Text.RegularExpressions;

namespace Core.Config.Validation
{
    /// <summary>
    /// The <c>metadata</c> section: who wrote the file and which edition it is. Nothing in it
    /// decides how the rest is read; the schema's own version is at the root.
    /// </summary>
    public static class MetadataValidator
    {
        /// <summary>
        /// <c>v</c> followed by two to four components of up to two digits: v2.0, v1.12.3,
        /// v9.9.9.9. Anchored, so trailing rubbish is caught rather than ignored.
        /// </summary>
        private static readonly Regex VersionPattern =
            new Regex(@"^v\d{1,2}(\.\d{1,2}){1,3}$", RegexOptions.CultureInvariant);

        public static ValidationResult Validate(Metadata metadata, string path = "metadata")
        {
            Issues issues = new Issues();
            Collect(metadata, path, issues);
            return new ValidationResult(issues.All);
        }

        internal static void Collect(Metadata metadata, string path, Issues issues)
        {
            if (!issues.RequiredObject(path, metadata)) return;

            // Optional, but a version that is present and unreadable is worse than none:
            // it looks like it means something.
            if (!string.IsNullOrWhiteSpace(metadata.Version) &&
                !VersionPattern.IsMatch(metadata.Version))
            {
                issues.Add(Issues.Field(path, "version"),
                    "Must look like v2.0, v1.12.3 or v9.9.9.9 - 'v' and two to four " +
                    "numbers of at most two digits.");
            }

            // author and description are informative and deliberately unchecked.
        }
    }
}
