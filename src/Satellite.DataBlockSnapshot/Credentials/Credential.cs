namespace Satellite.DataBlockSnapshot.Credentials
{
    /// <summary>What was remembered for one CPU.</summary>
    public sealed class Credential
    {
        public Credential(string address, string user, string password)
        {
            Address = address;
            User = user;
            Password = password;
        }

        public string Address { get; }
        public string User { get; }

        /// <summary>In the clear. It is stored encrypted; decryption happens on the way out.</summary>
        public string Password { get; }
    }
}
