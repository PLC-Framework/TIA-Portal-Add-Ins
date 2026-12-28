using System;
using System.Text.RegularExpressions;

namespace BlockTemplate.Manifest
{
    /// <summary>
    /// A text variable's <c>pattern</c>, a .NET regular expression, and how a text is held to it -
    /// one wording, whether the manifest's own default does not match or a form's value does not.
    ///
    /// - **The whole text has to match**: <c>\d+</c> does not take <c>v12</c>, with or without its
    ///   own <c>^</c> and <c>$</c>.
    /// - **Given half a second.** A template may come from a remote repository, and a pattern such as
    ///   <c>(a+)+b</c> would otherwise hold the window for as long as it likes.
    /// - **A thousand characters at most**, for the same reason: .NET Framework reads
    ///   <c>[a-[b-[...]]]</c> by recursion, before any time limit, and ten thousand of them ended the
    ///   process with nothing to catch. Measured on a 1 MB stack; three thousand still read.
    /// </summary>
    internal static class TextPattern
    {
        private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(500);

        private const int Longest = 1000;

        /// <summary>What is wrong with the pattern itself, or null.</summary>
        public static string Problem(string pattern)
        {
            if (pattern.Length == 0) return "is empty: leave it out, and give a min and a max.";
            if (pattern.Length > Longest) return "holds " + pattern.Length + " characters, and may hold " + Longest + " at most.";

            try
            {
                // On its own first: "a)(b" is only a pattern once it is wrapped.
                new Regex(pattern, RegexOptions.CultureInvariant);
                Whole(pattern);
                return null;
            }
            catch (ArgumentException failed)
            {
                return "is not a regular expression: " + failed.Message;
            }
        }

        /// <summary>Why the text does not pass, or null when it does.</summary>
        public static string Mismatch(string pattern, string text)
        {
            try
            {
                return Whole(pattern).IsMatch(text) ? null : "is '" + text + "', which does not match its pattern " + pattern + ".";
            }
            catch (RegexMatchTimeoutException)
            {
                return "could not be held to its pattern " + pattern + ": it takes too long over this text.";
            }
        }

        private static Regex Whole(string pattern) => new Regex(@"\A(?:" + pattern + @")\z", RegexOptions.CultureInvariant, Limit);
    }
}
