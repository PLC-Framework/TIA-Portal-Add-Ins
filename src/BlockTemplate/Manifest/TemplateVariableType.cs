namespace BlockTemplate.Manifest
{
    /// <summary>
    /// What a variable of the manifest holds, and so which field the form draws for it. Spelled in
    /// the file as <c>list</c>, <c>boolean</c>, <c>integer</c>, <c>float</c> and
    /// <c>string</c>.
    /// </summary>
    public enum TemplateVariableType
    {
        /// <summary>A list of strings - one entry per sensor, per axis, per whatever repeats.</summary>
        List,

        Boolean,

        /// <summary>A whole number, never written with decimals: <c>5</c>.</summary>
        Integer,

        /// <summary>A number always written with decimals, as a Real takes it: <c>5.0</c>.</summary>
        Float,

        String
    }
}
