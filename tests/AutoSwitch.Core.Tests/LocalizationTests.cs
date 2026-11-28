using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace AutoSwitch.Core.Tests;

public class LocalizationTests
{
    [Fact]
    public void TestsRunUnderJapaneseCulture()
        => Assert.Equal("ja-JP", CultureInfo.CurrentUICulture.Name);

    [Fact]
    public void PlaceholdersKeepRepetitionAndIgnoreEscapedBraces()
    {
        Assert.Equal([0, 0], Placeholders("{0} and {0}"));
        Assert.Equal([0], Placeholders("{0}"));
        Assert.Empty(Placeholders("{{0}}"));
        Assert.Equal([0, 1], Placeholders("{1:N0} of {0,5}"));
    }

    /// <summary>基本（英語）と各言語で、キーの集合と、書式の穴の番号・出てくる回数が一致することを確かめる。</summary>
    static void AssertResourcesAligned(ResourceManager manager, params string[] cultures)
    {
        var basic = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!
            .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
        foreach (var c in cultures)
        {
            var localized = manager.GetResourceSet(new CultureInfo(c), true, false)!
                .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
            Assert.Equal(basic.Keys.Order(), localized.Keys.Order());
            foreach (var (key, value) in basic)
                Assert.True(Placeholders(value).SequenceEqual(Placeholders(localized[key])), $"{c}: {key} の書式の穴が基本と違う");
        }
    }

    /// <summary>複合書式の穴の番号を、出てくる回数のぶんだけ昇順で返す。{{ と }} は穴として数えない。</summary>
    static IReadOnlyList<int> Placeholders(string format)
    {
        var stripped = format.Replace("{{", "").Replace("}}", "");
        return Regex.Matches(stripped, @"\{(\d+)(,[^}:]*)?(:[^}]*)?\}")
            .Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Order().ToList();
    }

    [Fact]
    public void CoreResourcesAreAligned()
        => AssertResourcesAligned(new ResourceManager("AutoSwitch.Core.Strings", typeof(AppSettings).Assembly), "ja");

    [Fact]
    public void FileLoggerSuppressedLineIsEnglishUnderEnglishAndFallbackCultures()
    {
        foreach (var name in new[] { "en-US", "fr-FR" })
        {
            using var _ = new CultureScope(name);
            Assert.Equal("(Suppressed {0} identical messages)", Strings.FileLogger_Suppressed);
        }
    }

    private const string NoCjk = @"\p{IsHiragana}|\p{IsKatakana}|\p{IsCJKUnifiedIdeographs}";

    [Fact]
    public void AudioSwitcherMessagesAreEnglishUnderEnglishCulture()
    {
        using var _ = new CultureScope("en-US");
        var session = new FakeAudioSession();
        var speakers = new AudioDevice("id-x", "Speakers (X)");
        session.Playback.Default = speakers;
        session.Playback.Devices.Add(speakers);

        var outcome = new AudioSwitcher(() => session).SwitchTo(DeviceFlow.Playback, "Speakers (X)");

        Assert.Equal(SwitchResult.AlreadyDefault, outcome.Result);
        Assert.DoesNotMatch(NoCjk, outcome.Message);
    }

    [Fact]
    public void SettingsLoaderWarningsAreEnglishUnderEnglishCulture()
    {
        using var _ = new CultureScope("en-US");
        var dir = Path.Combine(Path.GetTempPath(), "cfg-" + Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "config.json");
            File.WriteAllText(path, "{ \"unknownKey\": 1 }");

            var result = SettingsLoader.Load(path);

            Assert.NotEmpty(result.Warnings);
            Assert.All(result.Warnings, w => Assert.DoesNotMatch(NoCjk, w));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SettingsFormModelNotConnectedLabelIsEnglishUnderEnglishCulture()
    {
        using var _ = new CultureScope("en-US");
        var current = new SwitchSettings("Old Buds", "Speakers", "", "", true, true);
        var list = DeviceNameList.Available(["Speakers"]);

        var model = SettingsFormModel.Create(current, list, list);

        var label = model.BudsPlayback.Choices[0].Label;
        Assert.Contains("Old Buds", label);
        Assert.DoesNotMatch(NoCjk, label);
        Assert.All(model.BudsCapture.Choices, c => Assert.DoesNotMatch(NoCjk, c.Label));
    }
}
