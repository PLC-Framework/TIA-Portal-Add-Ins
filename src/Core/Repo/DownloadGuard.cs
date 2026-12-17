using System;
using System.Collections.Generic;
using System.Linq;

using Core.Imports;

namespace Core.Repo
{
    /// <summary>
    /// The last look before a download writes into the project (audit H09, 2026-12-17).
    ///
    /// **TIA overwrites silently, and the operator's consent is the comparison made at Load.**
    /// Generating from an external source replaces whatever of that name is there, and nothing
    /// asks. The consent window only lists the collisions the comparison saw - and the comparison
    /// can be narrower than the project: the kinds and languages Load was asked to map
    /// (<c>map.Filter</c>, which <see cref="PlcCoreComparison"/> treats as a narrow map), a
    /// folder the map could not read (<c>map.Problems</c>), or an object created in TIA after
    /// Load. So this refuses anything the operator was never shown, rather than trusting that
    /// what is about to be written is what was agreed.
    ///
    /// **Pure, and in `Core` rather than the satellite**, so the battery exercises every rule
    /// with no TIA anywhere near it and both TiaSession copies (V20 and V21) share one answer.
    /// Each function returns null when all is well, or the reason as one sentence for the import
    /// report. Names are compared exactly: a name differing only in case is refused too, which
    /// fails closed.
    /// </summary>
    public static class DownloadGuard
    {
        /// <summary>How many declared names a reason lists before it says there are more.</summary>
        private const int ListedNames = 5;

        /// <summary>
        /// Whether the source declares exactly the object its node names, **of the kind the tree it
        /// is generated into holds** - a source declaring more, something else, or a data type
        /// where a block is expected (or the reverse) is never handed to TIA, because generating
        /// from it writes everything it declares and overwrites each of them unasked, and the
        /// live lookup only searches the tree the extension picked. <paramref name="expectsType"/>
        /// is true when that tree is the PLC data types.
        /// </summary>
        public static string SourceProblem(string path, string name, bool expectsType)
        {
            try
            {
                ImportFile file = ImportFiles.Read(path);

                if (file == null) return "The source is not in a format this reads, so what it declares cannot be checked: " + path;
                if (file.Problem != null) return "The source was not generated, because what it declares cannot be checked: " + file.Problem;

                IReadOnlyList<DeclaredObject> objects = file.Objects;

                if (objects.Count != 1)
                    return "The source declares " + objects.Count + " objects (" + Named(objects) + ") instead of one, " +
                           "and nothing was generated: TIA would overwrite every one of them unasked.";

                if (!string.Equals(objects[0].Name, name, StringComparison.Ordinal))
                    return "The source declares '" + objects[0].Name + "' and not '" + name + "', " +
                           "and nothing was generated: TIA would overwrite '" + objects[0].Name + "' unasked.";

                if ((objects[0].Rank == ImportRank.Type) != expectsType)
                    return "The source declares '" + objects[0].Name + "', which is " +
                           (expectsType ? "not a PLC data type, but the file's extension makes it one" : "a PLC data type, but the file's extension makes it a block") +
                           ", and nothing was generated: TIA would write it into the tree that was not checked.";

                return null;
            }
            catch (Exception exception)
            {
                return "The source was not generated, because what it declares could not be checked: " + exception.Message;
            }
        }

        /// <summary>
        /// Whether the workbook names the table its node is called - **the table it names is the
        /// one that is looked up, deleted and rebuilt**, so a workbook for another name would
        /// replace a table the operator never saw.
        /// </summary>
        public static string TableProblem(string tableName, string name)
        {
            if (string.Equals(tableName, name, StringComparison.Ordinal)) return null;

            return "The workbook names the table '" + tableName + "' and not '" + name + "', " +
                   "and nothing was written: the table '" + tableName + "' would be replaced unasked.";
        }

        /// <summary>
        /// Whether the project holds something the comparison did not include - **a reason only
        /// when it was not held at Load and is held now**. That is true for every way an object can
        /// be in the project and missing from the comparison: created in TIA since Load, left out
        /// by the kinds and languages Load was asked to map, or in a folder the map could not
        /// read. One reason covers them all, because from here they cannot be told apart and the
        /// answer is the same. The reverse (held then, gone now) is simply imported: creating
        /// overwrites nothing.
        /// </summary>
        public static string AppearedProblem(bool heldAtLoad, bool heldNow, string name)
        {
            if (heldAtLoad || !heldNow) return null;

            return "'" + name + "' is in the project but was not in the comparison - created since Load, " +
                   "or outside what Load was asked to map - so it was left as it is rather than overwritten. " +
                   "Load again with it included to download it.";
        }

        private static string Named(IReadOnlyList<DeclaredObject> objects)
        {
            if (objects.Count == 0) return "none";

            string listed = string.Join(", ", objects.Take(ListedNames).Select(one => "'" + one.Name + "'"));

            return objects.Count > ListedNames ? listed + " and " + (objects.Count - ListedNames) + " more" : listed;
        }
    }
}
