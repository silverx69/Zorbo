using System.Collections;
using System.Collections.Specialized;
using Zorbo.Collections;

namespace Zorbo.Tests.Collections
{
    public class ReadOnlyObservableListTests
    {
        [Fact]
        public void Constructor_NullInnerList_ThrowsArgumentNullException() {
            Assert.Throws<ArgumentNullException>(() => new ReadOnlyObservableList<int>((ObservableList<int>)null));
        }

        [Fact]
        public void Constructor_WithEnumerable_CopiesItemsAndSupportsReadAndSort() {
            var ro = new ReadOnlyObservableList<int>([30, 10, 20]);

            Assert.Equal(3, ro.Count);
            Assert.Equal(30, ro[0]);
            Assert.True(ro.SyncRoot is not null);
            Assert.True(((ICollection)ro).IsSynchronized);
            Assert.NotNull(((ICollection)ro).SyncRoot);

            ro.Sort();
            Assert.Equal([10, 20, 30], ro.ToArray());

            ro.Sort((a, b) => b.CompareTo(a));
            Assert.Equal([30, 20, 10], ro.ToArray());

            int[] copy = new int[4];
            ro.CopyTo(copy, 1);
            Assert.Equal([0, 30, 20, 10], copy);

            var nonGeneric = new List<int>();
            foreach (object x in (IEnumerable)ro)
                nonGeneric.Add((int)x);
            Assert.Equal([30, 20, 10], nonGeneric);
        }

        [Fact]
        public void Wrapper_ReflectsInnerListChanges_AndForwardsEventsAndUnsubscription() {
            var inner = new ObservableList<string>(["init"]);
            var ro = new ReadOnlyObservableList<string>(inner);

            Assert.True(ro.SyncRoot == inner.SyncRoot);

            var actions = new List<NotifyCollectionChangedAction>();
            var props = new List<string>();
            NotifyCollectionChangedEventHandler handler = (_, e) => actions.Add(e.Action);

            ro.CollectionChanged += handler;
            ro.PropertyChanged += (_, e) => props.Add(e.PropertyName);

            inner.Add("second");
            inner[0] = "FIRST";
            inner.RemoveAt(1);

            Assert.Single(ro);
            Assert.Equal("FIRST", ro[0]);
            Assert.Equal(
                [NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Remove],
                actions);
            Assert.Equal(["Count", "Count", "Count"], props);

            ro.CollectionChanged -= handler;
            inner.Clear();
            Assert.Empty(ro);
            Assert.Equal(3, actions.Count); // handler was unsubscribed
            Assert.Equal(4, props.Count);
        }
    }
}
