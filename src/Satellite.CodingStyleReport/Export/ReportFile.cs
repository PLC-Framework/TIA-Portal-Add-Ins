using System;
using System.Globalization;

using Core.Exports;

namespace Satellite.CodingStyleReport.Export
{
    /// <summary>What an exported report is called. Where it can go is <see cref="ExportPath"/>'s.</summary>
    public static class ReportFile
    {
        public const string Extension = ".xlsx";

        /// <summary>
        /// &lt;project&gt;-coding-style-&lt;timestamp&gt;.xlsx, the timestamp being when the check
        /// ran - the report's own moment - rather than when it was exported. The same shape
        /// as the snapshot's &lt;ip&gt;-&lt;DB&gt;-snapshot-&lt;timestamp&gt;.xlsx, so the two sort and
        /// read alike in a project's folders.
        /// </summary>
        public static string NameFor(string project, DateTime moment) =>
            string.Format(
                CultureInfo.InvariantCulture,
                "{0}-coding-style-{1:yyyyMMdd-HHmmss}{2}",
                ExportPath.Sanitise(project, "report"), moment, Extension);
    }
}
