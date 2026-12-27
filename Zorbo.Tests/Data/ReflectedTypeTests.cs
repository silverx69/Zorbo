using Zorbo.Collections;
using Zorbo.Data;
using Zorbo.Net.Messages;

namespace Zorbo.Tests.Data
{
    public class ReflectedTypeTests
    {
        [Message(42424)]
        private class AnnotatedModel
        {
            public int First { get; set; }
            [BinaryIgnore]
            public string Ignored { get; set; }
            public string Second { get; set; }
            public double Third { get; set; }
        }

        private static class StaticClass { }
        private class NoParameterlessCtor { public NoParameterlessCtor(string s) { _ = s; } }

        [Fact]
        public void ReflectedType_PreservesPropertyDeclarationOrder_ExcludesBinaryIgnore_AndFindsAttributes() {
            var rt = new ReflectedType(typeof(AnnotatedModel));

            Assert.Equal(typeof(AnnotatedModel), rt.Type);
            Assert.True(rt.IsConstructable);
            Assert.False(rt.IsArray);
            Assert.False(rt.IsList);
            Assert.False(rt.IsDictionary);
            Assert.False(rt.IsGeneric);
            Assert.False(rt.IsMemory);
            Assert.False(rt.IsReadOnlyMemory);
            Assert.Null(rt.ElementType);
            Assert.Empty(rt.GenericArguments);

            Assert.Equal(["First", "Second", "Third"], rt.Properties.Select(p => p.Name).ToArray());

            var msgAttr = rt.GetAttribute<MessageAttribute>();
            Assert.NotNull(msgAttr);
            Assert.Equal((ushort)42424, msgAttr.Id);
            Assert.Null(rt.GetAttribute<ObsoleteAttribute>());
        }

        [Fact]
        public void ReflectedType_ClassifiesArraysListsDictionariesMemoryAndNonConstructableTypes() {
            var arrayRt = new ReflectedType(typeof(string[]));
            Assert.True(arrayRt.IsArray);
            Assert.Equal(typeof(string), arrayRt.ElementType);
            Assert.False(arrayRt.IsConstructable);

            var listRt = new ReflectedType(typeof(List<int>));
            Assert.True(listRt.IsList);
            Assert.True(listRt.IsGeneric);
            Assert.True(listRt.IsConstructable);
            Assert.Equal([typeof(int)], listRt.GenericArguments);

            var obsListRt = new ReflectedType(typeof(ObservableList<string>));
            Assert.True(obsListRt.IsList);
            Assert.True(obsListRt.IsGeneric);
            Assert.True(obsListRt.IsConstructable);
            Assert.Equal([typeof(string)], obsListRt.GenericArguments);

            var dictRt = new ReflectedType(typeof(Dictionary<string, int>));
            Assert.True(dictRt.IsDictionary);
            Assert.True(dictRt.IsGeneric);
            Assert.True(dictRt.IsConstructable);
            Assert.Equal([typeof(string), typeof(int)], dictRt.GenericArguments);

            var memRt = new ReflectedType(typeof(Memory<byte>));
            Assert.True(memRt.IsMemory);
            Assert.False(memRt.IsReadOnlyMemory);

            var roMemRt = new ReflectedType(typeof(ReadOnlyMemory<byte>));
            Assert.True(roMemRt.IsReadOnlyMemory);
            Assert.False(roMemRt.IsMemory);

            var intMemRt = new ReflectedType(typeof(Memory<int>));
            Assert.False(intMemRt.IsMemory);
            Assert.False(intMemRt.IsReadOnlyMemory);

            Assert.False(new ReflectedType(typeof(StaticClass)).IsConstructable);
            Assert.False(new ReflectedType(typeof(NoParameterlessCtor)).IsConstructable);
        }
    }
}
