using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Selling;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Selling;

/// <summary>The seller's profile: its items, each with a floor, its lots and its stock, and its checks (D687).</summary>
public sealed class SellerModuleTests
{
    private static ActivityDefinition Seller()
    {
        var services = new ServiceCollection();

        SellerModule.Register(services);

        return Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
    }

    [Fact]
    public void TheSellerIsNamedInFrenchPlaysInTheOpenMarketplaceAndAsksItsItemsAndChecks()
    {
        var seller = Seller();

        Assert.Equal(SellerModule.ActivityId, seller.Id);
        Assert.Equal("Vendeur", seller.Name.In(CultureInfo.GetCultureInfo("fr")));
        Assert.True(seller.PlaysInOpenDialog);
        Assert.Equal([nameof(SellerSettings.Items), nameof(SellerSettings.CheckSeconds), nameof(SellerSettings.MostChangesPerHour)], seller.Settings.All.Select(setting => setting.Key));
        Assert.Equal((20, 6), (new SellerSettings().CheckSeconds, new SellerSettings().MostChangesPerHour));
    }

    [Fact]
    public void AProfileIsReadBackWithEachItemsFloorLotsAndStock()
    {
        var settings = Seller().Settings;
        var sales = new[] { new ItemSale(27_735, 2_650, ItemSaleLots.Hundred, true, 30), new ItemSale(TestReferences.Ash, 12, ItemSaleLots.One | ItemSaleLots.Ten, false, 5) };
        var written = settings.Write(new SellerSettings { Items = sales, CheckSeconds = 5, MostChangesPerHour = 3 });
        var reading = settings.Read(written);
        var read = Assert.IsType<SellerSettings>(reading.Settings);

        Assert.Empty(reading.Reset);
        Assert.Equal(sales, read.Items);
        Assert.Equal((5, 3), (read.CheckSeconds, read.MostChangesPerHour));
    }

    [Fact]
    public void AProfileSavedBeforeTheStockAndItsLotsLoadsWithTheirDefaults()
    {
        var reading = Seller().Settings.Read("""{"Items":[{"item":27735,"floor":2650}],"CheckSeconds":30}""");
        var read = Assert.IsType<SellerSettings>(reading.Settings);

        Assert.Empty(reading.Reset);
        Assert.Equal([new ItemSale(27_735, 2_650, ItemSaleLots.One | ItemSaleLots.Ten | ItemSaleLots.Hundred, false, ItemSale.DefaultMostLots)], read.Items);
        Assert.Equal((30, 6), (read.CheckSeconds, read.MostChangesPerHour));
    }

    [Fact]
    public void AnItemWithNoFloorTwiceOrUnknownIsRefused()
    {
        var settings = Seller().Settings;
        var game = TestReferences.Game();

        Assert.Contains(settings.Check(new SellerSettings(), game), problem => problem.Kind is SettingProblemKind.Required);
        Assert.Contains(settings.Check(new SellerSettings { Items = [new ItemSale(TestReferences.Ash, 0, ItemSaleLots.Ten, false, 5)] }, game), problem => problem.Kind is SettingProblemKind.OutOfRange);
        Assert.Contains(settings.Check(new SellerSettings { Items = [new ItemSale(TestReferences.Ash, 10, ItemSaleLots.None, false, 5)] }, game), problem => problem.Kind is SettingProblemKind.OutOfRange);
        Assert.Contains(settings.Check(new SellerSettings { Items = [new ItemSale(TestReferences.Ash, 10, ItemSaleLots.Ten, false, 5), new ItemSale(TestReferences.Ash, 20, ItemSaleLots.One, false, 5)] }, game), problem => problem.Kind is SettingProblemKind.Repeated);
        Assert.Contains(settings.Check(new SellerSettings { Items = [new ItemSale(9_999, 10, ItemSaleLots.Ten, false, 5)] }, game), problem => problem.Kind is SettingProblemKind.Unknown);
        Assert.Empty(settings.Check(new SellerSettings { Items = [new ItemSale(TestReferences.Ash, 10, ItemSaleLots.Ten, true, 5)] }, game));
    }

    [Fact]
    public void ALotSizeThisVersionDoesNotKnowIsDroppedAndReported()
    {
        var reading = Seller().Settings.Read("""{"Items":[{"item":27735,"floor":2650,"lots":[100,1000]}]}""");
        var read = Assert.IsType<SellerSettings>(reading.Settings);

        Assert.Equal(ItemSaleLots.Hundred, Assert.Single(read.Items).Lots);
        Assert.Contains(reading.Reset, setting => setting.Key == nameof(SellerSettings.Items));
    }
}
