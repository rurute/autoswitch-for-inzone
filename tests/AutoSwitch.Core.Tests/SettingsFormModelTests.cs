namespace AutoSwitch.Core.Tests;

// 設定画面のモデル（spec §4・§8）
public sealed class SettingsFormModelTests
{
    private static readonly SwitchSettings Current = new(
        "スピーカー (INZONE Buds - Game)", "スピーカー (Realtek(R) Audio)",
        "ヘッドセット マイク (INZONE Buds - Chat)", "", true, false);

    private static readonly DeviceNameList Playback = DeviceNameList.Available(
        ["スピーカー (Realtek(R) Audio)", "スピーカー (INZONE Buds - Game)", "HDMI"]);

    private static readonly DeviceNameList Capture = DeviceNameList.Available(
        ["マイク (USB Microphone)", "ヘッドセット マイク (INZONE Buds - Chat)"]);

    private static DeviceChoice Device(string name) => new(name, name, DeviceChoiceKind.Device);

    private static readonly DeviceChoice NotSet = new("（未設定）", "", DeviceChoiceKind.NotSet);

    // 文言に左右されないよう、選択肢は種類と保存する値で比べる
    private static IReadOnlyList<(DeviceChoiceKind Kind, string Value)> Shape(IEnumerable<DeviceChoice> choices) =>
        choices.Select(c => (c.Kind, c.Value)).ToList();

    private static DeviceChoice Selected(DeviceSelection selection) => selection.Choices[selection.SelectedIndex];

    [Fact]
    public void Create_ConfiguredDevicesInList_AreSelectedInListOrder()
    {
        var model = SettingsFormModel.Create(Current, Playback, Capture);

        Assert.Equal(
            [Device("スピーカー (Realtek(R) Audio)"), Device("スピーカー (INZONE Buds - Game)"), Device("HDMI")],
            model.BudsPlayback.Choices);
        Assert.Equal(Device("スピーカー (INZONE Buds - Game)"), Selected(model.BudsPlayback));
        Assert.Equal(Device("スピーカー (Realtek(R) Audio)"), Selected(model.SpeakerPlayback));
        Assert.Equal(Device("ヘッドセット マイク (INZONE Buds - Chat)"), Selected(model.BudsCapture));
        Assert.True(model.SwitchOnConnect);
        Assert.False(model.SwitchOnDisconnect);
        Assert.Empty(model.Notices);
    }

    [Fact]
    public void Create_NameDiffersOnlyInCase_SelectsListSpelling()
    {
        var model = SettingsFormModel.Create(Current with { BudsDevice = "スピーカー (inzone buds - game)" }, Playback, Capture);

        Assert.Equal(Device("スピーカー (INZONE Buds - Game)"), Selected(model.BudsPlayback));
        Assert.Equal(3, model.BudsPlayback.Choices.Count);
    }

    [Fact]
    public void Create_ConfiguredPlaybackNotInList_AddsNotConnectedChoiceFirstAndSelectsIt()
    {
        var model = SettingsFormModel.Create(Current with { BudsDevice = "スピーカー (Old Buds)" }, Playback, Capture);

        Assert.Equal((DeviceChoiceKind.NotConnected, "スピーカー (Old Buds)"), (model.BudsPlayback.Choices[0].Kind, model.BudsPlayback.Choices[0].Value));
        Assert.Equal(0, model.BudsPlayback.SelectedIndex);
        Assert.Equal(4, model.BudsPlayback.Choices.Count);
        // 反対の向きには足さない
        Assert.Equal(3, model.SpeakerPlayback.Choices.Count);
    }

    // 「（未接続）」「（未設定）」のラベルは文言として ja-JP のまま 1 件ずつ比べる
    [Fact]
    public void Create_NotConnectedAndNotSetLabels_AreJapanese()
    {
        var model = SettingsFormModel.Create(Current with { BudsInputDevice = "マイク (Old Buds)" }, Playback, Capture);

        Assert.Equal("マイク (Old Buds)（未接続）", model.BudsCapture.Choices[0].Label);
        Assert.Equal("（未設定）", model.BudsCapture.Choices[1].Label);
    }

    [Fact]
    public void Create_DuplicateNames_AreMergedCaseInsensitively()
    {
        var playback = DeviceNameList.Available(["Speaker", "SPEAKER", "Other", "speaker"]);

        var model = SettingsFormModel.Create(Current with { BudsDevice = "Other", SpeakerDevice = "speaker" }, playback, Capture);

        Assert.Equal([Device("Speaker"), Device("Other")], model.BudsPlayback.Choices);
        Assert.Equal(Device("Speaker"), Selected(model.SpeakerPlayback));
    }

    [Fact]
    public void Create_Capture_HasNotSetBeforeDevices_AndEmptyConfigSelectsIt()
    {
        var model = SettingsFormModel.Create(Current, Playback, Capture);

        Assert.Equal(
            Shape([NotSet, Device("マイク (USB Microphone)"), Device("ヘッドセット マイク (INZONE Buds - Chat)")]),
            Shape(model.SpeakerCapture.Choices));
        Assert.Equal(DeviceChoiceKind.NotSet, Selected(model.SpeakerCapture).Kind);
    }

    [Fact]
    public void Create_ConfiguredCaptureNotInList_OrderIsNotConnectedThenNotSetThenDevices()
    {
        var model = SettingsFormModel.Create(Current with { BudsInputDevice = "マイク (Old Buds)" }, Playback, Capture);

        Assert.Equal(
            Shape(
            [
                new DeviceChoice("", "マイク (Old Buds)", DeviceChoiceKind.NotConnected),
                NotSet,
                Device("マイク (USB Microphone)"),
                Device("ヘッドセット マイク (INZONE Buds - Chat)"),
            ]),
            Shape(model.BudsCapture.Choices));
        Assert.Equal(0, model.BudsCapture.SelectedIndex);
    }

    [Fact]
    public void Create_ListUnavailable_OffersOnlyConfiguredNamesAndReportsNotice()
    {
        var model = SettingsFormModel.Create(
            Current,
            DeviceNameList.Unavailable("E_FAIL"),
            DeviceNameList.Unavailable("E_ACCESSDENIED"));

        Assert.Equal(
            [new DeviceChoice("スピーカー (INZONE Buds - Game)", "スピーカー (INZONE Buds - Game)", DeviceChoiceKind.Unlisted)],
            model.BudsPlayback.Choices);
        Assert.Equal(0, model.BudsPlayback.SelectedIndex);
        Assert.Equal(
            Shape(
            [
                new DeviceChoice("", "ヘッドセット マイク (INZONE Buds - Chat)", DeviceChoiceKind.Unlisted),
                NotSet,
            ]),
            Shape(model.BudsCapture.Choices));
        Assert.Equal(Shape([NotSet]), Shape(model.SpeakerCapture.Choices));
        Assert.Equal(0, model.SpeakerCapture.SelectedIndex);
        Assert.Equal(
            ["再生デバイスの一覧を取得できません: E_FAIL", "録音デバイスの一覧を取得できません: E_ACCESSDENIED"],
            model.Notices);
    }

    [Fact]
    public void Create_EmptyPlaybackConfigured_WithoutCandidates_SelectsNothing()
    {
        var playback = DeviceNameList.Available(["スピーカー (Realtek(R) Audio)", "HDMI"]);
        var model = SettingsFormModel.Create(Current with { BudsDevice = "" }, playback, Capture);

        Assert.Equal(-1, model.BudsPlayback.SelectedIndex);
        Assert.Equal(2, model.BudsPlayback.Choices.Count);
    }

    [Fact]
    public void EmptyPlaybackSettingsSelectSuggestions()
    {
        var playback = DeviceNameList.Available(["スピーカー (Realtek(R) Audio)", "スピーカー (INZONE Buds - Game)"]);
        var empty = Current with { BudsDevice = "", SpeakerDevice = "", BudsInputDevice = "", SpeakerInputDevice = "" };
        var model = SettingsFormModel.Create(empty, playback, Capture, "スピーカー (Realtek(R) Audio)");

        Assert.Equal(Device("スピーカー (INZONE Buds - Game)").Value, Selected(model.BudsPlayback).Value);
        Assert.Equal(Device("スピーカー (Realtek(R) Audio)").Value, Selected(model.SpeakerPlayback).Value);
        Assert.Equal(DeviceChoiceKind.NotSet, Selected(model.BudsCapture).Kind);
        Assert.Equal(DeviceChoiceKind.NotSet, Selected(model.SpeakerCapture).Kind);
    }

    [Fact]
    public void ConfiguredPlaybackIgnoresSuggestions()
    {
        var playback = DeviceNameList.Available(["スピーカー (Realtek(R) Audio)", "スピーカー (INZONE Buds - Game)"]);
        var configured = Current with { BudsDevice = "Old Buds", SpeakerDevice = "Old Speaker" };
        var model = SettingsFormModel.Create(configured, playback, Capture, "スピーカー (Realtek(R) Audio)");

        Assert.Equal(DeviceChoiceKind.NotConnected, Selected(model.BudsPlayback).Kind);
        Assert.Equal(DeviceChoiceKind.NotConnected, Selected(model.SpeakerPlayback).Kind);
    }

    [Fact]
    public void EmptySpeakerWithBudsDefaultLeavesSpeakerUnselected()
    {
        var playback = DeviceNameList.Available(["スピーカー (Realtek(R) Audio)", "スピーカー (INZONE Buds - Game)"]);
        var model = SettingsFormModel.Create(Current with { BudsDevice = "", SpeakerDevice = "" }, playback, Capture, "スピーカー (INZONE Buds - Game)");

        Assert.Equal(-1, model.SpeakerPlayback.SelectedIndex);
    }

    [Fact]
    public void SuggestionNotInListIsNotSelected()
    {
        var playback = DeviceNameList.Available(["スピーカー (Realtek(R) Audio)"]);
        var model = SettingsFormModel.Create(Current with { SpeakerDevice = "" }, playback, Capture, "Missing");

        Assert.Equal(-1, model.SpeakerPlayback.SelectedIndex);
    }

    [Fact]
    public void ToSettings_InitialSelectionsUnchanged_RoundTripsCurrentValues()
    {
        var current = Current with { BudsDevice = "スピーカー (Old Buds)", SpeakerInputDevice = "マイク (Old)" };
        var model = SettingsFormModel.Create(current, Playback, Capture);

        var settings = SettingsFormModel.ToSettings(
            Selected(model.BudsPlayback), Selected(model.BudsCapture), Selected(model.SpeakerPlayback), Selected(model.SpeakerCapture),
            model.SwitchOnConnect, model.SwitchOnDisconnect, model.ShowTaskbarBattery);

        Assert.Equal(current, settings);
    }

    [Fact]
    public void ToSettings_NotSetCapture_SavesEmpty()
    {
        var settings = SettingsFormModel.ToSettings(
            Device("BUDS"), NotSet, Device("SPEAKER"), null, false, true, false);

        Assert.Equal(new SwitchSettings("BUDS", "SPEAKER", "", "", false, true), settings);
    }

    [Fact]
    public void ToSettings_PlaybackNotSelectedOrEmpty_ReturnsNull()
    {
        Assert.Null(SettingsFormModel.ToSettings(null, NotSet, Device("SPEAKER"), NotSet, true, true, false));
        Assert.Null(SettingsFormModel.ToSettings(Device("BUDS"), NotSet, NotSet, NotSet, true, true, false));
    }

    // ---- タスクバーの残量表示（Issue rurute/inzone-auto-switch#27） ----

    [Fact]
    public void Create_CarriesShowTaskbarBattery()
    {
        var model = SettingsFormModel.Create(Current with { ShowTaskbarBattery = true }, Playback, Capture);

        Assert.True(model.ShowTaskbarBattery);
    }

    [Fact]
    public void ToSettings_CarriesShowTaskbarBattery()
    {
        var settings = SettingsFormModel.ToSettings(Device("BUDS"), NotSet, Device("SPEAKER"), NotSet, true, true, true);

        Assert.NotNull(settings);
        Assert.True(settings.ShowTaskbarBattery);
    }
}
