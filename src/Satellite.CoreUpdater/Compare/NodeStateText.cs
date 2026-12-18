using Core.Repo;

namespace Satellite.CoreUpdater.Compare
{
    /// <summary>
    /// What the repository panel says about one core node, and in which ink - the same role
    /// <see cref="ComparedRow"/> plays for the objects of the project.
    /// </summary>
    internal static class NodeStateText
    {
        public static string Of(PlcCoreNodeState one)
        {
            switch (one.State)
            {
                case NodeState.Held: return "in the project";
                case NodeState.AtAnotherVersion: return "the project has v" + one.HeldVersion;
                case NodeState.Absent: return "absent";
            }

            return "not covered by the map";
        }

        /// <summary>
        /// **Absent is muted, not marked.** It is 241 of 247 rows in a project that has taken a
        /// handful of blocks, and colouring the majority says nothing; what is worth picking out
        /// is what the project already has, and where it has something else.
        /// </summary>
        public static string InkKey(NodeState state)
        {
            if (state == NodeState.Held) return "InkGood";
            if (state == NodeState.AtAnotherVersion) return "InkWarn";

            return "InkMuted";
        }
    }
}
