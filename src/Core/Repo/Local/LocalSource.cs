using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Core.Config;
using Core.Secrets;

namespace Core.Repo.Local
{
    /// <summary>
    /// Where a core comes from, resolved to paths something can actually open.
    ///
    /// **The local half, beside <see cref="Remote.RemoteCopy"/> rather than through it.** Both
    /// end in the same two places in the project - the graph at <c>repo\core.json</c>, and the
    /// sources a download needs in <c>repo\tmp\</c> - so the catalogue, the comparison and the
    /// import never learn which half brought them. That used to be said of one mirrored folder;
    /// since 2026-09-22 nothing is mirrored, and it is true of those two places instead.
    ///
    /// **`folder` is the path inside the repository, and it is written with forward slashes**
    /// in a file that Windows will resolve. `plc/s7-1x00/core` is what the real configuration
    /// carries, so the separators are normalised here rather than at four call sites.
    /// </summary>
    public sealed class LocalSource
    {
        private LocalSource(string root, string folder, string coreFolder, string graphFile, string problem)
        {
            Root = root;
            Folder = folder;
            CoreFolder = coreFolder;
            GraphFile = graphFile;
            Problem = problem;
        }

        /// <summary>The repository root, which is what a node's <c>file</c> is relative to.</summary>
        public string Root { get; }

        /// <summary>
        /// The core's path inside the repository, as the configuration spells it and with
        /// forward slashes kept - because that is the form a node's <c>file</c> uses, and
        /// stripping one prefix from the other is what turns a node into a file on disk.
        /// </summary>
        public string Folder { get; }

        /// <summary>The core folder itself: <see cref="Root"/> and <see cref="Folder"/> joined.</summary>
        public string CoreFolder { get; }

        /// <summary>The dependency file inside the core folder, today <c>core.json</c>.</summary>
        public string GraphFile { get; }

        /// <summary>Why this could not be resolved, or null when it was.</summary>
        public string Problem { get; }

        public bool Resolved => Problem == null;

        /// <summary>
        /// The local repository named by <c>coreRepo</c>.
        ///
        /// **It does not check that any of it exists.** That is environmental - the same
        /// separation `EnvironmentValidator` already draws - and this runs inside TIA Portal,
        /// where a configuration prepared for another station is not wrong because a drive
        /// is not mapped here. <see cref="Exists"/> asks that question when somebody wants it
        /// asked.
        ///
        /// **Its empty-field checks are a guard, not the validation.** `PlcCoreRefresh` runs
        /// `RepositoryValidator.Validate` first and refuses by path in the file; these stay so a
        /// caller that did not cannot be handed a source built on nothing.
        ///
        /// **The three fields are expanded with <paramref name="lookup"/> before any path is
        /// built**, the way `EnvironmentValidator` expands them (audit finding H03). The editor
        /// accepts <c>${CORE_ROOT}</c> in them and promises it is resolved; without this the
        /// updater looked for a folder literally named <c>${CORE_ROOT}</c>. A reference the
        /// lookup cannot answer is a problem naming the field and the variable - never the
        /// variable's value - and a null lookup answers nothing, as <see cref="Variables"/>
        /// already treats it. A lookup that throws is the same as one that does not know.
        /// </summary>
        public static LocalSource Of(RepositoryConfig local, Func<string, string> lookup)
        {
            if (local == null) return Failed("This project names no local repository.");

            if (string.IsNullOrWhiteSpace(local.RepositoryPath))
                return Failed("coreRepo.repositoryPath is empty.");

            if (string.IsNullOrWhiteSpace(local.Folder))
                return Failed("coreRepo.folder is empty.");

            if (string.IsNullOrWhiteSpace(local.DependencyFile))
                return Failed("coreRepo.dependencyFile is empty.");

            string whole = local.RepositoryPath + local.Folder + local.DependencyFile;

            string refused = Refused("coreRepo.repositoryPath", local.RepositoryPath, whole, lookup)
                ?? Refused("coreRepo.folder", local.Folder, whole, lookup)
                ?? Refused("coreRepo.dependencyFile", local.DependencyFile, whole, lookup);

            if (refused != null) return Failed(refused);

            string repository = Variables.Expand(local.RepositoryPath.Trim(), lookup);
            string coreFolderValue = Variables.Expand(local.Folder.Trim(), lookup);
            string dependencyFile = Variables.Expand(local.DependencyFile.Trim(), lookup);

            string unset = Unset("coreRepo.repositoryPath", local.RepositoryPath, repository)
                ?? Unset("coreRepo.folder", local.Folder, coreFolderValue)
                ?? Unset("coreRepo.dependencyFile", local.DependencyFile, dependencyFile);

            if (unset != null) return Failed(unset);

            try
            {
                // No `Path.GetFullPath`: it demands FileIOPermission and throws inside TIA's
                // partial trust (audit H22, 2026-12-17). Only separators are normalised, as
                // `EnvironmentValidator` does; a relative repository stays relative and the
                // OS resolves it against the working directory when something opens it.
                string root = repository.Replace('/', Path.DirectorySeparatorChar);
                string folder = coreFolderValue.Replace('\\', '/').Trim('/');
                string coreFolder = Path.Combine(root, folder.Replace('/', Path.DirectorySeparatorChar));
                string graphFile = Path.Combine(coreFolder, dependencyFile);

                return new LocalSource(root, folder, coreFolder, graphFile, null);
            }
            catch (Exception exception)
            {
                // A path with a character Windows will not take, or one long enough to be
                // refused outright. Both are the configuration's problem, said in one line
                // rather than thrown into TIA's process.
                return Failed("The local repository path could not be read: " + exception.Message);
            }
        }

        /// <summary>
        /// Why this repository cannot be used on this machine right now, or null when it can.
        /// Environmental, so it is asked separately and its answer is allowed to be temporary.
        /// </summary>
        public string Exists()
        {
            if (!Resolved) return Problem;

            try
            {
                if (!Directory.Exists(Root)) return "The repository folder does not exist: " + Root;
                if (!Directory.Exists(CoreFolder)) return "The core folder does not exist: " + CoreFolder;
                if (!File.Exists(GraphFile)) return "The dependency file does not exist: " + GraphFile;

                return null;
            }
            catch (Exception exception)
            {
                return "The repository could not be read: " + exception.Message;
            }
        }

        /// <summary>
        /// The sentence for the first reference <paramref name="written"/> holds that the lookup
        /// left unanswered in <paramref name="expanded"/>, or null. Only what the configuration
        /// wrote is named, as <c>EnvironmentValidator</c> names it: a value that itself holds
        /// <c>${...}</c> is the lookup's text, not a reference anybody configured.
        /// </summary>
        private static string Unset(string field, string written, string expanded)
        {
            IReadOnlyList<string> left = Variables.References(expanded);

            string name = Variables.References(written).FirstOrDefault(left.Contains);

            if (name == null) return null;

            return field + ": ${" + name + "} is not set. Add it to the .env at " +
                (InstallPaths.EnvFile ?? "the per-user folder") + ".";
        }

        private static string Refused(string field, string written, string whole, Func<string, string> lookup)
        {
            string refusal = NetworkPath.Refusal(written, whole, lookup);

            return refusal == null ? null : field + ": " + refusal;
        }

        private static LocalSource Failed(string problem) => new LocalSource(null, null, null, null, problem);
    }
}
