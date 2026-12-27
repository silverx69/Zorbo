using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Zorbo.Collections
{
    public sealed class ObservableStack<T> : IEnumerable<T>, IObservableCollection
    {
        Comparison<T> comparison;
        readonly ObservableList<T> list;
        
        public int Count {
            get { return list.Count; }
        }

        public Lock SyncRoot { get { return list.SyncRoot; } }


        bool ICollection.IsSynchronized { get { return true; } }

        object ICollection.SyncRoot { get { return this; } }


        public ObservableStack() : this(true) { }

        public ObservableStack(bool useSnapshotEnumerator) {
            list = [with(useSnapshotEnumerator)];
        }


        public T Pop() {
            lock (list.SyncRoot) {
                T ret = list[0];
                list.RemoveAt(0);

                return ret;
            }
        }

        public void Push(T item) {
            lock (list.SyncRoot) {
                list.Add(item);

                if (comparison == null)
                    list.Sort();
                else
                    list.Sort(comparison);
            }
        }

        public void Clear() {
            lock (list.SyncRoot) list.Clear();
        }

        public void SetSort(Comparison<T> comparison) {
            this.comparison = comparison;
            lock (list.SyncRoot) list.Sort(comparison);
        }

        void ICollection.CopyTo(Array array, int index) {
            ((ICollection)list).CopyTo(array, index);
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator() {
            return list.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() {
            return list.GetEnumerator();
        }

        public event PropertyChangedEventHandler PropertyChanged {
            add { list.PropertyChanged += value; }
            remove { list.PropertyChanged -= value; }
        }

        public event NotifyCollectionChangedEventHandler CollectionChanged {
            add { list.CollectionChanged += value; }
            remove { list.CollectionChanged -= value; }
        }
    }
}
