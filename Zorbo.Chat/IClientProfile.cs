namespace Zorbo.Chat
{
    public interface IClientProfile
    {
        Guid Guid { get; set; }

        string Username { get; set; }

        byte Age { get; set; }

        Country Country { get; set; }

        string Region { get; set; }

        string Status { get; set; }

        SupportFlags Flags { get; set; }

        void CopyFrom(IClientProfile profile);
    }
}