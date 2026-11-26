using System.ComponentModel.DataAnnotations;

namespace Zorbo.Data.Annotations
{
    public sealed class GuidNotEmptyAttribute : ValidationAttribute
    {
        public override bool IsValid(object value) {
            if (value is Guid guid)
                return guid != Guid.Empty;
            return false;
        }
    }
}