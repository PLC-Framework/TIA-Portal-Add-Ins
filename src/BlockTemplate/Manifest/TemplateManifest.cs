using System.Collections.Generic;

namespace BlockTemplate.Manifest
{
    /// <summary>
    /// What a template's manifest says, once it has read cleanly. Every list is empty rather than
    /// null when the file leaves its key out - absent and empty mean the same here.
    ///
    /// **Called the CONFIG-JSON until 2026-10-01**, after the marker that found it inside the
    /// template's first comment. Once it was a file of its own the marker had no job, and "config"
    /// already means the project's <c>config.json</c> everywhere else in this repository; a manifest
    /// is what declares what a package holds and needs, which is what this does.
    /// </summary>
    public sealed class TemplateManifest
    {
        internal TemplateManifest(
            IReadOnlyList<TiaVersion> tiaVersions, IReadOnlyList<TemplateVariable> variables,
            IReadOnlyList<GeneratedType> generatedTypes)
        {
            TiaVersions = tiaVersions;
            Variables = variables;
            GeneratedTypes = generatedTypes;
        }

        public IReadOnlyList<TiaVersion> TiaVersions { get; }

        /// <summary>
        /// What the form asks for, in the order it shows it. A block's author, version or namespace
        /// is a variable like any other (the maintainer's design, 2026-12-28; they were a
        /// <c>header</c> list before): what a future TIA version adds to a block's header is a line
        /// in a template, not a change here.
        /// </summary>
        public IReadOnlyList<TemplateVariable> Variables { get; }

        public IReadOnlyList<GeneratedType> GeneratedTypes { get; }
    }
}
