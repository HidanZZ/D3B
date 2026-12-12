using System.Net;
using System.Text;
using System.Text.Json;
using Avalonia.Headless;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Crafting;
using D3B.Bot.Brisage;
using D3B.Bot.Market;
using D3B.Data.Tests;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Crafting;

/// <summary>
/// The craft page's brisage (D686): each item's runes at its server's coefficient, against what it costs. The Royal Gobball ring's
/// lines are 300 to 350 vitality and 40 to 60 strength at level 195: at their middle and a coefficient of 100 %, 191.125 vitality
/// runes at 30 and 147.25 strength runes at 20, 8,679 K without focus, crafted for 1,530 K.
/// </summary>
public sealed class BrisageViewModelTests : IDisposable
{
    private const string Token = "s3cret-session-value";

    private static readonly DateTimeOffset _now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

    private readonly ProfitTestData _data = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly Coefficients _coefficients = new();
    private readonly TemporaryDirectory _directory = new();

    public BrisageViewModelTests()
    {
        _data.PriceTheCraft(_now);
        _data.PriceTheBatch(_now);
    }

    public void Dispose()
    {
        _data.Dispose();
        _directory.Dispose();
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<T> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(BrisageViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private static Task<T> OnTheUIThreadAsync<T>(Func<Task<T>> action)
    {
        return HeadlessUnitTestSession.GetOrStartForAssembly(typeof(BrisageViewModelTests).Assembly).Dispatch(action, TestContext.Current.CancellationToken);
    }

    private static List<string> Shown(BrisageViewModel brisage)
    {
        return [.. brisage.Rows.Select(row => $"{row.Name} {row.Coefficient} {row.Profit}")];
    }

    private BrisageViewModel Brisage(Localizer localizer, BrisageOptions? options = null)
    {
        var craft = new CraftViewModel(localizer, brisage: options ?? new BrisageOptions());

        craft.Use(_data.Sources(_time) with { Coefficients = _coefficients });
        craft.ShowTabCommand.Execute(CraftTab.Brisage);

        return craft.Brisage;
    }

    private void PriceTheRunes()
    {
        _data.PriceTheRunes(_now);
    }

    private void Import(params (int ItemId, double Value)[] values)
    {
        var reading = new CoefficientReading([.. values.Select(value => new ObservedCoefficient("Dakal", value.ItemId, value.Value, _now.AddDays(-1), 1))], 1, 0);

        _coefficients.Import(reading, HarCoefficientSource.SourceName, _now);
    }

    [Fact]
    public async Task TheItemsGoByProfitAndTheShownOneSaysEachStep()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100), (ProfitTestData.GloursRing, 50));

        var (shown, steps, lines, strategy) = await OnTheUIThreadAsync(() =>
        {
            var brisage = Brisage(new Localizer(Localizer.English));

            brisage.Select(ProfitTestData.RoyalRing);

            return (Shown(brisage), brisage.Steps, brisage.Lines.Select(line => $"{line.Characteristic} {line.JetText} {line.WithoutQuantity} {line.WithoutRevenue} {line.FocusQuantity} {line.FocusRevenue}").ToList(), brisage.Strategy);
        });

        Assert.Equal(["Glours Ring 50 % +46,119 K", "Royal Gobball Ring 100 % +7,149 K"], shown[..2]);
        Assert.Equal(["Vitality 325 191.13 5,734 K 264.75 7,943 K", "Strength 50 147.25 2,945 K 242.81 4,856 K"], lines);
        Assert.Equal("No focus", strategy);
        Assert.Equal(
            [
                "Coefficient: 100 %",
                "Runes without focus: 8,679 K",
                "Best: No focus → 8,679 K",
                "Craft 1,530 K, item bought 2,000 K: kept 1,530 K (crafted)",
                "Profit: 8,679 K − 1,530 K = 7,149 K",
                "ROI: 7,149 K ÷ 1,530 K = 467.25 %",
                "Break-even: 100 % × 1,530 K ÷ 8,679 K = 17.63 %",
            ],
            steps);
    }

    [Fact]
    public async Task AnItemWithoutCoefficientStaysSayingSoUnlessOnlyTheProfitableAreKept()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        var (row, issues, profitable) = await OnTheUIThreadAsync(() =>
        {
            var brisage = Brisage(new Localizer(Localizer.French));
            var missing = brisage.Rows.Single(row => row.ItemId == ProfitTestData.GloursRing);
            var issues = brisage.Summary;

            brisage.OnlyProfitable = true;

            return (missing, issues, brisage.Rows.Select(row => row.ItemId).ToList());
        });

        Assert.Equal("Manquant", row.Coefficient);
        Assert.True(row.IsMissingCoefficient);
        Assert.Equal("—", row.Profit);
        Assert.EndsWith("6 incomplets", issues, StringComparison.Ordinal);
        Assert.Equal([ProfitTestData.RoyalRing], profitable);
    }

    [Fact]
    public async Task ARuneWithoutPriceIsSaidAndAPriceTypedForItCompletesTheItem()
    {
        _data.Price(ProfitTestData.StrengthRune, _now, new LotPrice(1, 20));
        Import((ProfitTestData.RoyalRing, 100));

        var (before, after) = await OnTheUIThreadAsync(() =>
        {
            var brisage = Brisage(new Localizer(Localizer.English));
            var before = brisage.Rows.Single(row => row.ItemId == ProfitTestData.RoyalRing).Status;

            brisage.Select(ProfitTestData.RoyalRing);
            brisage.Lines[0].PriceText = "30";

            return (before, brisage.Rows.Single(row => row.ItemId == ProfitTestData.RoyalRing).Profit);
        });

        Assert.Equal("No price for Vit Rune", before);
        Assert.Equal("+7,149 K", after);
    }

    [Fact]
    public async Task ARollTypedOnALineChangesItsRunes()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        var revenue = await OnTheUIThreadAsync(() =>
        {
            var brisage = Brisage(new Localizer(Localizer.English));

            brisage.Select(ProfitTestData.RoyalRing);
            brisage.Lines[1].JetText = "60";

            return brisage.Rows.Single(row => row.ItemId == ProfitTestData.RoyalRing).Revenue;
        });

        // 3 × 60 × 195 ÷ 200 + 1 = 176.5 strength runes at 20: 3,530 K, with the vitality's 5,734 K.
        Assert.Equal("9,264 K", revenue);
    }

    [Fact]
    public async Task TheCsvHasAColumnForEachFigureAndARowForEachItemKept()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        var csv = await OnTheUIThreadAsync(() =>
        {
            var brisage = Brisage(new Localizer(Localizer.English));

            brisage.SortByCommand.Execute(BrisageSort.Name);

            return brisage.Csv();
        });

        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.Equal("Item id;Item;Lvl;Type;Server;Coefficient;Coefficient date;Without focus;Runes;Strategy;Craft cost;Item price;Acquisition;Profit;ROI;Break-even;Status", lines[0]);
        Assert.Equal(8, lines.Length);

        // An item whose profit is unknown goes after the others whatever the column.
        Assert.Equal("8107;Royal Gobball Ring;195;Ring;Dakal;100;2026-12-01T18:00:00.0000000+00:00;8679;8679;No focus;1530;2000;crafted;7149;467.2549;17.6288;", lines[1]);
        Assert.StartsWith("8109;Crackler Amulet;", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHarFileBringsItsCoefficientsAndTheAccessCookieAloneAsTheToken()
    {
        PriceTheRunes();

        // The browser's export: the request carries every cookie of the site; only the access cookie is the session.
        var har = JsonSerializer.Serialize(new
        {
            log = new
            {
                entries = new[]
                {
                    new
                    {
                        request = new
                        {
                            url = $"https://dofocus.fr/api/coefficients/by-server/Dakal?ids={ProfitTestData.RoyalRing}",
                            headers = new[] { new { name = "Cookie", value = $"g_state=gs-value; i18next=fr; o2s-chl=chl-value; __Host-dofocus-access={Token}" } },
                            cookies = new[] { new { name = "g_state", value = "gs-value" }, new { name = "o2s-chl", value = "chl-value" }, new { name = "__Host-dofocus-access", value = Token } },
                        },
                        response = new { status = 200, content = new { text = $$"""[{"itemId":{{ProfitTestData.RoyalRing}},"coefficient":100,"dateUpdated":"2026-12-01T18:00:00Z","revision":1}]""" } },
                    },
                },
            },
        });
        var path = _directory.Combine("dofocus.har");
        var store = new DofocusTokenStore(_directory.Combine(DofocusTokenStore.FileName));

        File.WriteAllText(path, har);

        var (status, token, tokenStatus, coefficient) = await OnTheUIThreadAsync(async () =>
        {
            var brisage = Brisage(new Localizer(Localizer.English), new BrisageOptions { Tokens = store });

            await brisage.ImportHarFileAsync(path);

            return (brisage.ImportStatus, brisage.TokenText, brisage.TokenStatus, brisage.Rows.Single(row => row.ItemId == ProfitTestData.RoyalRing).Coefficient);
        });

        Assert.Equal("1 new coefficients, 0 already known (Dakal). 1 of them in the current list. DoFocus token taken from the HAR.", status);
        Assert.Equal(Token, token);
        Assert.Equal(Token, store.Load());
        Assert.StartsWith("DoFocus token: taken from the HAR on ", tokenStatus, StringComparison.Ordinal);
        Assert.Equal("100 %", coefficient);
        Assert.Equal(HarCoefficientSource.SourceName, _coefficients.Find("Dakal", ProfitTestData.RoyalRing)!.Source);
    }

    [Fact]
    public async Task EachFetchButtonSaysWhyItDidNothing()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        var said = await OnTheUIThreadAsync(async () =>
        {
            var brisage = Brisage(new Localizer(Localizer.French));
            var said = new List<string>();

            await brisage.TestTokenCommand.ExecuteAsync(null);
            said.Add(brisage.ImportStatus);
            await brisage.FetchSelectedCommand.ExecuteAsync(null);
            said.Add(brisage.ImportStatus);
            brisage.TokenText = Token;
            brisage.Search = "aucun objet de ce nom";
            await brisage.TestTokenCommand.ExecuteAsync(null);
            said.Add(brisage.ImportStatus);
            await brisage.FetchFilteredCommand.ExecuteAsync(null);
            said.Add(brisage.ImportStatus);

            return said;
        });

        Assert.Equal(
            [
                "Aucun jeton DoFocus : importez un HAR enregistré sur dofocus.fr en étant connecté.",
                "Choisissez d'abord un objet dans la liste.",
                "La liste ne montre aucun objet à récupérer : élargissez les filtres.",
                "La liste ne montre aucun objet à récupérer : élargissez les filtres.",
            ],
            said);
    }

    [Fact]
    public async Task TheListedItemsAreFetchedLiveWithThePlayersSession()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        var asked = new List<string>();
        using var handler = new Answering(request =>
        {
            asked.Add(request.RequestUri!.Query);

            var ids = Uri.UnescapeDataString(request.RequestUri.Query.Split('=')[1]).Split(',');

            return (HttpStatusCode.OK, $"[{string.Join(',', ids.Select(id => $$"""{"itemId":{{id}},"coefficient":80,"dateUpdated":"2026-12-02T12:00:00Z","revision":2}"""))}]");
        });

        var status = await OnTheUIThreadAsync(async () =>
        {
            var brisage = Brisage(new Localizer(Localizer.English), new BrisageOptions { Http = new HttpMessageInvoker(handler) });

            brisage.TokenText = Token;
            await brisage.FetchFilteredCommand.ExecuteAsync(null);

            return brisage.ImportStatus;
        });

        Assert.Single(asked);
        Assert.Equal("7 new coefficients, 0 already known (Dakal). 7 of them in the current list.", status);
        Assert.Equal(DofocusCoefficientSource.SourceName, _coefficients.Find("Dakal", ProfitTestData.GloursRing)!.Source);
        Assert.Equal(80, _coefficients.Find("Dakal", ProfitTestData.RoyalRing)!.Value);
    }

    [Fact]
    public async Task AnExpiredSessionAsksForTheNewOneWithoutShowingIt()
    {
        PriceTheRunes();
        Import((ProfitTestData.RoyalRing, 100));

        using var handler = new Answering(_ => (HttpStatusCode.Unauthorized, $$"""{"error":"ACCESS_REQUIRED","token":"{{Token}}"}"""));

        var (expired, status, tokenStatus) = await OnTheUIThreadAsync(async () =>
        {
            var brisage = Brisage(new Localizer(Localizer.French), new BrisageOptions { Http = new HttpMessageInvoker(handler) });

            brisage.TokenText = Token;
            await brisage.FetchFilteredCommand.ExecuteAsync(null);

            return (brisage.IsTokenExpired, brisage.ImportStatus, brisage.TokenStatus);
        });

        Assert.True(expired);
        Assert.StartsWith("Jeton DoFocus expiré : réimportez un HAR.", status, StringComparison.Ordinal);
        Assert.Equal("Jeton DoFocus expiré : réimportez un HAR", tokenStatus);
        Assert.DoesNotContain(Token, status, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSessionIsKeptApartAndForgottenWithItsFile()
    {
        var store = new DofocusTokenStore(_directory.Combine(DofocusTokenStore.FileName));

        Assert.True(store.Save(Token));
        Assert.Equal(Token, new DofocusTokenStore(store.Path).Load());

        // On Windows the file holds the session encrypted for the player's account; elsewhere plain, and said so.
        Assert.Equal(OperatingSystem.IsWindows(), !Encoding.UTF8.GetString(File.ReadAllBytes(store.Path)).Contains(Token, StringComparison.Ordinal));

        Assert.True(store.Save(null));
        Assert.False(File.Exists(store.Path));
        Assert.Null(store.Load());
    }

    private sealed class Answering : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, (HttpStatusCode Status, string Body)> _answer;

        public Answering(Func<HttpRequestMessage, (HttpStatusCode Status, string Body)> answer)
        {
            _answer = answer;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = _answer(request);

            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
