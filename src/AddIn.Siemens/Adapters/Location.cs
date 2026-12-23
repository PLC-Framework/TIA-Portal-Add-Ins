using System.Collections.Generic;

using Siemens.Engineering.SW;

namespace AddIn.Adapters
{
    /// <summary>
    /// Where something sits: its PLC, its software unit - empty for the general program -
    /// and the folders under one of those two.
    ///
    /// The three are kept apart rather than joined into a path because both readers need
    /// them apart: the report shows them as columns, and the export makes folders of them.
    /// A project holds several PLCs and a PLC several units, each repeating the same folder
    /// names, so a single string could be filtered on as a whole or not at all.
    /// </summary>
    internal struct Location
    {
        private Location(string plc, string unit, string folders)
        {
            Plc = plc;
            Unit = unit;
            Folders = folders;
        }

        public readonly string Plc;
        public readonly string Unit;
        public readonly string Folders;

        public static Location In(PlcSoftware plc) =>
            new Location(plc?.Name ?? string.Empty, string.Empty, string.Empty);

        /// <summary>The same PLC, inside one of its units, back at the root of its folders.</summary>
        public Location InUnit(string unit) => new Location(Plc, unit ?? string.Empty, string.Empty);

        public Location InFolder(string name) =>
            string.IsNullOrEmpty(name) ? this : new Location(Plc, Unit, TiaProjectPlaces.Join(Folders, name));

        public static Location Of(string plc, string unit, IEnumerable<string> folders) =>
            new Location(plc ?? string.Empty, unit ?? string.Empty, string.Join(TiaProjectPlaces.Separator, folders));
    }
}
