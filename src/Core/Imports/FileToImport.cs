using System.Collections.Generic;

namespace Core.Imports
{
    /// <summary>
    /// One file on its way in, with what the operator said about it: whether it may overwrite
    /// what the PLC already holds under its names. A file the operator said no to is never one
    /// of these - it is left as it is, and nothing is asked of TIA about it. A file whose
    /// declarations are unknown (<see cref="ImportFile.DeclaresUnknown"/>) has no names to list,
    /// so it says yes through <see cref="UnknownAccepted"/>.
    /// </summary>
    public sealed class FileToImport
    {
        public FileToImport(ImportFile file, IReadOnlyList<ExistingObject> existing)
            : this(file, existing, false)
        {
        }

        public FileToImport(ImportFile file, IReadOnlyList<ExistingObject> existing, bool unknownAccepted)
        {
            File = file;
            Existing = existing ?? new ExistingObject[0];
            UnknownAccepted = unknownAccepted;
        }

        public ImportFile File { get; }

        /// <summary>
        /// What it would overwrite, and where each one is - empty for a file that meets nothing.
        /// **Non-empty is the operator's yes**: the question was asked and this file was ticked.
        /// </summary>
        public IReadOnlyList<ExistingObject> Existing { get; }

        /// <summary>
        /// The operator's yes to a file that <see cref="ImportFile.DeclaresUnknown"/>: it was
        /// ticked in the question although what it overwrites could not be listed.
        /// </summary>
        public bool UnknownAccepted { get; }

        public bool Overwrites => Existing.Count > 0;
    }
}
