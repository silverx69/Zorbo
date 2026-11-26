namespace Zorbo.Chat
{
    public interface IServerProfile
    {
        string Name { get; set; }

        string Topic { get; set; }

        string Version { get; set; }

        Language Language { get; set; }

        SupportFlags Flags { get; set; }

        void CopyFrom(IServerProfile profile);
    }
}