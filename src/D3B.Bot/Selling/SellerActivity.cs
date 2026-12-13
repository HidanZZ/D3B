using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Bot.Market;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Selling;

/// <summary>Keeps the character's own lots of the profile's items competitive in a marketplace's sell tab (D687).</summary>
/// <remarks>
/// <para>
/// The character goes to the marketplace that sells the profile's first item, opens its sell tab, and checks each item in
/// turn: the cheapest lot of each size the marketplace lists, its own among them. Only its cheapest lot of an item and a
/// size leads: priced 1 kama under the cheapest competitor, never under the floor, never for a tax it would not earn back
/// (<see cref="SellerPricing"/>); the others keep their price. When a competitor sells at the floor or under, the lot waits,
/// said once in the journal. At most so many changes an hour an item, against an undercut war. New lots are put on sale
/// from the stacks the tab offers, the bags' and the bank's, up to the profile's number.
/// </para>
/// <para>
/// No sale notice was measured: a lot the tab no longer lists, the seller never withdrawing one, or one priced under the
/// marketplace's cheapest, is taken as sold, recorded in <see cref="SalesBook"/>. A lot removed or an offer of the item
/// followed changing wakes the seller at once. A refused or unknown answer stops its item, said in the warnings; the player
/// putting on sale, repricing or withdrawing a lot by hand pauses the bot, which then forgets the lots it knew.
/// </para>
/// </remarks>
public sealed class SellerActivity : BotActivity
{
    private static readonly TimeSpan _hour = TimeSpan.FromHours(1);

    private readonly SellerSettings _settings;
    private readonly GameTables _tables;
    private readonly SalesBook? _sales;
    private readonly GameTexts? _texts;
    private readonly Random _random;
    private readonly List<SellerItem> _items;
    private int? _followed;
    private ActivityReport? _report;

    /// <inheritdoc/>
    public override string Name => "Seller";

    /// <inheritdoc/>
    public override ActivityReport? Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    /// <remarks>The player may leave the marketplace's sell tab open: the seller plays there.</remarks>
    public override bool PlaysInOpenDialog => true;

    /// <summary>Initializes a new instance of the <see cref="SellerActivity"/> class.</summary>
    /// <param name="settings">The profile's settings.</param>
    /// <param name="tables">The installed build's tables, which say which marketplace sells an item.</param>
    /// <param name="sales">The host's sales, which every sale seen is recorded in.</param>
    /// <param name="texts">The game's texts, which name the items in the journal.</param>
    /// <param name="random">Draws the time between two checks; the shared one by default.</param>
    public SellerActivity(SellerSettings settings, GameTables tables, SalesBook? sales = null, GameTexts? texts = null, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _tables = tables;
        _sales = sales;
        _texts = texts;
        _random = random ?? Random.Shared;
        _items = [.. settings.Items.Select(sale => new SellerItem(sale))];
    }

    // The sizes an item is sold by here: the profile's, those the marketplace sells.
    private static IEnumerable<int> SizesOf(SellerItem item, OpenMarketplace open)
    {
        return item.Sale.Sizes.Where(size => open.LotSizes.IsDefaultOrEmpty || open.LotSizes.Contains(size));
    }

    private static ActivityException Failure(string key, bool final)
    {
        return new ActivityException($"The seller stopped: {key}.", GameText.Of(SellerTexts.Text(key))) { IsFinal = final };
    }

    // The character's lots of the item, of a size or every size, not seen sold, cheapest first.
    private static IEnumerable<SellerLot> Mine(CharacterState state, SellerItem item, int? size)
    {
        return state.Marketplace is { IsBuying: false } open
            ? open.Lots.Where(lot => lot.ItemId == item.Sale.ItemId && (size is null || lot.Quantity == size) && !item.Gone.Contains(lot.Uid)).OrderBy(lot => lot.Price)
            : [];
    }

    private static void Remember(CharacterState state, SellerItem item)
    {
        item.Known.Clear();

        foreach (var lot in Mine(state, item, null))
            item.Known[lot.Uid] = lot;
    }

    /// <inheritdoc/>
    public override Task RecoverAsync(BotContext context, Interruption reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The player's hand may have followed another item, withdrawn or repriced a lot: what was known of the lots is
        // forgotten, never taken for a sale, and the next check follows its item again.
        _followed = null;

        foreach (var item in _items)
            Remember(context.State, item);

        // The sell tab, left open by the player too, is where the seller plays: only anything else is put in order.
        return context.State.Marketplace is { IsBuying: false } ? Task.CompletedTask : Recovery.SettleAsync(context, cancellationToken);
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Marketplace is not { IsBuying: false })
        {
            await OpenAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        foreach (var item in _items)
        {
            if (item.Stopped is not null)
                continue;

            if (context.State.Marketplace is not { IsBuying: false })
                return true;

            await CheckAsync(context, item, cancellationToken).ConfigureAwait(false);
        }

        if (_items.All(item => item.Stopped is not null))
        {
            Publish(context, GameText.Of(SellerTexts.Text("FailAllStopped")));

            throw Failure("FailAllStopped", true);
        }

        if (context.State.Marketplace is { IsBuying: false })
            await WaitAsync(context, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // The marketplace that sells the profile's first item still checked: where the character stands, else the nearest.
    private async Task OpenAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (context.State.Marketplace is not { IsBuying: true })
        {
            if (context.State.IsInDialog)
                await context.LeaveAsync(cancellationToken).ConfigureAwait(false);

            var kind = _items.Where(item => item.Stopped is null).Select(item => Marketplaces.KindOf(_tables, item.Sale.ItemId, out _)).FirstOrDefault(candidate => candidate is not null)
                ?? throw Failure("FailNoMarketplace", true);

            if (!Marketplaces.TryFind(context.State, kind, out var element))
            {
                Publish(context, GameText.Of(SellerTexts.Text("DoingTravelling")));

                if (await context.TravelAsync(Marketplaces.Maps(_tables, kind), null, true, cancellationToken).ConfigureAwait(false) is not TravelOutcome.Arrived
                    || context.State.MapId is not { } hint
                    || await Marketplaces.FindAsync(context, kind, hint, () => Publish(context, GameText.Of(SellerTexts.Text("DoingTravelling"))), cancellationToken).ConfigureAwait(false) is not { } found)
                    throw Failure("FailNoMarketplace", false);

                element = found;
            }

            Publish(context, GameText.Of(SellerTexts.Text("DoingOpening")));

            if (!await context.OpenMarketplaceAsync(element, Marketplaces.SkillId, cancellationToken).ConfigureAwait(false))
                throw Failure("FailNotOpened", false);
        }

        Publish(context, GameText.Of(SellerTexts.Text("DoingOpening")));

        if (!await context.OpenSellTabAsync(cancellationToken).ConfigureAwait(false))
            throw Failure("FailNotOpened", false);

        _followed = null;

        foreach (var item in _items)
            Remember(context.State, item);
    }

    private async Task CheckAsync(BotContext context, SellerItem item, CancellationToken cancellationToken)
    {
        var itemId = item.Sale.ItemId;

        SeeSold(context, item);

        if (context.State.Marketplace is { ItemTypes.IsDefaultOrEmpty: false } here
            && (!_tables.Items.TryGetItem(itemId, out var data) || !here.ItemTypes.Contains(data.TypeId)))
        {
            Stop(context, item, "StopNotSoldHere");

            return;
        }

        Publish(context, GameText.Of(SellerTexts.Text("DoingChecking"), GameTextValue.Item(itemId)));

        if (await context.SellerPricesAsync(itemId, _followed, cancellationToken).ConfigureAwait(false) is not { } prices)
        {
            if (context.State.Marketplace is { IsBuying: false })
                Stop(context, item, "StopNoPrices");

            return;
        }

        _followed = itemId;

        if (context.State.Marketplace is not { IsBuying: false } open)
            return;

        var listed = prices.Lots?.Prices;

        item.Cheapest.Clear();

        for (var index = 0; index < open.LotSizes.Length; index++)
            item.Cheapest[open.LotSizes[index]] = listed is not null && index < listed.Count ? listed[index] : 0;

        // The live view follows each answer, not only each check's end: a listing waits up to the answer's delay.
        Publish(context, GameText.Of(SellerTexts.Text("DoingChecking"), GameTextValue.Item(itemId)));

        foreach (var size in SizesOf(item, open))
        {
            if (!await RepriceAsync(context, item, size, cancellationToken).ConfigureAwait(false))
                return;

            Publish(context, GameText.Of(SellerTexts.Text("DoingChecking"), GameTextValue.Item(itemId)));
        }

        if (item.Sale.ListsStock)
            await ListAsync(context, item, prices.AveragePrice, cancellationToken).ConfigureAwait(false);

        Remember(context.State, item);
        Publish(context, GameText.Of(SellerTexts.Text("DoingChecking"), GameTextValue.Item(itemId)));
    }

    // The leading lot of a size: what becomes of it, and the change made. False once the item stopped or the tab closed.
    private async Task<bool> RepriceAsync(BotContext context, SellerItem item, int size, CancellationToken cancellationToken)
    {
        var itemId = item.Sale.ItemId;
        var cheapest = item.Cheapest.GetValueOrDefault(size);

        // The marketplace's cheapest lists the character's own: a lot of its under it, or none listed at all, is gone.
        foreach (var lot in Mine(context.State, item, size).Where(lot => cheapest <= 0 || lot.Price < cheapest).ToList())
            Sold(context, item, lot);

        var leader = Mine(context.State, item, size).FirstOrDefault();
        var floor = item.Sale.Floor * size;
        var move = SellerPricing.Decide(leader?.Price, cheapest, floor, context.State.Marketplace?.ChangeTaxPercent ?? 0);

        if (move.Kind is SellerMoveKind.None or SellerMoveKind.Leads or SellerMoveKind.Reprice)
        {
            // The market moved: what was said of the size is said again when it comes back.
            item.Warnings.Remove(size);
            item.Noted.RemoveWhere(noted => noted.Size == size);
        }

        switch (move.Kind)
        {
            case SellerMoveKind.AtFloor:
                item.Warnings[size] = GameText.Of(SellerTexts.Text("WarnAtFloor"), GameTextValue.Item(itemId), GameTextValue.Number(size), GameTextValue.Number(cheapest), GameTextValue.Number(floor), GameTextValue.Number(move.Price));
                NoteOnce(context, item, ("WarnAtFloor", size, 0), size, cheapest, floor, move.Price);

                return true;

            case SellerMoveKind.TaxOverGain:
                item.Warnings[size] = GameText.Of(SellerTexts.Text("WarnTaxOverGain"), GameTextValue.Item(itemId), GameTextValue.Number(size), GameTextValue.Number(cheapest - 1), GameTextValue.Number(move.Tax), GameTextValue.Number(move.Price));
                NoteOnce(context, item, ("WarnTaxOverGain", size, cheapest - 1), size, cheapest - 1, move.Tax, move.Price);

                return true;

            case SellerMoveKind.Reprice:
                break;

            default:
                return true;
        }

        var now = context.Time.GetUtcNow();

        while (item.Changes.TryPeek(out var oldest) && now - oldest >= _hour)
            item.Changes.Dequeue();

        if (item.Changes.Count >= _settings.MostChangesPerHour)
        {
            var minutes = (long)Math.Ceiling((item.Changes.Peek() + _hour - now).TotalMinutes);

            item.Guard = GameText.Of(SellerTexts.Text("WarnWarGuard"), GameTextValue.Item(itemId), GameTextValue.Number(item.Changes.Count), GameTextValue.Number(minutes));
            NoteOnce(context, item, ("WarnWarGuard", 0, item.Changes.Peek().UtcTicks), item.Changes.Count, minutes);

            return true;
        }

        item.Guard = null;

        await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

        var (answer, paid) = await context.ChangePriceAsync(leader!, move.Price, cancellationToken).ConfigureAwait(false);

        switch (answer)
        {
            case SellerAnswer.Done:
                item.Changes.Enqueue(now);
                Note(context, item, "NoteRepriced", size, leader!.Price, move.Price, paid > 0 ? paid : move.Tax);

                return true;

            case SellerAnswer.Refused:
                Stop(context, item, "StopChangeRefused");

                return false;

            case SellerAnswer.NoAnswer:
                Stop(context, item, "StopNoAnswer");

                return false;

            default:
                return false;
        }
    }

    // New lots from the stacks the tab offers, each size in turn, up to the profile's number of lots and the marketplace's.
    private async Task ListAsync(BotContext context, SellerItem item, long average, CancellationToken cancellationToken)
    {
        var itemId = item.Sale.ItemId;

        while (context.State.Marketplace is { IsBuying: false } open)
        {
            var listedAny = false;

            foreach (var size in SizesOf(item, open))
            {
                var state = context.State;

                if (Mine(state, item, null).Count() >= item.Sale.MostLots || (open.MostLots > 0 && OnSale(state) >= open.MostLots))
                    return;

                if (state.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn && stack.Quantity >= size).MinBy(stack => stack.Quantity) is not { } stack)
                    continue;

                var floor = item.Sale.Floor * size;
                var perUnit = item.Cheapest.Where(other => other.Key != size && other.Key > 0 && other.Value > 0).Select(other => (double)other.Value / other.Key).DefaultIfEmpty(average).Min();
                var leader = Mine(state, item, size).FirstOrDefault();

                if (SellerPricing.ListingPrice(leader?.Price, item.Cheapest.GetValueOrDefault(size), perUnit, size, floor) is not { } price)
                {
                    item.Warnings[size] = GameText.Of(SellerTexts.Text("WarnNoPrice"), GameTextValue.Item(itemId), GameTextValue.Number(size));
                    NoteOnce(context, item, ("WarnNoPrice", size, 0), size);

                    continue;
                }

                await Task.Delay(context.Delays.BetweenSteps, context.Time, cancellationToken).ConfigureAwait(false);

                var (answer, paid) = await context.SellAsync(stack.Uid, size, price, cancellationToken).ConfigureAwait(false);

                switch (answer)
                {
                    case SellerAnswer.Done:
                        Note(context, item, "NoteListed", size, price, paid > 0 ? paid : SellerPricing.Tax(price, open.TaxPercent));
                        Publish(context, GameText.Of(SellerTexts.Text("DoingChecking"), GameTextValue.Item(itemId)));
                        listedAny = true;

                        break;

                    case SellerAnswer.Refused:
                        Stop(context, item, "StopSellRefused");

                        return;

                    case SellerAnswer.NoAnswer:
                        Stop(context, item, "StopNoAnswer");

                        return;

                    default:
                        return;
                }
            }

            if (!listedAny)
                return;
        }
    }

    // Wakes at the next check, a quarter more or less, or as soon as a lot is removed or an offer of the item followed changes.
    private async Task WaitAsync(BotContext context, CancellationToken cancellationToken)
    {
        var seconds = _settings.CheckSeconds * (0.75 + (_random.NextDouble() * 0.5));
        var followed = _followed;
        var woken = context.Expect((side, message, state) => side is RelayDirection.FromServer
            && (message is MarketLotRemovedEvent || (message is MarketOfferUpdatedEvent offer && offer.ItemId == followed) || state.Marketplace is not { IsBuying: false }));

        Publish(context, GameText.Of(SellerTexts.Text("DoingWaiting"), GameTextValue.Number((long)Math.Round(seconds))));

        await woken.WaitAsync(TimeSpan.FromSeconds(seconds), cancellationToken).ConfigureAwait(false);
    }

    // Every lot of the character's on sale, every item's, but those seen sold.
    private int OnSale(CharacterState state)
    {
        return state.Marketplace is { IsBuying: false } open ? open.Lots.Count(lot => !_items.Any(item => item.Gone.Contains(lot.Uid))) : 0;
    }

    // A lot the last check knew and the tab no longer lists: the seller never withdraws one, so it was sold.
    private void SeeSold(BotContext context, SellerItem item)
    {
        if (context.State.Marketplace is not { IsBuying: false } open)
            return;

        var listed = open.Lots.Select(lot => lot.Uid).ToHashSet();

        foreach (var lot in item.Known.Values.Where(lot => !listed.Contains(lot.Uid)).ToList())
            Sold(context, item, lot);
    }

    private void Sold(BotContext context, SellerItem item, SellerLot lot)
    {
        item.Gone.Add(lot.Uid);
        item.Known.Remove(lot.Uid);
        item.Sold += lot.Quantity;
        _sales?.Record(context.Actor.Key, new SoldLot(context.Time.GetUtcNow(), context.ServerId, lot.ItemId, lot.Quantity, lot.Price));
        Note(context, item, "NoteSold", lot.Quantity, lot.Price);
    }

    private void Stop(BotContext context, SellerItem item, string key)
    {
        item.Stopped = GameText.Of(SellerTexts.Text(key), GameTextValue.Item(item.Sale.ItemId));
        Note(context, item, key);
    }

    private void NoteOnce(BotContext context, SellerItem item, (string Key, int Size, long Price) noted, params long[] numbers)
    {
        if (item.Noted.Add(noted))
            Note(context, item, noted.Key, numbers);
    }

    // The journal's note, in the app's language: the item by its name, then the numbers.
    private void Note(BotContext context, SellerItem item, string key, params long[] numbers)
    {
        var culture = CultureInfo.CurrentUICulture;
        var values = numbers.Select(number => (object)number.ToString("N0", culture)).Prepend(ItemName(item.Sale.ItemId, culture)).ToArray();
        var text = string.Format(culture, SellerTexts.Text(key).In(culture), values);

        context.Actor.Journal.Add(new NoteEntry(context.Time.GetUtcNow(), context.Actor.Activity?.Activity.Name ?? Name, text));
    }

    private string ItemName(int itemId, CultureInfo culture)
    {
        return _texts is not null && _tables.Items.TryGetItem(itemId, out var item) && _texts.TryGet(TextLanguages.Of(culture.TwoLetterISOLanguageName), item.NameId, out var name)
            ? name
            : itemId.ToString(culture);
    }

    // The live view: each item, then each of its sizes, its lead, the cheapest other and what it warns of.
    private void Publish(BotContext context, GameText doing)
    {
        var state = context.State;
        var now = context.Time.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, context.Time.LocalTimeZone);
        var today = new DateTimeOffset(local.Date, local.Offset);
        var counts = new List<ActivityCount>();
        var warnings = new List<GameText>();

        foreach (var item in _items)
        {
            var itemId = item.Sale.ItemId;
            var changes = item.Changes.Count(change => now - change < _hour);
            var sold = _sales?.SoldSince(context.Actor.Key, itemId, today) ?? item.Sold;

            counts.Add(new ActivityCount(GameText.Of(SellerTexts.Text("CountItem"), GameTextValue.Item(itemId), GameTextValue.Number(item.Sale.Floor), GameTextValue.Number(changes), GameTextValue.Number(_settings.MostChangesPerHour), GameTextValue.Number(sold)), itemId));

            foreach (var size in item.Sale.Sizes)
            {
                var cheapest = item.Cheapest.GetValueOrDefault(size);
                var leader = Mine(state, item, size).FirstOrDefault();
                var line = (leader, cheapest) switch
                {
                    (null, > 0) => GameText.Of(SellerTexts.Text("CountNoLot"), GameTextValue.Number(size), GameTextValue.Number(cheapest)),
                    (null, _) => GameText.Of(SellerTexts.Text("CountNobody"), GameTextValue.Number(size)),
                    // The marketplace's cheapest is a competitor's unless it is the lead's own price: then no other price is known.
                    ({ } lot, > 0) when cheapest != lot.Price => GameText.Of(SellerTexts.Text("CountVersus"), GameTextValue.Number(size), GameTextValue.Number(lot.Price), GameTextValue.Number(cheapest)),
                    ({ } lot, _) => GameText.Of(SellerTexts.Text("CountLeads"), GameTextValue.Number(size), GameTextValue.Number(lot.Price)),
                };

                counts.Add(new ActivityCount(line));
            }

            if (item.Stopped is { } stopped)
                warnings.Add(stopped);

            if (item.Guard is { } guard)
                warnings.Add(guard);

            warnings.AddRange(item.Warnings.OrderBy(warning => warning.Key).Select(warning => warning.Value));
        }

        Volatile.Write(ref _report, new ActivityReport { Doing = doing, Counts = [.. counts], Warnings = [.. warnings] });
    }
}
