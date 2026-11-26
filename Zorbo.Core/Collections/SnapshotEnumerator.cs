namespace Zorbo.Collections
{
    public sealed class SnapshotEnumerator<T> : IEnumerator<T>
    {
        int index = -1;

        List<T> sub;
        Predicate<T> rule;

        public T Current {
            get { return sub[index]; }
        }

        object System.Collections.IEnumerator.Current {
            get { return (object)Current; }
        }

        public SnapshotEnumerator(IEnumerable<T> @enum) {
            sub = [.. @enum];
        }

        /// <summary>
        /// Sets a custom rule that yields the enumerator when <paramref name="selector"/> returns true.
        /// </summary>
        /// <param name="selector">The predicate used to invoke the custom rule.</param>
        public void SetCustomRule(Predicate<T> selector) {
            this.rule = selector;
        }

        public bool MoveNext() {
            if (rule is not null) {
                while (++index < sub.Count)
                    if (rule(sub[index])) return true;

                return false;
            }
            else {
                if (++index >= sub.Count)
                    return false;

                return true;
            }
        }

        public void Reset() {
            index = -1;
        }

        public void Dispose() {
            rule = null;
            sub.Clear();
            sub = null;
        }
    }
}
