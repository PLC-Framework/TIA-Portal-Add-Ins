using System;
using System.Text.RegularExpressions;

namespace Core.Logging
{
    /// <summary>
    /// A line on its way to disk, with anything that looks like a secret taken out of it.
    ///
    /// **`.plc-framework\` is under version control**, and `logs\` is only kept out of a commit
    /// by the allow-list `.gitignore` the config editor writes - which a project nobody opened
    /// the editor on has never had. So a token reaching a line here is a token one `git add`
    /// from a history, and this is the cheap half of not having that conversation.
    ///
    /// **It masks by shape rather than by knowing the secret**, because the thing that leaks is
    /// never the one somebody remembered to register: a GitHub or GitLab token, an
    /// `Authorization` header, the user and password in a URL, or whatever sits after the word
    /// `password` in a message somebody wrote in a hurry.
    ///
    /// **A `${VARIABLE}` reference is left exactly as it is.** It is not a secret - it is the
    /// framework's own way of saying where the secret is *not* - and masking it would throw away
    /// the one thing the line is worth reading for when a token fails to resolve.
    ///
    /// **No `RegexOptions.Compiled`**: it emits IL, and this runs inside TIA Portal's sandbox.
    /// The patterns carry a match timeout for the same reason the coding-style checker's do.
    /// </summary>
    public static class Redacted
    {
        private const string Mask = "***";

        /// <summary>What is written for a text whose patterns ran out of time.</summary>
        private const string Withheld = "(not written: checking it for secrets took too long)";

        private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(200);

        /// <summary>A token that names its own host, which is what makes these worth matching.</summary>
        private static readonly Regex Tokens = new Regex(
            @"\b(github_pat_[A-Za-z0-9_]+|gh[pousr]_[A-Za-z0-9]+|glpat-[A-Za-z0-9\-_]+)",
            RegexOptions.None, Timeout);

        /// <summary>
        /// An `Authorization` header's own shape. **`token` is deliberately not one of these**:
        /// the separated form would turn "token expired" into "token ***" and cost exactly the
        /// sentence somebody is reading the log for. A `token=` belongs to <see cref="Named"/>.
        /// </summary>
        private static readonly Regex Bearer = new Regex(
            @"\b(Bearer|Basic)\s+(?!\$\{)[A-Za-z0-9\-._~+/=]+",
            RegexOptions.IgnoreCase, Timeout);

        /// <summary>
        /// What a URL carries before its host, up to the last `@` before a path: a user and a
        /// password, or a token on its own. A `${VARIABLE}` in the password's place is left, as
        /// everywhere.
        ///
        /// **Applied last**: on a line with no path after the host, it could take the name
        /// <see cref="Named"/> goes by and leave the end of its value.
        /// </summary>
        private static readonly Regex UserInfo = new Regex(
            @"(?<=://)(?!(?:[^\s/?#:@""]*:)?\$\{\w+\}@)[^\s/?#""]+@",
            RegexOptions.None, Timeout);

        /// <summary>The words that say a value is a secret, alone or ending a longer name.</summary>
        private const string Name = @"\w*(?:password|passwd|pwd|token|secret|api[_-]?key)";

        /// <summary>
        /// A value introduced by a word that says what it is, on its own or at the end of a
        /// longer name such as `CORE_REPO_TOKEN` or `client_secret`. The `${` guard is what keeps a
        /// `token=${CORE_REPO_TOKEN}` readable, also after an opening quote.
        ///
        /// **The word may be a quoted JSON key, escaped or not** (audit H23, 2026-12-17): a
        /// closing quote, with an optional backslash before it, is accepted between the word and
        /// the `:` or `=`, so `{"password":"x"}` and `\"password\":\"x\"` are masked as well. A
        /// quoted value is read to its real closing quote, escape sequences included, so an
        /// escaped quote inside a secret does not end it early; masking more than the secret is
        /// the safe side.
        ///
        /// **Another such name is not a value**, or `token: password = x` would mask the name and
        /// leave the secret. And `PublicKeyToken` is no secret: it is part of an assembly's name,
        /// which is what a line about one that would not load is read for.
        /// </summary>
        private static readonly Regex Named = new Regex(
            @"\b(?!PublicKeyToken\b)(" + Name + @")\b(\\?[""']?\s*[:=]\s*)(?!\\?[""']?\$\{)(?!" + Name + @"\s*[:=])(\\""(?:\\\\(?:\\""|\\\\|[^\\""])|\\[^\\""]|[^\\""])*\\""|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|[^\s,;)]+)",
            RegexOptions.IgnoreCase, Timeout);

        /// <summary>
        /// <paramref name="text"/> with every secret-shaped run replaced. Null and blank come
        /// back as they went in, and **a pattern that runs long costs the text**, which is replaced
        /// by a sentence saying so: whatever was not checked may hold the secret. Nothing is
        /// thrown, because this is called on the way to writing a line.
        /// </summary>
        public static string Of(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            try
            {
                text = Tokens.Replace(text, Mask);
                text = Bearer.Replace(text, m => m.Groups[1].Value + " " + Mask);
                text = Named.Replace(text, m => m.Groups[1].Value + m.Groups[2].Value + Mask);
                text = UserInfo.Replace(text, Mask + "@");

                return text;
            }
            catch (RegexMatchTimeoutException)
            {
                return Withheld;
            }
        }
    }
}
