using System.Runtime.Serialization;

namespace Core.Config
{
    [DataContract]
    public class Config
    {
        /// <summary>
        /// The schema the file follows, <c>2</c> today. Null when the file does not say. An
        /// object, because as an integer the serializer would read <c>"2"</c> and <c>2.0</c> as
        /// 2, which the schema and the editor refuse; <see cref="ConfigLoader"/> judges it.
        /// </summary>
        [DataMember(Name = "version")]
        public object Version { get; set; }

        [DataMember(Name = "metadata")]
        public Metadata Metadata { get; set; }

        [DataMember(Name = "coreRemoteRepositoryConfig")]
        public CoreRemoteRepositoryConfig CoreRemoteRepositoryConfig { get; set; }

        [DataMember(Name = "coreLocalRepositoryConfig")]
        public CoreLocalRepositoryConfig CoreLocalRepositoryConfig { get; set; }

        [DataMember(Name = "projectConfig")]
        public ProjectConfig ProjectConfig { get; set; }

        /// <summary>Where the core comes from. Null when the project uses none.</summary>
        [DataMember(Name = "coreRepo")]
        public RepositoryConfig CoreRepo { get; set; }

        /// <summary>Where the block templates come from. Null when the project uses none.</summary>
        [DataMember(Name = "templateRepo")]
        public RepositoryConfig TemplateRepo { get; set; }

        [DataMember(Name = "hierarchy")]
        public Hierarchy Hierarchy { get; set; }

        [DataMember(Name = "codingStyle")]
        public CodingStyle CodingStyle { get; set; }
    }
}
