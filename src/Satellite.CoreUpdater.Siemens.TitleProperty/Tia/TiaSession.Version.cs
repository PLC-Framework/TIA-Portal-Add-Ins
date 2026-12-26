using Core.Repo.PlcProject;

using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Types;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The part of the session for a TIA Portal with `Title` as a typed property on blocks and
    /// types, as V21 has: a title is read directly and nothing is exported. Every executable
    /// whose API works this way compiles this folder. The rest is in
    /// `src/Satellite.CoreUpdater.Siemens/Tia/TiaSession*.cs`, which all of them compile.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// How many objects pass between two updates of the text the window shows. Every
        /// twenty-fifth, because a typed read is fast enough that a number changing more often
        /// than that is not a number anybody reads.
        /// </summary>
        private const int ProgressEvery = 25;

        /// <summary>
        /// **V21 has `Title` as a typed property; V20 does not have it at all.** That is a real
        /// divergence between the two object models, found by compiling the session against
        /// both, and it is why reading a title is not in the common part.
        /// </summary>
        private string TitleOf(PlcBlock block, ProjectMap map) => Title(() => block.Title, block.Name, map);

        private string TitleOf(PlcType type, ProjectMap map) => Title(() => type.Title, type.Name, map);

        /// <summary>What the run has to say for itself once the walk is over.</summary>
        private void Noted(ProjectMap map)
        {
            if (_refused > ListedProblems)
                map.Problems.Add("…and " + (_refused - ListedProblems) + " more whose title would not be read.");
        }
    }
}
