namespace Zorbo.Tests.Core
{
    public class ObservableTests
    {
        private sealed class SampleObservable : Observable
        {
            private string name;
            private int count;

            public string Name {
                get => name;
                set => SetProperty(ref name, value);
            }

            public int Count {
                get => count;
                set => SetProperty(ref count, value);
            }

            public bool SetWithExplicitName(string value, string propertyName)
                => SetProperty(ref name, value, propertyName);

            public void RaiseManual(string propertyName)
                => OnPropertyChanged(propertyName);
        }

        private sealed class SampleAsyncObservable : AsyncObservable
        {
            private string status;

            public string Status {
                get => status;
                set => SetProperty(ref status, value);
            }
        }

        [Fact]
        public void SetProperty_RaisesPropertyChangedOnlyWhenValueChanges() {
            var obj = new SampleObservable();
            var changed = new List<string>();
            obj.PropertyChanged += (sender, e) => {
                Assert.Same(obj, sender);
                changed.Add(e.PropertyName);
            };

            obj.Name = "Alice";
            obj.Name = "Alice";
            obj.Count = 42;
            obj.Count = 42;
            obj.Name = "Bob";

            Assert.Equal(["Name", "Count", "Name"], changed);
            Assert.Equal("Bob", obj.Name);
            Assert.Equal(42, obj.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void SetProperty_NullOrEmptyPropertyName_UpdatesFieldWithoutRaisingEvent(string propName) {
            var obj = new SampleObservable();
            bool raised = false;
            obj.PropertyChanged += (_, _) => raised = true;

            bool updated = obj.SetWithExplicitName("Updated", propName);
            bool unchanged = obj.SetWithExplicitName("Updated", propName);

            Assert.True(updated);
            Assert.False(unchanged);
            Assert.Equal("Updated", obj.Name);
            Assert.False(raised);
        }

        [Fact]
        public void OnPropertyChanged_ExplicitName_RaisesEvent() {
            var obj = new SampleObservable();
            string observed = null;
            obj.PropertyChanged += (_, e) => observed = e.PropertyName;

            obj.RaiseManual("ComputedProperty");

            Assert.Equal("ComputedProperty", observed);
        }

        [Fact]
        public async Task AsyncObservable_RaisesBothSyncAndAsyncPropertyChanged() {
            var obj = new SampleAsyncObservable();
            string syncProp = null;
            var asyncTcs = new TaskCompletionSource<(object Sender, string Property)>(TaskCreationOptions.RunContinuationsAsynchronously);

            obj.PropertyChanged += (_, e) => syncProp = e.PropertyName;
            obj.PropertyChangedAsync += async (sender, e) => {
                await Task.Yield();
                asyncTcs.TrySetResult((sender, e.PropertyName));
            };

            obj.Status = "Online";

            Assert.Equal("Status", syncProp);
            var asyncResult = await asyncTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(obj, asyncResult.Sender);
            Assert.Equal("Status", asyncResult.Property);
        }

        [Fact]
        public void AsyncObservable_WithoutSubscribers_DoesNotThrow() {
            var obj = new SampleAsyncObservable();
            obj.Status = "Idle";
            Assert.Equal("Idle", obj.Status);
        }
    }
}
