using Newtonsoft.Json.Linq;

namespace S7PlcWebserverApi
{
    /// <summary>The outcome of one call inside a batch: a value, or the reason it failed.</summary>
    internal sealed class RpcResult
    {
        public JToken Value { get; }
        public string Error { get; }
        public int? Code { get; }
        public bool Succeeded => Error == null;

        public RpcResult(JToken value, string error, int? code)
        {
            Value = value;
            Error = error;
            Code = code;
        }
    }
}
