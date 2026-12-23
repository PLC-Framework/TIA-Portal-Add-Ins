namespace Satellite.ConfigEditor.Editing
{
    /// <summary>
    /// One rule a type implements, shown as a tag with a cross rather than as a tick box.
    ///
    /// The catalogue runs to fifteen rules and a section to ten types: a box per pairing is
    /// a hundred and fifty controls, nearly all of them empty, and the noise hides the one
    /// thing worth reading — what this type actually implements. A tick box that
    /// *disappears* when you clear it would also behave like nothing else in Windows; a
    /// cross says exactly what it does.
    /// </summary>
    public sealed class RuleTag
    {
        public RuleTag(string id, bool isKnown)
        {
            Id = id;
            IsKnown = isKnown;
        }

        public string Id { get; }

        /// <summary>
        /// False when no rule of that name exists — a reference left dangling by a
        /// hand-edited file.
        ///
        /// It is shown in red rather than hidden, and that is the point: with tick boxes
        /// built from the catalogue there was no box to clear, so the editor could report
        /// the problem and not repair it. As a tag, removing it is one click.
        /// </summary>
        public bool IsKnown { get; }
    }
}
