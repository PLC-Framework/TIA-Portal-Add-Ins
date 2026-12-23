namespace Satellite.DataBlockSnapshot.Export
{
    /// <summary>One variable as it goes into the file.</summary>
    public sealed class SnapshotRow
    {
        public SnapshotRow(string variable, string dataType, object value, string error, bool readOnly)
        {
            Variable = variable;
            DataType = dataType;
            Value = value;
            Error = error;
            ReadOnly = readOnly;
        }

        /// <summary>Readable name including the parent chain: MyDB.Struct.Var.</summary>
        public string Variable { get; }

        /// <summary>What the CPU calls the type: bool, time, real, string...</summary>
        public string DataType { get; }

        /// <summary>bool, long, double or string. Null when the read failed.</summary>
        public object Value { get; }

        /// <summary>Null when the read succeeded.</summary>
        public string Error { get; }

        /// <summary>The CPU refuses writes to this variable.</summary>
        public bool ReadOnly { get; }

        public bool Succeeded => Error == null;
    }
}
