using System.Collections;
using System.Collections.Specialized;
using Zorbo.Collections;

namespace Zorbo.Tests.Collections
{
    public class ObservableListTests
    {
        [Fact]
        public void Constructors_InitializeExpectedState() {
            var empty = new ObservableList<int>();
            Assert.Empty(empty);
            Assert.False(empty.IsReadOnly);
            Assert.True(empty.SyncRoot is not null);

            var withCapacity = new ObservableList<int>(32);
            Assert.Empty(withCapacity);

            var fromItems = new ObservableList<string>(["x", "y", "z"]);
            Assert.Equal(3, fromItems.Count);
            Assert.Equal(["x", "y", "z"], fromItems.ToArray());
        }

        [Fact]
        public void Add_AddIfUnique_AddRange_Insert_InsertRange_UpdateItemsAndRaiseNotifications() {
            var list = new ObservableList<string>();
            var events = new List<NotifyCollectionChangedEventArgs>();
            int countNotifications = 0;

            list.CollectionChanged += (_, e) => events.Add(e);
            list.PropertyChanged += (_, e) => {
                if (e.PropertyName == nameof(list.Count))
                    countNotifications++;
            };

            list.Add("b");
            Assert.True(list.AddIfUnique("d"));
            Assert.False(list.AddIfUnique("b")); // duplicate -> no event
            list.Insert(0, "a");
            list.InsertRange(2, ["c1", "c2"]);
            list.AddRange(["e", "f"]);

            Assert.Equal(["a", "b", "c1", "c2", "d", "e", "f"], list.ToArray());
            Assert.Equal(5, events.Count);
            Assert.Equal(5, countNotifications);
            Assert.All(events, e => Assert.Equal(NotifyCollectionChangedAction.Add, e.Action));
            Assert.Equal(2, events[3].NewStartingIndex);
            Assert.Equal(new[] { "c1", "c2" }, events[3].NewItems.Cast<string>());
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void AddIfUnique_WhenListContainsNull_ShouldNotThrowNullReferenceException() {
            var list = new ObservableList<string>([null, "alpha"]);

            bool addedNew = list.AddIfUnique("beta");
            bool addedDuplicateNull = list.AddIfUnique(null);

            Assert.True(addedNew);
            Assert.False(addedDuplicateNull);
            Assert.Equal([null, "alpha", "beta"], list.ToArray());
        }

        [Fact]
        public void Indexer_Set_ReplacesItemAndRaisesReplaceNotification() {
            var list = new ObservableList<string>(["one", "two", "three"]);
            NotifyCollectionChangedEventArgs captured = null;
            list.CollectionChanged += (_, e) => captured = e;

            list[1] = "TWO";

            Assert.Equal("TWO", list[1]);
            Assert.NotNull(captured);
            Assert.Equal(NotifyCollectionChangedAction.Replace, captured.Action);
            Assert.Equal(1, captured.NewStartingIndex);
            Assert.Equal("TWO", Assert.Single(captured.NewItems.Cast<string>()));
            Assert.Equal("two", Assert.Single(captured.OldItems.Cast<string>()));
        }

        [Fact]
        public void Find_IndexOf_Contains_WorkCorrectly() {
            var list = new ObservableList<int>([10, 25, 30, 25]);

            Assert.Equal(25, list.Find(x => x > 20));
            Assert.Equal(0, list.Find(x => x > 999));
            Assert.Equal(1, list.IndexOf(25));
            Assert.Equal(-1, list.IndexOf(99));
            Assert.Contains(30, list);
            Assert.DoesNotContain(99, list);
        }

        [Fact]
        public void Remove_RemovePredicate_RemoveAt_RemoveRange_RemoveAll_Clear_WorkCorrectly() {
            var list = new ObservableList<int>([1, 2, 3, 2, 4, 5, 6, 7, 8]);
            var events = new List<NotifyCollectionChangedEventArgs>();
            list.CollectionChanged += (_, e) => events.Add(e);

            // Remove(T) removes first matching occurrence
            Assert.True(list.Remove(2));
            Assert.False(list.Remove(999));
            Assert.Equal([1, 3, 2, 4, 5, 6, 7, 8], list.ToArray());
            Assert.Equal(1, events[0].OldStartingIndex);

            // Remove(Predicate<T>) removes first matching occurrence
            Assert.True(list.Remove(x => x % 2 == 0)); // removes 2
            Assert.False(list.Remove(x => x > 100));
            Assert.Equal([1, 3, 4, 5, 6, 7, 8], list.ToArray());

            // RemoveAt
            list.RemoveAt(0); // removes 1
            Assert.Equal([3, 4, 5, 6, 7, 8], list.ToArray());

            // RemoveRange
            list.RemoveRange(1, 2); // removes 4, 5
            Assert.Equal([3, 6, 7, 8], list.ToArray());
            Assert.Equal(new[] { 4, 5 }, events[3].OldItems.Cast<int>());
            Assert.Equal(1, events[3].OldStartingIndex);

            // RemoveAll
            int removed = list.RemoveAll(x => x >= 6); // removes 6, 7, 8
            Assert.Equal(3, removed);
            Assert.Equal([3], list.ToArray());

            // Clear on non-empty raises Reset; Clear on empty does not raise again
            int beforeClear = events.Count;
            list.Clear();
            Assert.Empty(list);
            Assert.Equal(NotifyCollectionChangedAction.Reset, events[beforeClear].Action);

            int afterFirstClear = events.Count;
            list.Clear();
            Assert.Equal(afterFirstClear, events.Count);
        }

        [Fact]
        public void CopyTo_And_Sort_Overloads_WorkCorrectly() {
            var list = new ObservableList<int>([40, 10, 30, 20]);

            int[] arr1 = new int[6];
            list.CopyTo(arr1, 1);
            Assert.Equal([0, 40, 10, 30, 20, 0], arr1);

            int[] arr2 = new int[4];
            list.CopyTo(1, arr2, 1, 2);
            Assert.Equal([0, 10, 30, 0], arr2);

            Array nonGeneric = new int[5];
            list.CopyTo(nonGeneric, 1);
            Assert.Equal(new[] { 0, 40, 10, 30, 20 }, (int[])nonGeneric);

            list.Sort();
            Assert.Equal([10, 20, 30, 40], list.ToArray());

            list.Sort((a, b) => b.CompareTo(a));
            Assert.Equal([40, 30, 20, 10], list.ToArray());
        }

        [Fact]
        public void SnapshotEnumerator_AllowsModificationDuringForeach_WhileNonSnapshotThrows() {
            var snapList = new ObservableList<int>([1, 2, 3], useSnapshotEnumerator: true);
            var seen = new List<int>();
            foreach (int item in snapList) {
                seen.Add(item);
                if (item == 2)
                    snapList.Add(4);
            }
            Assert.Equal([1, 2, 3], seen);
            Assert.Equal([1, 2, 3, 4], snapList.ToArray());

            // Non-generic IEnumerable also returns SnapshotEnumerator when enabled
            var nonGenericSeen = new List<int>();
            foreach (object obj in (IEnumerable)snapList) {
                nonGenericSeen.Add((int)obj);
                if ((int)obj == 1)
                    snapList.Add(5);
            }
            Assert.Equal([1, 2, 3, 4], nonGenericSeen);

            // Standard enumerator throws InvalidOperationException on mutation during iteration
            var liveList = new ObservableList<int>([1, 2, 3], useSnapshotEnumerator: false);
            Assert.Throws<InvalidOperationException>(() => {
                foreach (int item in liveList) {
                    if (item == 1)
                        liveList.Add(99);
                }
            });
        }

        [Fact]
        public void NonGenericIListAndICollectionMembers_WorkCorrectly() {
            IList ilist = new ObservableList<string>(["a", "b"]);

            Assert.False(ilist.IsFixedSize);
            Assert.False(ilist.IsReadOnly);
            Assert.True(ilist.IsSynchronized);
            Assert.Same(ilist, ilist.SyncRoot);

            Assert.True(ilist.Contains("a"));
            Assert.False(ilist.Contains(12345));
            Assert.Equal(1, ilist.IndexOf("b"));
            Assert.Equal(-1, ilist.IndexOf(12345));

            ilist[0] = "A";
            ilist[0] = 12345; // wrong type ignored
            Assert.Equal("A", ilist[0]);

            ilist.Insert(1, "mid");
            ilist.Insert(1, 999); // wrong type ignored
            Assert.Equal(3, ilist.Count);

            ilist.Remove("mid");
            ilist.Remove(999); // wrong type ignored
            Assert.Equal(2, ilist.Count);
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public void IList_Add_ShouldReturnZeroBasedIndexOfInsertedItem() {
            IList ilist = new ObservableList<string>();

            int firstIndex = ilist.Add("first");
            int secondIndex = ilist.Add("second");

            Assert.Equal(0, firstIndex);
            Assert.Equal(1, secondIndex);
        }
    }
}
