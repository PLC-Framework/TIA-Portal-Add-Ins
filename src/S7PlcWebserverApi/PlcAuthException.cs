using System;

namespace S7PlcWebserverApi
{
    /// <summary>The session token is missing, invalid or expired.</summary>
    public sealed class PlcAuthException : PlcException
    {
        public PlcAuthException(string message, int? code = null, Exception inner = null)
            : base(message, code, inner) { }
    }
}
