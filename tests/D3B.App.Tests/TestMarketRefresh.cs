using D3B.Bot.Characters;
using D3B.Bot.Market;

namespace D3B.App.Tests;

/// <summary>A marketplace a test opens and closes, which records what it was asked.</summary>
internal sealed class TestMarketRefresh : IMarketRefresh
{
    public event EventHandler<CharacterKey>? CanRefreshChanged;

    public bool IsOpen { get; set; }

    public List<IReadOnlyList<int>> Asked { get; } = [];

    public bool CanRefresh(CharacterKey character)
    {
        return IsOpen;
    }

    public Task<int> RefreshAsync(CharacterKey character, IEnumerable<int> itemIds, CancellationToken cancellationToken)
    {
        if (!IsOpen)
            throw new InvalidOperationException("No marketplace is open.");

        var items = itemIds.ToList();

        Asked.Add(items);
        CanRefreshChanged?.Invoke(this, character);

        return Task.FromResult(items.Count);
    }
}
