namespace Satellite.ConfigEditor.Document
{
    /// <summary>Where a new config.json starts from. The operator chooses; nothing is preferred silently.</summary>
    public enum TemplateSource
    {
        /// <summary>The template compiled into this executable: always the current contract.</summary>
        System,

        /// <summary>The copy at <c>%LOCALAPPDATA%\PLC-Framework\config.template.json</c>, shaped to a plant.</summary>
        User
    }
}
