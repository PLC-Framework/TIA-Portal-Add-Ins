using System;
using System.Collections.Generic;
using System.IO;

using Core.Repo;
using Core.Repo.PlcCore;

using Siemens.Engineering;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Units;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The constant tables part of the session: a tag table of constants built object by object
    /// from the core's `.xlsx`. The rest of the class is in the other `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// A tag table of constants, which the core keeps as <c>.xlsx</c> - **built object by
        /// object, because Openness will not read the workbook.**
        ///
        /// The first version handed the file straight to `PlcTagTableComposition.Import`, which
        /// takes a `FileInfo` and no format and looked like the door. It is not: on the VM it
        /// answered *"Invalid XML encountered while reading Simatic ML file: Data at the root
        /// level is invalid. Line 1, position 1."* TIA Portal imports Excel from its own user
        /// interface and Openness does not expose that path, so the table, its constants and its
        /// tags are created one at a time - `Create(name)`, `Create(name, dataType, value)` and
        /// `Create(name, dataType, logicalAddress)`, all of which the assembly does declare.
        ///
        /// **The folder is the node's family, like every other object in this download**, and not
        /// the workbook's own `TagTable Properties` sheet. That sheet names a TIA tree folder in
        /// one plant's convention - `90_LIbrary\ADT\ADT` - which is where the table happens to
        /// sit rather than where the core says it belongs; a table placed by it would land
        /// somewhere *sync folders with core* then wants to move it out of.
        ///
        /// **A table already there is deleted and rebuilt**, which is what replacing means: an
        /// enumeration that has dropped a constant must drop it here too, and creating over the
        /// top would leave the retired one behind with nothing saying so. **It is looked for in
        /// the whole tree, not only in the family's folder** - a table of that name anywhere else
        /// made the create fail, a name being unique across a PLC's software - and the new one is
        /// built in the family's folder, so a download also puts a misplaced table back. The old
        /// one is exported first and put back where it was if the new one cannot be made, for the
        /// reason <see cref="Relocated"/> records.
        ///
        /// **A constant TIA refuses is named and the rest still go in.** Nothing is rolled back
        /// in this window, so the honest outcome is the table as complete as the workbook allowed
        /// with what would not go named - a constants table quietly three entries short is the
        /// silent hole every other part of this feature is shaped to avoid.
        /// </summary>
        private ImportedNode TagTable(
            PlcSoftware software, PlcUnitBase into, PlannedNode planned, string project)
        {
            ConstantsWorkbook workbook = ConstantsWorkbook.Of(planned.Source);

            if (!workbook.Read) return ImportedNode.Refused(planned, workbook.Problem);

            // Checked before anything reaches TIA (audit H09, 2026-12-17): the table the workbook
            // names is the one looked up and deleted below, whatever the node is called.
            string named = DownloadGuard.TableProblem(workbook.Name, planned.Node.Base);

            if (named != null) return ImportedNode.Refused(planned, named);

            PlcTagTableGroup root = into == null ? (PlcTagTableGroup)software.TagTableGroup : into.TagTableGroup;
            PlcTagTable existing = FoundTable(root, workbook.Name);

            // The last look before anything is written (audit H09, 2026-12-17), so before even the
            // folders are made: a table the comparison did not include was never put in front of
            // the operator.
            string appeared = DownloadGuard.AppearedProblem(
                HeldAtLoad(planned, Destination.TagTable), existing != null, workbook.Name);

            if (appeared != null) return ImportedNode.Refused(planned, appeared);

            PlcTagTableGroup group = Tables(root, planned.Folder);

            string backup = null;
            PlcTagTableGroup home = null;
            bool moved = false;

            if (existing != null)
            {
                // TIA rebuilds the default table if it is deleted, and it never comes from the core.
                if (existing.IsDefault) return ImportedNode.Refused(planned, "It is the PLC's default tag table.");

                moved = group.TagTables.Find(workbook.Name) == null;
                home = existing.Parent as PlcTagTableGroup ?? root;
                backup = Backup(project, workbook.Name);

                existing.Export(new FileInfo(backup), ExportOptions.WithDefaults);
                existing.Delete();
            }

            PlcTagTable table;

            try
            {
                table = group.TagTables.Create(workbook.Name);
            }
            catch (Exception exception)
            {
                if (backup == null) throw;

                PlcTagTableGroup back = home;

                return PutBack(
                    planned, exception.Message, backup,
                    () => back.TagTables.Import(new FileInfo(backup), ImportOptions.Override));
            }

            if (backup != null) Drop(backup);

            List<string> refused = new List<string>();

            foreach (PlcCoreConstant constant in workbook.Constants)
            {
                try
                {
                    Describe(
                        table.UserConstants.Create(constant.Name, constant.DataType, constant.Value).Comment,
                        constant.Comment);
                }
                catch (Exception exception)
                {
                    refused.Add(constant.Name + ": " + exception.Message);
                }
            }

            foreach (PlcCoreTag tag in workbook.Tags)
            {
                try
                {
                    Describe(Made(table, tag).Comment, tag.Comment);
                }
                catch (Exception exception)
                {
                    refused.Add(tag.Name + ": " + exception.Message);
                }
            }

            if (refused.Count > 0)
                return ImportedNode.Refused(planned, Named(refused, workbook.Constants.Count + workbook.Tags.Count));

            return moved ? ImportedNode.Moved(planned, planned.From) : ImportedNode.Went(planned);
        }

        /// <summary>
        /// One tag. **A tag with no logical address loses its data type**, because Openness
        /// offers `Create(name)` and `Create(name, dataType, logicalAddress)` and nothing in
        /// between - so a type without an address cannot be expressed. Every tag in the core's
        /// own tables carries one; this is the branch for a workbook that does not.
        /// </summary>
        private static PlcTag Made(PlcTagTable table, PlcCoreTag tag) =>
            string.IsNullOrEmpty(tag.Address)
                ? table.Tags.Create(tag.Name)
                : table.Tags.Create(tag.Name, tag.DataType, tag.Address);

        /// <summary>
        /// The workbook's comment onto every editing language the project has.
        ///
        /// **`MultilingualTextItemComposition` has no `Create`** - the items that exist are the
        /// languages the project was set up with, so this writes into those and a project with
        /// none simply keeps no comment. A comment is documentation, and failing an import over
        /// one would be the wrong trade.
        /// </summary>
        private static void Describe(MultilingualText comment, string text)
        {
            if (comment == null || string.IsNullOrEmpty(text)) return;

            try
            {
                foreach (MultilingualTextItem item in comment.Items) item.Text = text;
            }
            catch (Exception)
            {
                // Documentation, not the object. See above.
            }
        }

        /// <summary>
        /// What would not go in, **named rather than counted** - up to five, then a count. A
        /// table three constants short has to say which three; one ninety short would otherwise
        /// fill the report with a line each and bury every other object's outcome.
        /// </summary>
        private static string Named(IReadOnlyList<string> refused, int of)
        {
            string said = refused.Count + " of " + of + " entries would not go in: ";

            for (int i = 0; i < refused.Count && i < 5; i++)
                said += (i > 0 ? "; " : string.Empty) + refused[i];

            return refused.Count > 5
                ? said + "; and " + (refused.Count - 5) + " more."
                : said + ".";
        }
    }
}
