using System.Net;
using Zorbo.Collections;
using Zorbo.Data;

namespace Zorbo.Tests.Data
{
    public class BinarySerializerTests
    {
        public enum SampleEnum : byte
        {
            Zero = 0,
            First = 1,
            Second = 2
        }

        public class EmptyNested
        {
        }

        public class ChildItem
        {
            public int Id { get; set; }
            public string Label { get; set; }
            public IPAddress Address { get; set; }
            [BinaryIgnore]
            public string Secret { get; set; } = "DefaultSecret";
        }

        public class ComplexPayload
        {
            public bool BoolVal { get; set; }
            public byte ByteVal { get; set; }
            public sbyte SByteVal { get; set; }
            public short Int16Val { get; set; }
            public ushort UInt16Val { get; set; }
            public int Int32Val { get; set; }
            public uint UInt32Val { get; set; }
            public long Int64Val { get; set; }
            public ulong UInt64Val { get; set; }
            public float SingleVal { get; set; }
            public double DoubleVal { get; set; }
            public decimal DecimalVal { get; set; }
            public char CharVal { get; set; }
            public string StringVal { get; set; }
            public string NullStringVal { get; set; }
            public SampleEnum EnumVal { get; set; }
            public Guid GuidVal { get; set; }
            public DateTime DateVal { get; set; }
            public IPAddress IPv4Val { get; set; }
            public IPAddress IPv6Val { get; set; }
            public IPAddress NullIPVal { get; set; }
            public byte[] ByteArray { get; set; }
            public byte[] NullByteArray { get; set; }
            public int[] IntArray { get; set; }
            public List<byte> ByteList { get; set; }
            public List<string> StringList { get; set; }
            public Dictionary<string, int> Scores { get; set; }
            public Memory<byte> MemBytes { get; set; }
            public Memory<byte> EmptyMemBytes { get; set; }
            public ReadOnlyMemory<byte> ReadOnlyMemBytes { get; set; }
            public ChildItem NullChild { get; set; }
            public EmptyNested EmptyChild { get; set; }
            public ChildItem PopulatedChild { get; set; }
            public List<ChildItem> Children { get; set; }
            [BinaryIgnore]
            public string IgnoredProperty { get; set; } = "Untouched";
        }

        public class CustomPoint
        {
            public int X { get; set; }
            public int Y { get; set; }
        }

        public class CustomPointConverter : BinaryConverter<CustomPoint>
        {
            public override CustomPoint Read(ZBinaryReader reader)
                => new() { X = reader.ReadInt32() / 10, Y = reader.ReadInt32() / 10 };

            public override async Task<CustomPoint> ReadAsync(ZBinaryReader reader, CancellationToken cancellationToken = default)
                => new() {
                    X = (await reader.ReadInt32Async(cancellationToken)) / 10,
                    Y = (await reader.ReadInt32Async(cancellationToken)) / 10
                };

            public override void Write(ZBinaryWriter writer, CustomPoint value) {
                writer.Write(value.X * 10);
                writer.Write(value.Y * 10);
            }

            public override async Task WriteAsync(ZBinaryWriter writer, CustomPoint value, CancellationToken cancellationToken = default) {
                await writer.WriteAsync(value.X * 10, cancellationToken);
                await writer.WriteAsync(value.Y * 10, cancellationToken);
            }
        }

        public class ModelWithReadOnlyProperty
        {
            public int Id { get; set; }
            // Computed read-only property without [BinaryIgnore]
            public string ComputedSummary => $"Item-{Id}";
            public string Name { get; set; }
        }

        public class ModelWithSByte
        {
            public sbyte Value { get; set; }
        }

        private class NoDefaultCtorModel
        {
            public int Value { get; set; }
            public NoDefaultCtorModel(int value) { Value = value; }
        }

        private static ComplexPayload CreateSamplePayload(sbyte sbyteValue = 42) => new() {
            BoolVal = true,
            ByteVal = 250,
            SByteVal = sbyteValue,
            Int16Val = -1234,
            UInt16Val = 55000,
            Int32Val = -987654,
            UInt32Val = 3100000000u,
            Int64Val = -12345678901234L,
            UInt64Val = 9876543210987654UL,
            SingleVal = 1.5f,
            DoubleVal = -42.125d,
            DecimalVal = 98765.4321m,
            CharVal = 'Z',
            StringVal = "Hello Zorbo!",
            NullStringVal = null,
            EnumVal = SampleEnum.Second,
            GuidVal = Guid.NewGuid(),
            DateVal = new DateTime(2025, 5, 20, 14, 0, 0, DateTimeKind.Utc),
            IPv4Val = IPAddress.Parse("192.168.1.100"),
            IPv6Val = IPAddress.IPv6Loopback,
            NullIPVal = null,
            ByteArray = [1, 2, 3, 4, 5],
            NullByteArray = null,
            IntArray = [10, 20, 30],
            ByteList = [9, 8, 7],
            StringList = ["one", "two"],
            Scores = new Dictionary<string, int> { ["alice"] = 10, ["bob"] = 20 },
            MemBytes = new byte[] { 0xAA, 0xBB, 0xCC },
            EmptyMemBytes = Memory<byte>.Empty,
            ReadOnlyMemBytes = new byte[] { 0x11, 0x22 },
            NullChild = null,
            EmptyChild = new EmptyNested(),
            PopulatedChild = new ChildItem {
                Id = 7,
                Label = "Primary",
                Address = IPAddress.Loopback,
                Secret = "ChangedSecret"
            },
            Children = [
                new ChildItem { Id = 1, Label = "C1", Address = IPAddress.Loopback, Secret = "S1" },
                new ChildItem { Id = 2, Label = "C2", Address = IPAddress.IPv6Loopback, Secret = "S2" }
            ],
            IgnoredProperty = "ShouldNotSerialize"
        };

        private static void AssertPayloadMatches(ComplexPayload expected, ComplexPayload actual) {
            Assert.NotNull(actual);
            Assert.Equal(expected.BoolVal, actual.BoolVal);
            Assert.Equal(expected.ByteVal, actual.ByteVal);
            Assert.Equal(expected.SByteVal, actual.SByteVal);
            Assert.Equal(expected.Int16Val, actual.Int16Val);
            Assert.Equal(expected.UInt16Val, actual.UInt16Val);
            Assert.Equal(expected.Int32Val, actual.Int32Val);
            Assert.Equal(expected.UInt32Val, actual.UInt32Val);
            Assert.Equal(expected.Int64Val, actual.Int64Val);
            Assert.Equal(expected.UInt64Val, actual.UInt64Val);
            Assert.Equal(expected.SingleVal, actual.SingleVal);
            Assert.Equal(expected.DoubleVal, actual.DoubleVal);
            Assert.Equal(expected.DecimalVal, actual.DecimalVal);
            Assert.Equal(expected.CharVal, actual.CharVal);
            Assert.Equal(expected.StringVal, actual.StringVal);
            Assert.Equal(string.Empty, actual.NullStringVal);
            Assert.Equal(expected.EnumVal, actual.EnumVal);
            Assert.Equal(expected.GuidVal, actual.GuidVal);
            Assert.Equal(expected.DateVal, actual.DateVal.ToUniversalTime());
            Assert.Equal(expected.IPv4Val, actual.IPv4Val);
            Assert.Equal(expected.IPv6Val, actual.IPv6Val);
            Assert.Null(actual.NullIPVal);
            Assert.Equal(expected.ByteArray, actual.ByteArray);
            Assert.Empty(actual.NullByteArray);
            Assert.Equal(expected.IntArray, actual.IntArray);
            Assert.Equal(expected.ByteList, actual.ByteList);
            Assert.Equal(expected.StringList, actual.StringList);
            Assert.Equal(expected.Scores, actual.Scores);
            Assert.Equal(expected.MemBytes.ToArray(), actual.MemBytes.ToArray());
            Assert.True(actual.EmptyMemBytes.IsEmpty);
            Assert.Equal(expected.ReadOnlyMemBytes.ToArray(), actual.ReadOnlyMemBytes.ToArray());
            Assert.Null(actual.NullChild);
            Assert.NotNull(actual.EmptyChild);
            Assert.NotNull(actual.PopulatedChild);
            Assert.Equal(7, actual.PopulatedChild.Id);
            Assert.Equal("Primary", actual.PopulatedChild.Label);
            Assert.Equal(IPAddress.Loopback, actual.PopulatedChild.Address);
            Assert.Equal("DefaultSecret", actual.PopulatedChild.Secret);
            Assert.Equal(2, actual.Children.Count);
            Assert.Equal("C1", actual.Children[0].Label);
            Assert.Equal("C2", actual.Children[1].Label);
            Assert.Equal(IPAddress.IPv6Loopback, actual.Children[1].Address);
            Assert.Equal("DefaultSecret", actual.Children[0].Secret);
            Assert.Equal("Untouched", actual.IgnoredProperty);
        }

        [Fact]
        public void SerializeAndDeserialize_Sync_ComplexPayload_RoundTrips() {
            var expected = CreateSamplePayload(sbyteValue: -55);

            byte[] genericBytes = BinarySerializer.Serialize(expected);
            byte[] objectBytes = BinarySerializer.Serialize((object)expected);
            Assert.Equal(genericBytes, objectBytes);

            var fromGeneric = BinarySerializer.Deserialize<ComplexPayload>(genericBytes);
            AssertPayloadMatches(expected, fromGeneric);

            var fromType = (ComplexPayload)BinarySerializer.Deserialize(objectBytes, typeof(ComplexPayload));
            AssertPayloadMatches(expected, fromType);

            // Offset/count overload
            byte[] padded = new byte[genericBytes.Length + 6];
            Buffer.BlockCopy(genericBytes, 0, padded, 3, genericBytes.Length);
            var fromSlice = BinarySerializer.Deserialize<ComplexPayload>(padded, 3, genericBytes.Length);
            AssertPayloadMatches(expected, fromSlice);
        }

        [Fact]
        public async Task SerializeAsyncAndDeserializeAsync_MatchSyncFormat_AndRoundTrip() {
            var expected = CreateSamplePayload(sbyteValue: 55);

            byte[] syncBytes = BinarySerializer.Serialize(expected);
            byte[] asyncGenericBytes = await BinarySerializer.SerializeAsync(expected);
            byte[] asyncObjectBytes = await BinarySerializer.SerializeAsync((object)expected);

            Assert.Equal(syncBytes, asyncGenericBytes);
            Assert.Equal(syncBytes, asyncObjectBytes);

            var fromAsyncBytes = await BinarySerializer.DeserializeAsync<ComplexPayload>(asyncGenericBytes);
            AssertPayloadMatches(expected, fromAsyncBytes);

            using var ms = new MemoryStream();
            await BinarySerializer.SerializeAsync(ms, expected);
            ms.Position = 0;
            var fromAsyncStream = await BinarySerializer.DeserializeAsync<ComplexPayload>(ms);
            AssertPayloadMatches(expected, fromAsyncStream);

            using var reader = new ZBinaryReader(asyncObjectBytes);
            var fromAsyncType = (ComplexPayload)await BinarySerializer.DeserializeAsync(reader, typeof(ComplexPayload));
            AssertPayloadMatches(expected, fromAsyncType);
        }

        [Fact]
        public async Task CustomBinaryConverter_IsInvokedForBothSyncAndAsync() {
            var converter = new CustomPointConverter();
            var pt = new CustomPoint { X = 3, Y = -7 };

            byte[] syncBytes = BinarySerializer.Serialize(pt, converter);
            Assert.Equal(30, BitConverter.ToInt32(syncBytes, 0));
            Assert.Equal(-70, BitConverter.ToInt32(syncBytes, 4));

            var readSync = BinarySerializer.Deserialize<CustomPoint>(syncBytes, converter);
            Assert.Equal(3, readSync.X);
            Assert.Equal(-7, readSync.Y);

            byte[] asyncBytes = await BinarySerializer.SerializeAsync(pt, converter);
            Assert.Equal(syncBytes, asyncBytes);

            var readAsync = await BinarySerializer.DeserializeAsync<CustomPoint>(asyncBytes, converter);
            Assert.Equal(3, readAsync.X);
            Assert.Equal(-7, readAsync.Y);
        }

        [Fact]
        public async Task ErrorConditions_AndReflectedTypeCache_WorkAsExpected() {
            var rt1 = BinarySerializer.GetReflectedType(typeof(ChildItem));
            var rt2 = BinarySerializer.GetReflectedType(typeof(ChildItem));
            Assert.Same(rt1, rt2);

            Assert.Throws<ArgumentNullException>(() => BinarySerializer.Serialize((object)null));
            Assert.Throws<ArgumentNullException>(() => BinarySerializer.Serialize<ChildItem>(null));
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await BinarySerializer.SerializeAsync((object)null));

            Assert.Throws<InvalidOperationException>(() => BinarySerializer.Serialize((object)new NoDefaultCtorModel(5)));
            Assert.Throws<InvalidOperationException>(() => BinarySerializer.Deserialize([1, 2, 3, 4], typeof(NoDefaultCtorModel)));

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await BinarySerializer.SerializeAsync(CreateSamplePayload(), cts.Token));
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void SerializeAndDeserialize_ObjectWithReadOnlyProperty_ShouldRoundTripWritableProperties() {
            var original = new ModelWithReadOnlyProperty { Id = 42, Name = "Zorbo" };

            byte[] bytes = BinarySerializer.Serialize(original);
            var deserialized = BinarySerializer.Deserialize<ModelWithReadOnlyProperty>(bytes);

            Assert.Equal(42, deserialized.Id);
            Assert.Equal("Zorbo", deserialized.Name);
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public async Task SerializeAsyncAndDeserializeAsync_NegativeSByteProperty_ShouldRoundTrip() {
            var original = new ModelWithSByte { Value = -42 };

            byte[] bytes = await BinarySerializer.SerializeAsync(original);
            var deserialized = await BinarySerializer.DeserializeAsync<ModelWithSByte>(bytes);

            Assert.Equal((sbyte)-42, deserialized.Value);
        }

        public class ModelWithObservableList
        {
            public ObservableList<int> Values { get; set; } = [];
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void SerializeAndDeserialize_ObservableListProperty_ShouldRoundTrip() {
            var original = new ModelWithObservableList { Values = [10, 20, 30] };

            byte[] bytes = BinarySerializer.Serialize(original);
            var deserialized = BinarySerializer.Deserialize<ModelWithObservableList>(bytes);

            Assert.Equal([10, 20, 30], deserialized.Values.ToArray());
        }

        [Fact]
        public async Task TopLevelPrimitivesCollectionsAndMemory_RoundTripSyncAndAsync() {
            // Top-level primitives & default converter types
            Assert.Equal(123456, BinarySerializer.Deserialize<int>(BinarySerializer.Serialize(123456)));
            Assert.Equal("Zorbo", (string)BinarySerializer.Deserialize(BinarySerializer.Serialize((object)"Zorbo"), typeof(string)));

            Guid g = Guid.NewGuid();
            Assert.Equal(g, BinarySerializer.Deserialize<Guid>(BinarySerializer.Serialize(g)));
            Assert.Equal(g, await BinarySerializer.DeserializeAsync<Guid>(await BinarySerializer.SerializeAsync(g)));

            // Top-level Dictionary, List, Array, Memory<byte>, ReadOnlyMemory<byte>
            var dict = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2, ["three"] = 3 };
            Assert.Equal(dict, BinarySerializer.Deserialize<Dictionary<string, int>>(BinarySerializer.Serialize(dict)));
            Assert.Equal(dict, await BinarySerializer.DeserializeAsync<Dictionary<string, int>>(await BinarySerializer.SerializeAsync(dict)));

            var list = new List<string> { "alpha", "beta", "gamma" };
            Assert.Equal(list, BinarySerializer.Deserialize<List<string>>(BinarySerializer.Serialize(list)));
            Assert.Equal(list, await BinarySerializer.DeserializeAsync<List<string>>(await BinarySerializer.SerializeAsync(list)));

            int[] arr = [10, -20, 30, -40];
            Assert.Equal(arr, (int[])BinarySerializer.Deserialize(BinarySerializer.Serialize((object)arr), typeof(int[])));

            Memory<byte> mem = new byte[] { 5, 6, 7, 8 };
            Assert.Equal(mem.ToArray(), BinarySerializer.Deserialize<Memory<byte>>(BinarySerializer.Serialize(mem)).ToArray());

            ReadOnlyMemory<byte> roMem = new byte[] { 9, 10, 11 };
            Assert.Equal(roMem.ToArray(), BinarySerializer.Deserialize<ReadOnlyMemory<byte>>(BinarySerializer.Serialize(roMem)).ToArray());

            // Empty collections
            Assert.Empty(BinarySerializer.Deserialize<List<int>>(BinarySerializer.Serialize(new List<int>())));
            Assert.Empty(BinarySerializer.Deserialize<Dictionary<int, string>>(BinarySerializer.Serialize(new Dictionary<int, string>())));
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void SerializeAndDeserialize_TopLevelEnum_ShouldPreserveEnumValue() {
            byte[] bytes = BinarySerializer.Serialize(SampleEnum.Second);
            SampleEnum result = BinarySerializer.Deserialize<SampleEnum>(bytes);

            Assert.Equal(SampleEnum.Second, result);
        }
    }
}
