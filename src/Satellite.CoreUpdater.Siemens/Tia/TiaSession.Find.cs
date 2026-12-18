using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The find part of the session: finding a block, a data type or a tag table by name anywhere
    /// in its tree. The rest of the class is in the other `TiaSession*.cs` files.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// How deep a find will go looking for an object. A hand-built folder tree is three or
        /// four deep; this is a guard against a cycle rather than a limit anybody meets.
        /// </summary>
        private const int FindDepth = 32;

        /// <summary>
        /// The object, wherever in the tree it is. **By name**, which is exact: a name is unique
        /// across a PLC's software, so this cannot find the wrong one.
        /// </summary>
        private static PlcBlock FoundBlock(PlcBlockGroup group, string name, int depth = 0)
        {
            if (group == null || depth > FindDepth) return null;

            PlcBlock found = group.Blocks.Find(name);

            if (found != null) return found;

            foreach (PlcBlockUserGroup child in group.Groups)
            {
                found = FoundBlock(child, name, depth + 1);

                if (found != null) return found;
            }

            return null;
        }

        private static PlcType FoundType(PlcTypeGroup group, string name, int depth = 0)
        {
            if (group == null || depth > FindDepth) return null;

            PlcType found = group.Types.Find(name);

            if (found != null) return found;

            foreach (PlcTypeUserGroup child in group.Groups)
            {
                found = FoundType(child, name, depth + 1);

                if (found != null) return found;
            }

            return null;
        }

        private static PlcTagTable FoundTable(PlcTagTableGroup group, string name, int depth = 0)
        {
            if (group == null || depth > FindDepth) return null;

            PlcTagTable found = group.TagTables.Find(name);

            if (found != null) return found;

            foreach (PlcTagTableUserGroup child in group.Groups)
            {
                found = FoundTable(child, name, depth + 1);

                if (found != null) return found;
            }

            return null;
        }
    }
}
