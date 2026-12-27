using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Zorbo
{
    public interface IObservable : INotifyPropertyChanged
    {
    }

    public interface IAsyncObservable : IObservable 
    {
        public event AsyncPropertyChangedEventHandler PropertyChangedAsync;
    }

    public interface IObservableCollection : IObservable, ICollection, INotifyCollectionChanged
    {
    }

    public interface IObservableCollection<T> : ICollection<T>, IObservableCollection
    {
    }

    public interface IObservableList<T> : IList<T>, IObservableCollection<T>, IList
    {
        bool UseSnapshotEnumerator { get; }

        int IndexOf(Predicate<T> match);

        bool Remove(Predicate<T> search);
        int RemoveAll(Predicate<T> search);

        bool Contains(Predicate<T> match);

        void Sort();
        void Sort(Comparison<T> comparison);

        IEnumerator<T> GetEnumerator(bool snapshot);
    }

    public interface IReadOnlyObservableCollection<T> : IReadOnlyCollection<T>, IObservableCollection
    {
    }

    public interface IReadOnlyObservableList<T> : IReadOnlyList<T>, IReadOnlyObservableCollection<T>
    {
        T Find(Predicate<T> match);

        int IndexOf(T item);
        int IndexOf(Predicate<T> match);

        bool Contains(T item);
        bool Contains(Predicate<T> match);

        T[] ToArray();

        void CopyTo(T[] array, int arrayIndex);
        void CopyTo(int index, T[] array, int arrayIndex, int count);

        void Sort();
        void Sort(Comparison<T> comparison);
    }
}