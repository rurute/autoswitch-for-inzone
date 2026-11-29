using AutoSwitch.Core;
using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace AutoSwitch.App.Tests;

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
    public void HidNotFoundMessageIsEnglishUnderEnglishCulture()
    {
        using var _ = new CultureScope("en-US");
        Assert.Equal("INZONE Buds dongle not found", AutoSwitch.Hid.HidDongleTransport.NotFoundMessage);
    }

    [Fact]
    public void HidResourcesAreAligned()
        => AssertResourcesAligned(new ResourceManager("AutoSwitch.Hid.Strings", typeof(AutoSwitch.Hid.HidDongleTransport).Assembly), "ja");

    [Fact]
    public void AppResourcesAreAligned()
        => AssertResourcesAligned(new ResourceManager("AutoSwitch.App.Strings", typeof(AutoSwitch.App.AppVersion).Assembly), "ja");

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void TooltipIsEnglishUnderNonJapaneseCultures(string culture)
    {
        using var _ = new CultureScope(culture);
        Assert.Equal("AutoSwitch for INZONE: Connected", TrayApplicationContext.TooltipFor(HeadsetState.Connected));
        Assert.Equal("AutoSwitch for INZONE: Disconnected", TrayApplicationContext.TooltipFor(HeadsetState.Disconnected));
        Assert.Equal("AutoSwitch for INZONE: Unknown", TrayApplicationContext.TooltipFor(HeadsetState.Unknown));
    }

    [Theory]
    [InlineData("ja-JP")]
    [InlineData("en-US")]
    public void TooltipFitsNotifyIconLimit(string culture)
    {
        using var _ = new CultureScope(culture);
        foreach (var state in Enum.GetValues<HeadsetState>())
            Assert.True(TrayApplicationContext.TooltipFor(state).Length <= 63);
    }
}
