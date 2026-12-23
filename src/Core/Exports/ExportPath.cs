using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Core.Exports
{
    /// <summary>
    /// Where a satellite writes a workbook: a folder that can take it, under a name nothing else
    /// has. What the file is called is each satellite's own.
    ///
    /// Not for the objects exported out of a project: those go where <see cref="ExportTree"/>
    /// says, and are meant to be written over.
    /// </summary>
    public static class ExportPath
    {
        /// <summary>
        /// The path to write, with " (n)" appended when the name is taken. Never overwrites: two
        /// exports are harmless side by side, and silently replacing a file somebody may already
        /// have annotated is not.
        /// </summary>
        public static string Unique(string folder, string fileName)
        {
            string candidate = Path.Combine(folder, fileName);
            if (!File.Exists(candidate)) return candidate;

            string stem = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);

            for (int n = 2; n < 1000; n++)
            {
                candidate = Path.Combine(folder,
                    string.Format(CultureInfo.InvariantCulture, "{0} ({1}){2}", stem, n, extension));

                if (!File.Exists(candidate)) return candidate;
            }

            throw new IOException("Too many files already exist with that name in " + folder + ".");
        }

        /// <summary>
        /// Why the folder cannot take the file, or null. Creates it when missing: nothing makes
        /// the folders under .plc-framework ahead of time, so the first export is what brings
        /// one into being.
        /// </summary>
        public static string ProblemWith(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return "Choose a destination folder.";

            try
            {
                DirectoryInfo directory = new DirectoryInfo(folder);
                if (!directory.Exists) directory.Create();

                string probe = Path.Combine(directory.FullName, ".plc-framework-write-test");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);

                return null;
            }
            catch (Exception exception)
            {
                return "The destination folder cannot be written to: " + exception.Message;
            }
        }

        /// <summary>A text as part of a file name: trimmed, and '_' for what Windows does not allow.</summary>
        /// <param name="fallback">What stands in for a text with nothing in it.</param>
        public static string Sanitise(string text, string fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;

            StringBuilder clean = new StringBuilder(text.Length);
            char[] invalid = Path.GetInvalidFileNameChars();

            foreach (char character in text.Trim())
                clean.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);

            return clean.ToString();
        }
    }
}
