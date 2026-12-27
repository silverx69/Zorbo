using Zorbo.Data;
using Zorbo.Data.Annotations;

namespace Zorbo.Tests.Data
{
    public class AnnotationsAndMonitorTests
    {
        [Fact]
        public void GuidNotEmptyAttribute_ValidatesCorrectly() {
            var attr = new GuidNotEmptyAttribute();

            Assert.True(attr.IsValid(Guid.NewGuid()));
            Assert.False(attr.IsValid(Guid.Empty));
            Assert.False(attr.IsValid(null));
            Assert.False(attr.IsValid(Guid.NewGuid().ToString()));
            Assert.False(attr.IsValid(42));
        }

        [Fact]
        public void IOMonitor_TracksBytesWhenRunning_IgnoresWhenStopped_AndResetsCleanly() {
            var monitor = new IOMonitor();
            try {
                Assert.False(monitor.Running);
                Assert.Equal(0, monitor.TotalBytesIn);
                Assert.Equal(0, monitor.TotalBytesOut);
                Assert.Equal(0, monitor.LastBytesIn);
                Assert.Equal(0, monitor.LastBytesOut);
                Assert.Equal(0, monitor.SpeedIn);
                Assert.Equal(0, monitor.SpeedOut);

                // Ignored while stopped
                monitor.AddInput(100);
                monitor.AddOutput(200);
                Assert.Equal(0, monitor.TotalBytesIn);
                Assert.Equal(0, monitor.TotalBytesOut);

                var props = new List<string>();
                monitor.PropertyChanged += (_, e) => {
                    lock (props) props.Add(e.PropertyName);
                };

                monitor.Start();
                Assert.True(monitor.Running);

                monitor.AddInput(128);
                monitor.AddInput(64);
                monitor.AddOutput(256);

                Assert.Equal(192, monitor.TotalBytesIn);
                Assert.Equal(64, monitor.LastBytesIn);
                Assert.Equal(256, monitor.TotalBytesOut);
                Assert.Equal(256, monitor.LastBytesOut);

                lock (props) {
                    Assert.Contains(nameof(IOMonitor.LastBytesIn), props);
                    Assert.Contains(nameof(IOMonitor.TotalBytesIn), props);
                    Assert.Contains(nameof(IOMonitor.LastBytesOut), props);
                    Assert.Contains(nameof(IOMonitor.TotalBytesOut), props);
                }

                monitor.Reset();
                Assert.False(monitor.Running);
                Assert.Equal(0, monitor.TotalBytesIn);
                Assert.Equal(0, monitor.TotalBytesOut);
                Assert.Equal(0, monitor.LastBytesIn);
                Assert.Equal(0, monitor.LastBytesOut);
                Assert.Equal(0, monitor.SpeedIn);
                Assert.Equal(0, monitor.SpeedOut);
            }
            finally {
                monitor.Stop();
            }
        }

        [Fact]
        public async Task IOMonitor_AutoStart_UpdatesSpeedOnTimerTick() {
            var speedUpdated = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var monitor = new IOMonitor(start: true);
            try {
                Assert.True(monitor.Running);

                monitor.PropertyChanged += (_, e) => {
                    if (e.PropertyName == nameof(IOMonitor.SpeedOut) && monitor.SpeedIn > 0)
                        speedUpdated.TrySetResult(true);
                };

                monitor.AddInput(1024);
                monitor.AddOutput(512);

                await speedUpdated.Task.WaitAsync(TimeSpan.FromSeconds(3));

                Assert.Equal(1024, monitor.SpeedIn);
                Assert.Equal(512, monitor.SpeedOut);
                Assert.Equal(1024, monitor.TotalBytesIn);
                Assert.Equal(512, monitor.TotalBytesOut);
            }
            finally {
                monitor.Stop();
                Assert.False(monitor.Running);
            }
        }
    }
}
