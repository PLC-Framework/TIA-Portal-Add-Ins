namespace Satellite.ConfigEditor.Document
{
    /// <summary>One of the five lists, and the type names it accepts.</summary>
    public sealed class Applies
    {
        public Applies(string key, string title, params string[] types)
        {
            Key = key;
            Title = title;
            Types = types;
        }

        /// <summary>The key in the document.</summary>
        public string Key { get; }

        /// <summary>What the window calls it.</summary>
        public string Title { get; }

        /// <summary>The closed set this section's <c>type</c> must come from.</summary>
        public string[] Types { get; }
    }
}
