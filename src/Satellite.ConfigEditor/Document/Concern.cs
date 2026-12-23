namespace Satellite.ConfigEditor.Document
{
    /// <summary>One list of groups, and what the window calls it.</summary>
    public sealed class Concern
    {
        public Concern(string key, string title)
        {
            Key = key;
            Title = title;
        }

        public string Key { get; }

        public string Title { get; }

        public override string ToString() => Title;
    }
}
