using System.Collections.Generic;
using System.Runtime.Serialization;

namespace Core.Config
{
    [DataContract]
    public class CodingStyle
    {
        /// <summary>
        /// Rules for the names of TIA objects. Each may carry an <c>interface</c> saying
        /// what belongs inside the object it names.
        /// </summary>
        [DataMember(Name = "objectRules")]
        public List<Rule> ObjectRules { get; set; }

        /// <summary>
        /// Rules for the names of what lives inside an object: interface members, tags,
        /// constants. Optional: a project may name its objects and say nothing of what is
        /// inside them.
        /// </summary>
        [DataMember(Name = "interfaceRules")]
        public List<Rule> InterfaceRules { get; set; }

        [DataMember(Name = "blocks")]
        public List<PlcTypeObject> Blocks { get; set; }

        [DataMember(Name = "technologyObjects")]
        public List<PlcTypeObject> TechnologyObjects { get; set; }

        [DataMember(Name = "tagTables")]
        public List<PlcTypeObject> TagTables { get; set; }

        [DataMember(Name = "types")]
        public List<PlcTypeObject> Types { get; set; }

        [DataMember(Name = "alarmTextLists")]
        public List<PlcTypeObject> AlarmTextLists { get; set; }
    }
}
