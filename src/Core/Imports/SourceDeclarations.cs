using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

using Core.Config;

namespace Core.Imports
{
    /// <summary>
    /// The objects a source declares - <c>.scl</c>, <c>.udt</c>, <c>.db</c>, <c>.awl</c> - and a
    /// SIMATIC SD <c>.s7dcl</c>, which declares its one object the same way:
    ///
    /// <code>
    /// FUNCTION_BLOCK "_oc_template"
    /// FUNCTION "_queue" : Int
    /// DATA_BLOCK "OC_DATA"
    /// TYPE "queueInstanceAttributes"
    /// ORGANIZATION_BLOCK "MAIN"
    /// </code>
    ///
    /// **Comments and strings are taken out before anything is matched**, so a declaration
    /// somebody commented out - with <c>//</c>, <c>(* *)</c> or <c>/* */</c> - is not read as one.
    /// The core's own sources open their documentation with <c>//(*--</c>, which is exactly the
    /// shape a line-by-line reading gets wrong.
    ///
    /// **Only names, never the body.** Nothing here parses a declaration section or a
    /// statement; that belongs to TIA, which says why a source will not generate.
    /// </summary>
    internal static class SourceDeclarations
    {
        // A keyword at the start of a line, or right after the END_ of the declaration before it,
        // then the name - quoted as TIA writes it, or bare as a hand-written source may. TIA
        // generates both of two blocks on one line (N03, measured 2026-12-27), so the second
        // must not go uncounted; a keyword anywhere else on a line is taken for a word in a title.
        // FUNCTION_BLOCK comes before FUNCTION, which would otherwise never be reached: an
        // underscore is not a separator. The name may be on a later line (audit H09,
        // 2026-12-17): TIA reads it there too, so a declaration split that way must not go
        // uncounted. Any other quoted name is matched whole and thrown away, so an END_ inside
        // one is not taken for the end of a declaration.
        private static readonly Regex Declaration = new Regex(
            @"(?:^[ \t]*|\bEND_(?:FUNCTION_BLOCK|FUNCTION|ORGANIZATION_BLOCK|DATA_BLOCK|TYPE)\b[\s;]*)" +
            @"(?<keyword>FUNCTION_BLOCK|FUNCTION|ORGANIZATION_BLOCK|DATA_BLOCK|TYPE)\s+(?:""(?<quoted>[^""\r\n]+)""|(?<numbered>%?(?:FC|FB|OB|DB|UDT)\s*\d+\b)|(?<bare>[^\W\d]\w*))" +
            @"|""[^""\r\n]*""",
            RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // TIA takes the rest of the line after TITLE = as text, a comment's opening included
        // (measured in V20 and V21.1, 2026-12-27). Not a #variable, a member, or a parameter
        // called title, whose signs are := and =>.
        private static readonly Regex Title = new Regex(
            @"\G(?<![\w#."":])TITLE[ \t]*=(?!>)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Every declaration in the text, in its order. Empty when there is none.</summary>
        /// <param name="numbered">
        /// The first declaration that gives a number and no name, as in <c>FUNCTION FC 212</c>, or
        /// null. It is not among the ones returned: TIA names the block itself, <c>FC212</c>, and
        /// which one in the project it replaces is not something the source says.
        /// </param>
        internal static IReadOnlyList<DeclaredObject> Read(string text, out string numbered)
        {
            numbered = null;

            List<DeclaredObject> found = new List<DeclaredObject>();
            if (string.IsNullOrEmpty(text)) return found;

            foreach (Match match in Declaration.Matches(Uncommented(text)))
            {
                if (!match.Groups["keyword"].Success) continue;

                if (match.Groups["numbered"].Success)
                {
                    numbered = numbered ?? match.Groups["numbered"].Value;
                    continue;
                }

                string name = match.Groups["quoted"].Success ? match.Groups["quoted"].Value : match.Groups["bare"].Value;
                if (string.IsNullOrWhiteSpace(name)) continue;

                // Blanks alone: a name read as ANSI may end in a no-break space that is part of it.
                name = name.Trim(' ', '\t');

                found.Add(new DeclaredObject(name, KindOf(match.Groups["keyword"].Value)));
            }

            return found;
        }

        private static string KindOf(string keyword)
        {
            switch (keyword.ToUpperInvariant())
            {
                case "FUNCTION_BLOCK": return CodingStyleNames.FB;
                case "FUNCTION": return CodingStyleNames.FC;
                case "ORGANIZATION_BLOCK": return CodingStyleNames.OB;
                case "TYPE": return CodingStyleNames.PlcStruct;
                default: return DeclaredObject.DataBlock;
            }
        }

        /// <summary>
        /// The text with every comment and every string literal replaced by spaces, line breaks
        /// kept, so a match still starts where its line does.
        ///
        /// **A quoted name is kept**: <c>"..."</c> is an identifier in SCL, and the one thing
        /// this is looking for. <c>'...'</c> is a string, and what is inside it - a path, a
        /// comment-looking <c>//</c> - is not source.
        /// </summary>
        private static string Uncommented(string text)
        {
            StringBuilder kept = new StringBuilder(text.Length);
            int i = 0;

            while (i < text.Length)
            {
                char c = text[i];
                char next = i + 1 < text.Length ? text[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    while (i < text.Length && text[i] != '\n') { kept.Append(Blank(text[i])); i++; }
                }
                else if ((c == '(' && next == '*') || (c == '/' && next == '*'))
                {
                    char close = c == '(' ? ')' : '/';
                    kept.Append("  ");
                    i += 2;

                    while (i < text.Length && !(text[i] == '*' && i + 1 < text.Length && text[i + 1] == close))
                    {
                        kept.Append(Blank(text[i]));
                        i++;
                    }

                    if (i < text.Length) { kept.Append("  "); i += 2; }
                }
                else if ((c == 'T' || c == 't') && Title.IsMatch(text, i))
                {
                    while (i < text.Length && text[i] != '\n') { kept.Append(text[i]); i++; }

                    // Closed here, so a title ending in a keyword does not find its name in the
                    // next line.
                    kept.Append(';');
                }
                else if (c == '\'')
                {
                    kept.Append(' ');
                    i++;

                    while (i < text.Length && text[i] != '\'' && text[i] != '\n')
                    {
                        // $ escapes what follows it: $' does not close the string, and $$ does
                        // not escape the quote after it.
                        if (text[i] == '$' && i + 1 < text.Length && text[i + 1] != '\n') { kept.Append(' '); i++; }

                        kept.Append(Blank(text[i]));
                        i++;
                    }

                    if (i < text.Length && text[i] == '\'') { kept.Append(' '); i++; }
                }
                else if (c == '"')
                {
                    // Copied through whole, so a // inside a name cannot open a comment.
                    kept.Append(c);
                    i++;

                    while (i < text.Length && text[i] != '"' && text[i] != '\n') { kept.Append(text[i]); i++; }

                    if (i < text.Length && text[i] == '"') { kept.Append('"'); i++; }
                }
                else
                {
                    kept.Append(c);
                    i++;
                }
            }

            return kept.ToString();
        }

        private static char Blank(char c) => c == '\n' || c == '\r' ? c : ' ';
    }
}
