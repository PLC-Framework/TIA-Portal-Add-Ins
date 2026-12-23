namespace Satellite.ConfigEditor.Document
{
    /// <summary>
    /// Which of the two rule catalogues an operation is about. They never stand in for one
    /// another: an object rule is reached from a type's implements, an interface rule only
    /// from an object rule's interface.
    /// </summary>
    public enum RuleCatalogue
    {
        Object,
        Interface
    }
}
