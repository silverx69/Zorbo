using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Zorbo.Collections
{
    public class ReadOnlyObservableList<T> : Observable, IReadOnlyObservableList<T>
    {
        public int Count => InnerList.Count;


        public T this[int index] => InnerList[index];

        public Lock SyncRoot => InnerList.SyncRoot;


        object ICollection.SyncRoot => ((ICollection)InnerList).SyncRoot;

        bool ICollection.IsSynchronized => ((ICollection)InnerList).IsSynchronized;


        protected ObservableList<T> InnerList {
            get;
            private set;
        }

        protected ReadOnlyObservableList() {
            InnerList = [];
        }

        public ReadOnlyObservableList(IEnumerable<T> collection) {
            InnerList = new ObservableList<T>(collection);
            InnerList.PropertyChanged += InnerList_PropertyChanged;
        }

        public ReadOnlyObservableList(ObservableList<T> innerList) {
            InnerList = innerList ?? throw new ArgumentNullException(nameof(innerList));
            InnerList.PropertyChanged += InnerList_PropertyChanged;
        }

        public T Find(Predicate<T> match) {
            return InnerList.Find(match);
        }

        public virtual int IndexOf(T item) {
            return InnerList.IndexOf(item);
        }

        public virtual int IndexOf(Predicate<T> match) {
            return InnerList.IndexOf(match);
        }

        public virtual bool Contains(T item) {
            return InnerList.Contains(item);
        }

        public virtual bool Contains(Predicate<T> match) {
            return InnerList.Contains(match);
        }

        private void InnerList_PropertyChanged(object sender, PropertyChangedEventArgs e) {
            OnPropertyChanged(e.PropertyName);
        }

        public virtual T[] ToArray() {
            return [.. InnerList];
        }

        public virtual void CopyTo(T[] array, int arrayIndex) {
            InnerList.CopyTo(array, arrayIndex);
        }

        public virtual void CopyTo(int index, T[] array, int arrayIndex, int count) {
            InnerList.CopyTo(index, array, arrayIndex, count);
        }

        public void CopyTo(Array array, int index) {
            InnerList.CopyTo(array, index);
        }

        public void Sort() {
            InnerList.Sort();
        }

        public void Sort(Comparison<T> comparison) {
            InnerList.Sort(comparison);
        }

        public IEnumerator<T> GetEnumerator() {
            return InnerList.GetEnumerator(true);
        }

        IEnumerator IEnumerable.GetEnumerator() {
            return InnerList.GetEnumerator(true);
        }

        public event NotifyCollectionChangedEventHandler CollectionChanged {
            add { InnerList.CollectionChanged += value; }
            remove { InnerList.CollectionChanged -= value; }
        }
    }
}
