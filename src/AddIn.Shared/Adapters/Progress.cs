namespace AddIn.Shared.Adapters
{
    /// <summary>
    /// Says where a long piece of work has got to, and answers whether the operator has asked
    /// it to stop.
    ///
    /// **One delegate for both, because they happen together**: the loop that reports progress
    /// is the loop that has to notice a cancellation, and two calls per object would be two
    /// chances to forget one of them.
    /// </summary>
    /// <param name="text">
    /// What to show, or null to ask without saying anything. Every update is a call into TIA,
    /// and a name that changes thousands of times a second is not a thing anybody reads -
    /// whereas asking whether to stop is a property read and belongs on every object.
    /// </param>
    /// <returns>True when the operator has asked to stop.</returns>
    public delegate bool Progress(string text);
}
