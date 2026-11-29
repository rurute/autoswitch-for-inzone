using System.Globalization;

namespace AutoSwitch.Core;

public enum LogLevel { Debug, Info, Warn, Error }

/// <summary>
/// 設定値。既定値と整数の範囲は旧版 Config.psm1 に合わせる。ただし PollIntervalSeconds の既定は
/// ドングルへの問い合わせの間隔として 2 にする（Issue rurute/inzone-auto-switch#23）。旧版の actionLogPath は使わないので持たない。
/// BudsInputDevice / SpeakerInputDevice は録音の切り替え先（Issue rurute/inzone-auto-switch#8）。空は未設定で、その向きの録音を切り替えない。
/// 旧版に無い項目なので、既存の呼び出しを壊さないよう省略可能な末尾の引数にする。
/// BudsDevice / SpeakerDevice の既定は空（未設定）。空の向きの再生は切り替えない（Issue #6）。
/// ShowTaskbarBattery はタスクバーに残量を出すか（Issue rurute/inzone-auto-switch#27）。既定は false（新しい版を入れただけで見た目を変えない）。
/// </summary>
public sealed record AppSettings(
    string BudsDevice, string SpeakerDevice, bool SwitchOnConnect, bool SwitchOnDisconnect,
    int PollIntervalSeconds, int IdlePollIntervalSeconds,
    int StartupSyncMaxAgeMinutes, LogLevel LogLevel, int MaxLogSizeKB,
    string BudsInputDevice = "", string SpeakerInputDevice = "", bool ShowTaskbarBattery = false)
{
    public static AppSettings Default { get; } = new(
        BudsDevice: "",
        SpeakerDevice: "",
        SwitchOnConnect: true,
        SwitchOnDisconnect: true,
        PollIntervalSeconds: 2,
        IdlePollIntervalSeconds: 5,
        StartupSyncMaxAgeMinutes: 10,
        LogLevel: LogLevel.Info,
        MaxLogSizeKB: 1024,
        BudsInputDevice: "",
        SpeakerInputDevice: "",
        ShowTaskbarBattery: false);

    /// <summary>再生の切り替え先（BudsDevice と SpeakerDevice）が両方とも空白以外か。空は未設定</summary>
    public bool PlaybackTargetsConfigured =>
        !string.IsNullOrWhiteSpace(BudsDevice) && !string.IsNullOrWhiteSpace(SpeakerDevice);

    /// <summary>起動時のログに出す、録音の切り替え先の要約。未設定の向きは「（未設定）」</summary>
    public string DescribeCaptureSwitching() =>
        string.Format(CultureInfo.CurrentCulture, Strings.AppSettings_CaptureSwitching, DescribeTarget(BudsInputDevice), DescribeTarget(SpeakerInputDevice));

    private static string DescribeTarget(string deviceName) =>
        string.IsNullOrWhiteSpace(deviceName) ? Strings.Common_NotSet : deviceName;

    internal static readonly (int Min, int Max) PollIntervalSecondsRange = (1, 60);
    internal static readonly (int Min, int Max) IdlePollIntervalSecondsRange = (1, 300);
    internal static readonly (int Min, int Max) StartupSyncMaxAgeMinutesRange = (0, 1440);
    internal static readonly (int Min, int Max) MaxLogSizeKBRange = (64, 102400);
}
