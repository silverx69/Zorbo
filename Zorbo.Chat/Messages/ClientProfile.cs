using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Zorbo.Data;
using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    [ChatMessage(MessageId.CLIENT_LOGIN)]
    public class ClientProfile : Observable, IClientProfile, ICloneable
    {
        Guid guid = Guid.Empty;

        string name = "ZorboUser";
        string status = string.Empty;
        string region = string.Empty;

        byte age = 0;

        Country country = Country.Unknown;
        SupportFlags flags = SupportFlags.ALL;

        [GuidNotEmpty]
        public Guid Guid {
            get { return guid; }
            set { SetProperty(ref guid, value); }
        }
        
        [StringLength(128, MinimumLength = 2)]
        public string Username {
            get { return name; }
            set { SetProperty(ref name, value?.Trim()); }
        }

        public byte Age {
            get { return age; }
            set { SetProperty(ref age, value); }
        }

        public Country Country {
            get { return country; }
            set { SetProperty(ref country, value); }
        }

        [StringLength(64)]
        public string Region {
            get { return region; }
            set { SetProperty(ref region, value?.Trim()); }
        }

        [StringLength(1024)]
        public string Status {
            get { return status; }
            set { SetProperty(ref status, value?.Trim()); }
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


        public ClientProfile() { }

        public ClientProfile(IClientProfile profile) => CopyFrom(profile);


        public void CopyFrom(IClientProfile profile) {
            Guid = profile.Guid;
            Username = profile.Username;
            Age = profile.Age;
            Country = profile.Country;
            Region = profile.Region;
            Status = profile.Status;
            Flags = profile.Flags;
        }

        object ICloneable.Clone() {
            return Clone();
        }

        public ClientProfile Clone() {
            var clone = new ClientProfile();
            clone.CopyFrom(this);
            return clone;
        }
    }
}