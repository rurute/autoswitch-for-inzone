namespace AutoSwitch.Core.Tests;

// 初回の設定画面で選んでおく再生デバイスの候補
public sealed class DeviceCandidatesTests
{
    [Fact]
    public void SuggestBudsPrefersGame()
        => Assert.Equal("Speakers (INZONE Buds - Game)",
            DeviceCandidates.SuggestBuds(["Speakers (Realtek(R) Audio)", "Headphones (INZONE Buds - Chat)", "Speakers (INZONE Buds - Game)"]));

    [Fact]
    public void SuggestBudsFallsBackToAnyInzoneBuds()
        => Assert.Equal("Headphones (INZONE Buds - Chat)",
            DeviceCandidates.SuggestBuds(["Speakers (Realtek(R) Audio)", "Headphones (INZONE Buds - Chat)"]));

    [Fact]
    public void SuggestBudsIsCaseInsensitive()
        => Assert.Equal("スピーカー (inzone buds - game)", DeviceCandidates.SuggestBuds(["スピーカー (inzone buds - game)"]));

    [Fact]
    public void SuggestBudsReturnsNullWithoutInzoneBuds()
        => Assert.Null(DeviceCandidates.SuggestBuds(["Speakers (Realtek(R) Audio)"]));

    [Fact]
    public void SuggestSpeakerUsesCurrentDefault()
        => Assert.Equal("Speakers (Realtek(R) Audio)", DeviceCandidates.SuggestSpeaker("Speakers (Realtek(R) Audio)"));

    [Fact]
    public void SuggestSpeakerSkipsBudsDefault()
        => Assert.Null(DeviceCandidates.SuggestSpeaker("Speakers (INZONE Buds - Game)"));

    [Fact]
    public void SuggestSpeakerReturnsNullWithoutDefault()
        => Assert.Null(DeviceCandidates.SuggestSpeaker(null));
}
