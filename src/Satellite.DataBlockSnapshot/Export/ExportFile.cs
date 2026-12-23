using System;
using System.Globalization;

using Core.Exports;

namespace Satellite.DataBlockSnapshot.Export
{
    /// <summary>What one capture's file is called. Where it can go is <see cref="ExportPath"/>'s.</summary>
    public static class ExportFile
    {
        /// <summary>What stands in for an address or a block nobody named.</summary>
        private const string Unknown = "unknown";

        /// <summary>
        /// &lt;ip&gt;-&lt;DB&gt;-snapshot-&lt;timestamp&gt;.xlsx. Two captures can still ask for
        /// one name, and <see cref="ExportPath.Unique"/> settles that: they are two different
        /// readings of the machine, and neither may be lost.
        /// </summary>
        public static string NameFor(string plcAddress, string dataBlock, DateTime moment) =>
            string.Format(
                CultureInfo.InvariantCulture,
                "{0}-{1}-snapshot-{2:yyyyMMdd-HHmmss}.xlsx",
                ExportPath.Sanitise(plcAddress, Unknown), ExportPath.Sanitise(dataBlock, Unknown), moment);
    }
}
