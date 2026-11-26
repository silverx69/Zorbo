using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zorbo
{
    public abstract class Observable : IObservable
    {
        /// <summary>
        /// Sets a property by comparing its backing <paramref name="field"/> with the new <paramref name="value"/>. 
        /// If the <paramref name="field"/> changed, the PropertyChanged event will be raised using <paramref name="propertyName"/>.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="field">A reference to the field being modified.</param>
        /// <param name="value">The new value of the field.</param>
        /// <param name="propertyName">The name of the property being changed. Uses CallerMemberName if not supplied.</param>
        /// <returns></returns>
        protected virtual bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null) {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;
            field = value;
            if (!string.IsNullOrEmpty(propertyName))
                OnPropertyChanged(propertyName);
            return true;
        }

        /// <summary>
        /// Raises the PropertyChanged event using the CallerMemberName.
        /// </summary>
        /// <param name="propertyName">The name of the property that changed. Uses CallerMemberName if not supplied.</param>
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null) {
            OnPropertyChanged(new PropertyChangedEventArgs(propertyName));
        }

        protected virtual void OnPropertyChanged(PropertyChangedEventArgs e) {
            PropertyChanged?.Invoke(this, e);
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public abstract class AsyncObservable : Observable, IAsyncObservable
    {
        protected override async void OnPropertyChanged(PropertyChangedEventArgs e) {
            base.OnPropertyChanged(e);
            await Task.Run(() => PropertyChangedAsync?.Invoke(this, e) ?? Task.CompletedTask);
        }

        public event AsyncPropertyChangedEventHandler PropertyChangedAsync;
    }

    public delegate Task AsyncPropertyChangedEventHandler(object sender, PropertyChangedEventArgs e);
}