using Zorbo.Chat;
using Zorbo.Chat.Messages;

namespace Zorbo.UI.Client.Shared.Services
{
    public class ZorboUser : ClientProfile
    {
        bool isSelf = false;
        bool isWriting = false;

        DateTime writeTime = DateTime.MinValue;

        public bool IsSelf {
            get { return isSelf; }
            set { SetProperty(ref isSelf, value); }
        }

        public bool IsWriting {
            get { return isWriting; }
            set { SetProperty(ref isWriting, value); }
        }

        public DateTime WriteTime {
            get { return writeTime; }
            set { SetProperty(ref writeTime, value); }
        }

        public ZorboUser() { }

        public ZorboUser(IClientProfile profile) 
            : base(profile) { }

        public ZorboUser(IClientProfile profile, bool isSelf) 
            : base(profile) {
            this.isSelf = isSelf;
        }
    }
}