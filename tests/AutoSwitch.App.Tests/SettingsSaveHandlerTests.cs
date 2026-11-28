using AutoSwitch.Core;

namespace AutoSwitch.App.Tests;

public sealed class SettingsSaveHandlerTests : IDisposable
{
    private sealed class NullLogger : IAppLogger
    {
        public void Write(LogLevel level, string message)
        {
        }
    }

    private readonly string _dir;
    private readonly string _path;
    private readonly LiveSettings _settings = new(AppSettings.Default with { BudsDevice = "OLD", SpeakerDevice = "OLD-SPK" });
    private readonly List<string> _resyncBuds = new();

    public SettingsSaveHandlerTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "savehandler-" + Guid.NewGuid());
        Directory.CreateDirectory(_dir);
        _path = Path.Combine(_dir, "config.json");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private SettingsSaveHandler CreateHandler() =>
        new(_path, _settings, new NullLogger(), () => _resyncBuds.Add(_settings.Current.BudsDevice), _ => { });

    [Fact]
    public void SuccessfulSaveReplacesSettingsThenRequestsResync()
    {
        File.WriteAllText(_path, "{ \"budsDevice\": \"OLD\", \"speakerDevice\": \"OLD-SPK\" }");

        var error = CreateHandler().Save(new SwitchSettings("NEW", "NEW-SPK", "", "", true, true));

        Assert.Null(error);
        Assert.Equal(["NEW"], _resyncBuds);
    }

    [Fact]
    public void FailedSaveDoesNotRequestResync()
    {
        File.WriteAllText(_path, "{ }");

        var error = CreateHandler().Save(new SwitchSettings("", "", "", "", true, true));

        Assert.NotNull(error);
        Assert.Empty(_resyncBuds);
        Assert.Equal("OLD", _settings.Current.BudsDevice);
    }

    [Fact]
    public void MissingConfigDoesNotRequestResync()
    {
        var error = CreateHandler().Save(new SwitchSettings("NEW", "NEW-SPK", "", "", true, true));

        Assert.NotNull(error);
        Assert.Empty(_resyncBuds);
        Assert.Equal("OLD", _settings.Current.BudsDevice);
    }
}
