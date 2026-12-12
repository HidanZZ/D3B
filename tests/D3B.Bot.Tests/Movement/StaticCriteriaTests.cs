using D3B.Bot.Movement;

namespace D3B.Bot.Tests.Movement;

public sealed class StaticCriteriaTests
{
    private static readonly DateTimeOffset _at = new(2026, 12, 11, 20, 24, 0, TimeSpan.Zero);

    [Fact]
    public void ACriterionSeenMetCountsAsMetForAWeek()
    {
        var criteria = new StaticCriteria();

        criteria.Pass([996], _at);

        Assert.Equal([996], criteria.MetAt(_at + StaticCriteria.Remembered - TimeSpan.FromMinutes(1)));
        Assert.Empty(criteria.MetAt(_at + StaticCriteria.Remembered));
    }

    [Fact]
    public void ACriterionSeenAgainWithinAnHourIsNotWrittenAgain()
    {
        var criteria = new StaticCriteria();
        var changes = new List<(int Id, DateTimeOffset? At)>();

        criteria.Changed += (id, at) => changes.Add((id, at));
        criteria.Pass([996], _at);
        criteria.Pass([996], _at.AddMinutes(59));
        criteria.Pass([996], _at.AddHours(1));

        Assert.Equal<(int, DateTimeOffset?)>([(996, _at), (996, _at.AddHours(1))], changes);
    }

    [Fact]
    public void ARefusedDoorForgetsWhatItRequires()
    {
        var criteria = new StaticCriteria();
        var changes = new List<(int Id, DateTimeOffset? At)>();

        criteria.Remember(996, _at);
        criteria.Remember(979, _at);
        criteria.Changed += (id, at) => changes.Add((id, at));
        criteria.Forget([996, 3511]);

        Assert.Equal([979], criteria.MetAt(_at));
        Assert.Equal<(int, DateTimeOffset?)>([(996, null)], changes);
    }
}
