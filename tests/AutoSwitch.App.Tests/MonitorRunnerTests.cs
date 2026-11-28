using AutoSwitch.Core;

namespace AutoSwitch.App.Tests;

public sealed class MonitorRunnerTests
{
    private sealed class ConnectedProbe : IBudsProbe
    {
        public ProbeResult Query(CancellationToken token) => new(ProbeStatus.Connected, new BudsLevels(100, 100, 100));
    }

    private sealed class CountingSwitcher : IAudioSwitcher
    {
        private int _count;

        public int Count => Volatile.Read(ref _count);

        public SwitchOutcome SwitchTo(DeviceFlow flow, string deviceName)
        {
            Interlocked.Increment(ref _count);
            return new SwitchOutcome(SwitchResult.Switched, "switched");
        }
    }

    private sealed class NullLogger : IAppLogger
    {
        public void Write(LogLevel level, string message)
        {
        }
    }

    private sealed class NullTransport : IBudsTransport
    {
        public event Action<byte[]>? FrameReceived
        {
            add { }
            remove { }
        }

        public bool TryOpen(out string error)
        {
            error = "";
            return true;
        }

        public void Write(byte[] report)
        {
        }

        public byte[]? WaitForFrame(Func<byte[], bool> match, TimeSpan timeout, CancellationToken token) => null;

        public void Close()
        {
        }

        public void Dispose()
        {
        }
    }

    [Fact]
    public void RequestResyncSwitchesWithoutWaitingForPollInterval()
    {
        var settings = AppSettings.Default with
        {
            BudsDevice = "BUDS",
            SpeakerDevice = "SPEAKER",
            PollIntervalSeconds = 60,
            StartupSyncMaxAgeMinutes = 10,
        };
        var switcher = new CountingSwitcher();
        var logger = new NullLogger();
        var engine = new AutoSwitchEngine(settings, logger, switcher, new SystemClock(), new ConnectedProbe());
        var runner = new MonitorRunner(engine, settings, logger, new NullTransport());
        try
        {
            runner.Start();
            Assert.True(SpinWait.SpinUntil(() => switcher.Count >= 1, TimeSpan.FromSeconds(5)));

            runner.RequestResync();

            Assert.True(SpinWait.SpinUntil(() => switcher.Count >= 2, TimeSpan.FromSeconds(5)));
        }
        finally
        {
            runner.Dispose();
        }

        Assert.True(runner.StoppedCleanly);
    }
}
