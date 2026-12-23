using System;

namespace S7PlcWebserverApi
{
    /// <summary>The PLC could not be reached at all.</summary>
    public sealed class PlcConnectionException : PlcException
    {
        public PlcConnectionException(string message, Exception inner = null)
            : base(message, null, inner) { }
    }
}
