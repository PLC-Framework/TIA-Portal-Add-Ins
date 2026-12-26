using System;
using System.IO;

using Core.Repo.Paths;
using Core.Repo.PlcProject;

using Siemens.Engineering;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.Types;

namespace Satellite.CoreUpdater.Tia
{
    /// <summary>
    /// The V20-only part of the session: V17-V20 has no `Title` on blocks or types, so each title
    /// is read out of an export written to a scratch folder, which needs the folder, its
    /// clean-up, and more frequent progress to match. The rest is in
    /// `src/Satellite.CoreUpdater.Siemens/Tia/TiaSession*.cs`, which every executable compiles.
    /// </summary>
    internal sealed partial class TiaSession
    {
        /// <summary>
        /// How many objects pass between two updates of the text the window shows. Every tenth,
        /// because each object is an export and therefore slow enough that the count is the only
        /// sign of life.
        /// </summary>
        private const int ProgressEvery = 10;

        private string _scratch;

        /// <summary>
        /// **Every block and every type is exported to read its title**, which is the whole
        /// difference between this adapter and V21's.
        ///
        /// V17-V20 has no `Title` property on `PlcBlock` or `PlcType`, and the untyped escape
        /// hatch refuses it outright - measured on the VM: *"'Title' is not supported by type
        /// 'Siemens.Engineering.SW.Blocks.OB'"*. The export is the only way left, and it is a
        /// way this project already trusts: the coding-style check reads interfaces out of
        /// exactly these files, in exactly this TIA version.
        ///
        /// **It is not free and it is not optional.** One export per object, so a PLC of four
        /// hundred is four hundred of them - which is why this reports progress and why the
        /// maintainer was asked before it went in. Without it a block would be identified only
        /// by its native `VERSION` and `FAMILY` headers and a PLC data type, which has neither
        /// in any TIA version, not at all - and 91 of the core's 249 sources are data types.
        ///
        /// **`ExportOptions.None`**: the file is read for one string and deleted a moment
        /// later, so there is no reason to ask TIA to write out every default value as well.
        /// </summary>
        private string TitleOf(PlcBlock block, ProjectMap map) =>
            Exported(file => block.Export(file, ExportOptions.None), block.Name, map);

        private string TitleOf(PlcType type, ProjectMap map) =>
            Exported(file => type.Export(file, ExportOptions.None), type.Name, map);

        private string Exported(Action<FileInfo> export, string name, ProjectMap map)
        {
            string folder = Scratch(map);
            if (folder == null) return null;

            // One file, reused: it is written, read and deleted before the next object, so a
            // run leaves nothing behind even if it is interrupted half way.
            string path = Path.Combine(folder, "read.xml");

            try
            {
                Fresh(path);
                export(new FileInfo(path));

                using (FileStream stream = File.OpenRead(path))
                {
                    string problem;
                    string title = SimaticMlTitle.Read(stream, out problem);

                    if (problem != null) Refused(map, name + ": " + problem);

                    return title;
                }
            }
            catch (Exception exception)
            {
                // Know-how protected, inconsistent, or something TIA will not write out. One
                // object without metadata, not the end of a walk over several thousand.
                Refused(map, name + ": " + exception.Message);
                return null;
            }
            finally
            {
                Fresh(path);
            }
        }

        /// <summary>
        /// Where the exports go: the project's own <c>repo\tmp\</c>, which exists for this.
        ///
        /// **Inside the project rather than in %TEMP%**, for the reason the coding-style check
        /// already records: what is in these files is somebody's source code, and the folder
        /// beside it is the one the project already gitignores.
        /// </summary>
        private string Scratch(ProjectMap map)
        {
            if (_scratch != null) return _scratch;

            string folder = RepoPaths.TmpFor(AttachedProject?.Path?.DirectoryName);

            if (folder == null)
            {
                Refused(map, "This project has no folder, so there is nowhere to export to.");
                return null;
            }

            try
            {
                Directory.CreateDirectory(folder);
                _scratch = folder;
            }
            catch (Exception exception)
            {
                Refused(map, "The scratch folder could not be created: " + exception.Message);
                return null;
            }

            return _scratch;
        }

        private static void Fresh(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // Left silent on purpose, unlike the rest of this file's clean-ups: a file that
                // will not go makes the next export into it fail, and that refusal already
                // reaches the map's problems naming the object. A line per object here would
                // say the same thing again, four hundred times.
            }
        }

        /// <summary>What the run has to say for itself once the walk is over.</summary>
        private void Noted(ProjectMap map)
        {
            if (_refused > ListedProblems)
                map.Problems.Add("…and " + (_refused - ListedProblems) + " more that would not be read.");

            Discard();
        }

        /// <summary>
        /// The scratch folder goes when the run ends, whatever happened - it held the
        /// project's own source code for as long as one file at a time.
        /// </summary>
        private void Discard()
        {
            if (_scratch == null) return;

            try
            {
                Directory.Delete(_scratch, true);
            }
            catch (Exception exception)
            {
                // The next run reuses it, and there is nothing to tell the operator. But it held
                // the project's source one file at a time, and one that stayed is the log's to say.
                _log.Warn("the scratch folder " + _scratch + " could not be removed after the map - " + exception.Message);
            }

            _scratch = null;
        }
    }
}
