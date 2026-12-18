namespace UI.Openness
{
    /// <summary>
    /// How much of the screen a window has asked for so far, while it attaches to TIA Portal.
    ///
    /// **It opens at the size of the one panel it is showing, and grows when TIA answers**
    /// (2026-09-21, and the reason came off a real station): TIA Portal asks the engineer to
    /// confirm that an application may access the project, and it asks while the window is
    /// starting - so a large window in the middle of the screen sits squarely on top of the box
    /// it asks in. The two then wait for each other: TIA will not answer the attach until
    /// somebody confirms, and nobody can confirm a dialog they cannot see.
    ///
    /// **Growing is one way.** Once the panels are up, the size is the operator's: a second
    /// trip through the chooser must not undo a window they resized or moved.
    /// </summary>
    public enum AttachSize
    {
        /// <summary>Attaching: one line and a progress bar, and nothing in the way.</summary>
        Waiting,

        /// <summary>The refusal, and the instances to pick from - longer than it is wide.</summary>
        Choosing,

        /// <summary>The window's own panels, which is what it is for.</summary>
        Attached
    }
}
