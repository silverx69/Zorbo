using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Zorbo.Collections;

namespace Zorbo.Tests.Collections
{
    public class ObservableStackTests
    {
        [Fact]
        public void PushAndPop_DefaultSort_OrdersItemsAscendingAndYieldsSmallestFirst() {
            // ObservableStack is used as a sorted min-stack (e.g. ChatServer's ushort ID pool)
            var stack = new ObservableStack<ushort>();

            stack.Push(5);
            stack.Push(1);
            stack.Push(3);
            stack.Push(2);

            Assert.Equal(4, stack.Count);
            Assert.Equal(new ushort[] { 1, 2, 3, 5 }, stack.ToArray());

            Assert.Equal((ushort)1, stack.Pop());
            Assert.Equal((ushort)2, stack.Pop());
            Assert.Equal((ushort)3, stack.Pop());
            Assert.Equal((ushort)5, stack.Pop());
            Assert.Empty(stack);
        }

        [Fact]
        public void Pop_WhenEmpty_ThrowsArgumentOutOfRangeException() {
            var stack = new ObservableStack<int>();
            Assert.Throws<ArgumentOutOfRangeException>(() => stack.Pop());
        }

        [Fact]
        public void SetSort_ReordersExistingElements_AndAppliesToSubsequentPushes() {
            var stack = new ObservableStack<int>();
            stack.Push(10);
            stack.Push(30);
            stack.Push(20);

            // Switch to descending comparison
            stack.SetSort((a, b) => b.CompareTo(a));
            Assert.Equal([30, 20, 10], stack.ToArray());

            stack.Push(25);
            Assert.Equal(30, stack.Pop());
            Assert.Equal(25, stack.Pop());
            Assert.Equal(20, stack.Pop());
            Assert.Equal(10, stack.Pop());
        }

        [Fact]
        public void Clear_Events_AndICollectionMembers_WorkCorrectly() {
            var stack = new ObservableStack<int>();
            var actions = new List<NotifyCollectionChangedAction>();
            var props = new List<string>();

            NotifyCollectionChangedEventHandler colHandler = (_, e) => actions.Add(e.Action);
            PropertyChangedEventHandler propHandler = (_, e) => props.Add(e.PropertyName);

            stack.CollectionChanged += colHandler;
            stack.PropertyChanged += propHandler;

            stack.Push(7);
            stack.Push(3);

            ICollection col = stack;
            Assert.True(col.IsSynchronized);
            Assert.Same(stack, col.SyncRoot);
            Assert.True(stack.SyncRoot is not null);

            int[] arr = new int[3];
            col.CopyTo(arr, 1);
            Assert.Equal([0, 3, 7], arr);

            var enumerated = new List<int>();
            foreach (object item in (IEnumerable)stack)
                enumerated.Add((int)item);
            Assert.Equal([3, 7], enumerated);

            Assert.Equal(3, stack.Pop());
            stack.Clear();
            Assert.Empty(stack);

            Assert.Equal(
                [NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Reset],
                actions);
            Assert.Equal(4, props.Count);

            stack.CollectionChanged -= colHandler;
            stack.PropertyChanged -= propHandler;
            stack.Push(99);
            Assert.Equal(4, actions.Count);
            Assert.Equal(4, props.Count);
        }
    }
}
