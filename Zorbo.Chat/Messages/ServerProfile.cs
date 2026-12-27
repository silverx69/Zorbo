using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Zorbo.Data;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.SERVER_PROFILE)]
    public class ServerProfile : Observable, IServerProfile, ICloneable
    {
        string name = "ZorboServer";
        string topic = "Welcome to my Zorbo server!";
        string version = "Zorbo Server 1.0";

        Language language = Language.English;
        SupportFlags flags = SupportFlags.ALL;

        [StringLength(128)]
        public string Name {
            get { return name; }
            set { SetProperty(ref name, value?.Trim()); }
        }

        [StringLength(1024)]
        public string Topic {
            get { return topic; }
            set { SetProperty(ref topic, value); }
        }

        [StringLength(32)]
        public string Version {
            get { return version; }
            set { SetProperty(ref version, value?.Trim()); }
        }

        public Language Language {
            get { return language; }
            set { SetProperty(ref language, value); }
        }

        public SupportFlags Flags {
            get { return flags; }
            set { SetProperty(ref flags, value); }
        }

        [BinaryIgnore, JsonIgnore]
        public bool AllowAvatars {
            get { return Flags.HasFlag(SupportFlags.AVATARS); }
        }

        [BinaryIgnore, JsonIgnore]
        public bool AllowPrivate {
            get { return Flags.HasFlag(SupportFlags.PRIVATE); }
        }

        [BinaryIgnore, JsonIgnore]
        public bool AllowSharing {
            get { return Flags.HasFlag(SupportFlags.SHARING); }
        }


        public ServerProfile() { }

        public ServerProfile(IServerProfile profile) => CopyFrom(profile);


        public void CopyFrom(IServerProfile profile) {
            Name = profile.Name;
            Topic = profile.Topic;
            Version = profile.Version;
            Language = profile.Language;
            Flags = profile.Flags;
        }

        object ICloneable.Clone() {
            return Clone();
        }

        public ServerProfile Clone() {
            var clone = new ServerProfile();
            clone.CopyFrom(this);
            return clone;
        }
    }
}