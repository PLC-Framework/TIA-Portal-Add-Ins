using System.Runtime.Serialization;

namespace AddIn.Shared.Handoff
{
    /// <summary>What the Add-In writes into the satellite's standard input.</summary>
    [DataContract]
    public sealed class HandoffPayload
    {
        [DataMember(Name = "projectDirectory")]
        public string ProjectDirectory { get; set; }

        [DataMember(Name = "plc")]
        public HandoffPlc Plc { get; set; }

        [DataMember(Name = "dataBlocks")]
        public string[] DataBlocks { get; set; }
    }
}
