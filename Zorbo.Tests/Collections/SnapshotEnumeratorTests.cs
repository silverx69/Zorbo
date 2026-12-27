using System.Collections;
using Zorbo.Collections;

namespace Zorbo.Tests.Collections
{
    public class SnapshotEnumeratorTests
    {
        [Fact]
        public void MoveNext_IteratesSnapshot_UnaffectedBySourceMutation() {
            var source = new List<int> { 10, 20, 30 };
            using var enumerator = new SnapshotEnumerator<int>(source);

            source.Add(40);
            source.RemoveAt(0);

            var visited = new List<int>();
            while (enumerator.MoveNext()) {
                visited.Add(enumerator.Current);
                Assert.Equal(enumerator.Current, ((IEnumerator)enumerator).Current);
            }

            Assert.Equal([10, 20, 30], visited);
        }

        [Fact]
        public void Reset_RestartsEnumerationFromBeginning() {
            using var enumerator = new SnapshotEnumerator<string>(["a", "b"]);

            Assert.True(enumerator.MoveNext());
            Assert.Equal("a", enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal("b", enumerator.Current);
            Assert.False(enumerator.MoveNext());

            enumerator.Reset();
            Assert.True(enumerator.MoveNext());
            Assert.Equal("a", enumerator.Current);
        }

        [Fact]
        public void SetCustomRule_FiltersYieldedItems_AndCanBeCleared() {
            using var enumerator = new SnapshotEnumerator<int>([1, 2, 3, 4, 5, 6]);
            enumerator.SetCustomRule(x => x % 2 == 0);

            var evens = new List<int>();
            while (enumerator.MoveNext())
                evens.Add(enumerator.Current);

            Assert.Equal([2, 4, 6], evens);

            enumerator.Reset();
            enumerator.SetCustomRule(null);

            var all = new List<int>();
            while (enumerator.MoveNext())
                all.Add(enumerator.Current);

            Assert.Equal([1, 2, 3, 4, 5, 6], all);
        }

        [Fact]
        public void EmptySequence_MoveNextReturnsFalse() {
            using var enumerator = new SnapshotEnumerator<int>([]);
            Assert.False(enumerator.MoveNext());

            enumerator.Reset();
            enumerator.SetCustomRule(_ => true);
            Assert.False(enumerator.MoveNext());
        }
    }
}
