namespace AutoSwitch.Core;

/// <summary>初回の設定画面で、空の再生デバイスに選んでおく候補を決める（Issue #6）</summary>
public static class DeviceCandidates
{
    private const string BudsMarker = "INZONE Buds";

    /// <summary>INZONE Buds の再生デバイス。Game を含むものを優先し、無ければ INZONE Buds を含む先頭。無ければ null</summary>
    public static string? SuggestBuds(IEnumerable<string> playbackNames)
    {
        ArgumentNullException.ThrowIfNull(playbackNames);

        var buds = playbackNames.Where(IsBuds).ToList();
        return buds.FirstOrDefault(name => name.Contains("Game", StringComparison.OrdinalIgnoreCase)) ?? buds.FirstOrDefault();
    }

    /// <summary>切断時に使う候補。いまの既定の再生デバイス。INZONE Buds なら null</summary>
    public static string? SuggestSpeaker(string? currentDefaultPlayback) =>
        string.IsNullOrWhiteSpace(currentDefaultPlayback) || IsBuds(currentDefaultPlayback) ? null : currentDefaultPlayback;

    private static bool IsBuds(string name) => name.Contains(BudsMarker, StringComparison.OrdinalIgnoreCase);
}
