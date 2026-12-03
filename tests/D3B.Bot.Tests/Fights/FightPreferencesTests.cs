using D3B.Bot.Fights;
using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Tests.Fights;

public sealed class FightPreferencesTests
{
    private static IConfiguration Of(params (string Key, string? Value)[] values)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(values.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value))).Build();
    }

    [Fact]
    public void TheAIClosesRefusesSpectatorsAndLeavesItsFightToItsPartyUntilTheSettingsSayOtherwise()
    {
        var preferences = FightPreferences.Read(Of());

        Assert.True(preferences.Closes);
        Assert.True(preferences.RefusesSpectators);
        Assert.True(preferences.OpensToParty);
        Assert.All(preferences.ToConfiguration().Values, Assert.Null);
    }

    [Fact]
    public void ThePreferencesReadBackFromWhatTheyWrote()
    {
        var written = new FightPreferences { Closes = false, RefusesSpectators = false, OpensToParty = false }.ToConfiguration();
        var read = FightPreferences.Read(Of([.. written.Select(pair => (pair.Key, pair.Value))]));

        Assert.Equal("False", written[FightPreferences.ClosesKey]);
        Assert.Equal((false, false, false), (read.Closes, read.RefusesSpectators, read.OpensToParty));
    }

    [Fact]
    public void AValueThatIsNotABooleanStopsTheHost()
    {
        Assert.Throws<InvalidOperationException>(() => FightPreferences.Read(Of((FightPreferences.RefusesSpectatorsKey, "maybe"))));
    }
}
