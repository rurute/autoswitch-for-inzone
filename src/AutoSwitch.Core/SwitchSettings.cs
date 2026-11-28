using System.Globalization;

namespace AutoSwitch.Core;

/// <summary>
/// 設定画面で扱う7項目（Issue rurute/inzone-auto-switch#9。7項目目の ShowTaskbarBattery は Issue rurute/inzone-auto-switch#27）。保存と再起動なしの反映はこの7項目に限る。
/// 録音の2項目は空で未設定（AppSettings と同じ）。ShowTaskbarBattery は既存の呼び出しを壊さないよう省略可能な末尾の引数にする。
/// </summary>
public sealed record SwitchSettings(
    string BudsDevice, string SpeakerDevice, string BudsInputDevice, string SpeakerInputDevice,
    bool SwitchOnConnect, bool SwitchOnDisconnect, bool ShowTaskbarBattery = false)
{
    public static SwitchSettings From(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new SwitchSettings(
            settings.BudsDevice, settings.SpeakerDevice, settings.BudsInputDevice, settings.SpeakerInputDevice,
            settings.SwitchOnConnect, settings.SwitchOnDisconnect, settings.ShowTaskbarBattery);
    }

    /// <summary>running の7項目だけをこの値に置き換えた設定。7項目以外は running のまま</summary>
    public AppSettings ApplyTo(AppSettings running)
    {
        ArgumentNullException.ThrowIfNull(running);
        return running with
        {
            BudsDevice = BudsDevice,
            SpeakerDevice = SpeakerDevice,
            BudsInputDevice = BudsInputDevice,
            SpeakerInputDevice = SpeakerInputDevice,
            SwitchOnConnect = SwitchOnConnect,
            SwitchOnDisconnect = SwitchOnDisconnect,
            ShowTaskbarBattery = ShowTaskbarBattery,
        };
    }

    /// <summary>保存に成功したときのログの1行（spec §5）</summary>
    public string DescribeSaved() =>
        string.Format(
            CultureInfo.CurrentCulture,
            Strings.SwitchSettings_Saved,
            BudsDevice,
            DescribeCapture(BudsInputDevice),
            SpeakerDevice,
            DescribeCapture(SpeakerInputDevice),
            SwitchOnConnect ? "true" : "false",
            SwitchOnDisconnect ? "true" : "false",
            ShowTaskbarBattery ? "true" : "false");

    private static string DescribeCapture(string deviceName) =>
        string.IsNullOrWhiteSpace(deviceName) ? Strings.Common_NotSet : deviceName;
}
