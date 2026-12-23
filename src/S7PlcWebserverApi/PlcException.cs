using System;

namespace S7PlcWebserverApi
{
    /// <summary>A JSON-RPC call reached the PLC and was rejected by it.</summary>
    public class PlcException : Exception
    {
        public PlcException(string message, int? code = null, Exception inner = null)
            : base(message, inner) => Code = code;

        /// <summary>The CPU's own error code, when it reported one.</summary>
        public int? Code { get; }
    }
}
