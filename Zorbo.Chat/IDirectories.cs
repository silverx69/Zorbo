namespace Zorbo.Chat
{
    public interface IDirectories
    {
        string AppData { get; set; }
        // appData/Certs
        string Certificates { get; }
        // appData/Logs
        string Logs { get; }
        // appData/Plugins
        string Plugins { get; }
        // appData/Uploads
        string Uploads { get; }
    }
}
