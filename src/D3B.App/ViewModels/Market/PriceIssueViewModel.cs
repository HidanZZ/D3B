using Avalonia.Media;

namespace D3B.App.ViewModels.Market;

/// <summary>An item a page needs a price of: none known, or one too old (D625).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Icon">Its icon.</param>
/// <param name="Name">Its name.</param>
/// <param name="Reason">What is wrong, said: no price, or its age.</param>
/// <param name="IsMissing">Whether no price is known, rather than an old one.</param>
internal sealed record PriceIssueViewModel(int ItemId, IImage? Icon, string Name, string Reason, bool IsMissing);
