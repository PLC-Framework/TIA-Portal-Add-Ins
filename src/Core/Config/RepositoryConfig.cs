using System.Runtime.Serialization;

namespace Core.Config
{
    /// <summary>
    /// One repository a project reads from: <c>coreRepo</c> or <c>templateRepo</c>. Both have
    /// the same shape, so both are this type. **A missing section means the project does not
    /// use that repository**; there is no other way to say it.
    /// </summary>
    [DataContract]
    public class RepositoryConfig
    {
        /// <summary>
        /// Where the repository is: <c>local</c> for a folder on this machine, or the service
        /// that hosts it, <c>github</c> today. It decides which of the fields below are required.
        /// </summary>
        [DataMember(Name = "source")]
        public string Source { get; set; }

        /// <summary>The repository's root folder on this machine. Only for <c>local</c>.</summary>
        [DataMember(Name = "repositoryPath")]
        public string RepositoryPath { get; set; }

        [DataMember(Name = "apiUrl")]
        public string ApiUrl { get; set; }

        [DataMember(Name = "owner")]
        public string Owner { get; set; }

        [DataMember(Name = "repository")]
        public string Repository { get; set; }

        [DataMember(Name = "branch")]
        public string Branch { get; set; }

        /// <summary>A reference such as <c>${CORE_REPO_TOKEN}</c>, never the token itself.</summary>
        [DataMember(Name = "token")]
        public string Token { get; set; }

        /// <summary>Path inside the repository, with forward slashes: <c>plc/s7-1x00/core</c>.</summary>
        [DataMember(Name = "folder")]
        public string Folder { get; set; }

        /// <summary>The index file inside <see cref="Folder"/>: <c>core.json</c> or <c>template.json</c>.</summary>
        [DataMember(Name = "dependencyFile")]
        public string DependencyFile { get; set; }
    }
}
