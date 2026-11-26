using System.Collections;
using System.Reflection;

namespace Zorbo.Data
{
    public sealed class ReflectedType
    {
        public Type Type { get; }

        public Type ElementType { get; }

        public bool IsConstructable { get; }

        public bool IsArray { get; }

        public bool IsList { get; }

        public bool IsDictionary { get; }

        public bool IsGeneric { get; }

        public bool IsMemory { get; }

        public bool IsReadOnlyMemory { get; }

        public object[] Attributes { get; } = [];

        public Type[] GenericArguments { get; } = [];

        public PropertyInfo[] Properties { get; } = [];

        static readonly Type IListType = typeof(IList);
        static readonly Type IDictionaryType = typeof(IDictionary);
        static readonly Type BinaryIgnoreType = typeof(BinaryIgnoreAttribute);

        // only going to support <byte> for now
        static readonly Type MemoryType = typeof(Memory<byte>);
        static readonly Type ReadOnlyMemoryType = typeof(ReadOnlyMemory<byte>);

        public ReflectedType(Type type) {
            Type = type;
            Attributes = type.GetCustomAttributes(false);

            IsConstructable = !type.IsStatic() && type.HasDefaultConstructor();
            IsArray = type.IsArray && type.HasElementType;
            IsGeneric = type.IsConstructedGenericType;

            IsList = IListType.IsAssignableFrom(type);
            IsDictionary = IDictionaryType.IsAssignableFrom(type);
            
            if (IsArray)
                ElementType = type.GetElementType();

            if (IsGeneric) {
                GenericArguments = type.GetGenericArguments();
                if (GenericArguments.Length == 1) {
                    IsMemory = MemoryType.IsAssignableFrom(type);
                    IsReadOnlyMemory = ReadOnlyMemoryType.IsAssignableFrom(type);
                }
            }

            // attempt to keep properties in declaration order since reflection does not guarantee order across different environments and platforms
            Properties = type.GetProperties()
                .OrderBy(s => s.MetadataToken)
                .Where(s => s.GetCustomAttributes(BinaryIgnoreType, true).Length == 0)
                .ToArray();
        }

        public T GetAttribute<T>() where T : Attribute {
            return (T)Attributes.FirstOrDefault(s => s is T);
        }
    }
}
