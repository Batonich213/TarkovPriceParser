using Moq;
using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;
using TarkovPriceParser.Services;
using Xunit;

namespace TarkovPriceParser.Tests;

public class FlipAnalyzerServiceTests
{
    private readonly Mock<ITarkovApiClient> _mockApiClient;
    private readonly Mock<IFeeCalculator> _mockFeeCalculator;
    private readonly FlipAnalyzerService _service;

    public FlipAnalyzerServiceTests()
    {
        _mockApiClient = new Mock<ITarkovApiClient>();
        _mockFeeCalculator = new Mock<IFeeCalculator>();
        _service = new FlipAnalyzerService(_mockApiClient.Object, _mockFeeCalculator.Object);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithEmptyItems_ReturnsEmptyList()
    {
        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<TarkovItem>());

        var filter = new FlipFilter();
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithSearchQuery_FiltersItems()
    {
        var items = new List<TarkovItem>
        {
            CreateItem("item1", "Амmo 5.45x39", 1000, 1200),
            CreateItem("item2", "Weapon AK-74", 50000, 55000),
            CreateItem("item3", "Ammo 7.62x39", 800, 900)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(SearchQuery: "Ammo");
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.Equal(2, result.Count);
        Assert.All(result, x => Assert.Contains("Ammo", x.Item.Name));
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithMinProfitFilter_ExcludesLowProfitFlips()
    {
        var items = new List<TarkovItem>
        {
            CreateItemWithTraderOffer("item1", "Item1", 1000, 1200, 1100, 500)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(MinProfit: 10000);
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithValidTraderToFleaFlip_ReturnsOpportunity()
    {
        var items = new List<TarkovItem>
        {
            CreateItemWithTraderOffer("item1", "Item1", 1000, 1200, 1100, 500)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(MinProfit: 100);
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.NotEmpty(result);
        Assert.Single(result);
        Assert.Equal(FlipDirection.TraderToFlea, result[0].Direction);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithHideTaskLocked_ExcludesTaskLockedOffers()
    {
        var items = new List<TarkovItem>
        {
            CreateItemWithTaskLockedOffer("item1", "Item1", 1000, 1200, 1100, 500)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(MinProfit: 100, HideTaskLocked: true);
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_WithHideBarters_ExcludesBarterOffers()
    {
        var items = new List<TarkovItem>
        {
            CreateItemWithBarterOffer("item1", "Item1", 1000, 1200, 1100, 500)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(MinProfit: 100, HideBarters: true);
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.Empty(result);
    }

    [Fact]
    public async Task FindOpportunitiesAsync_ResultsSortedByProfit_HighestFirst()
    {
        var items = new List<TarkovItem>
        {
            CreateItemWithTraderOffer("item1", "Item1", 1000, 1200, 1100, 500),
            CreateItemWithTraderOffer("item2", "Item2", 1000, 1500, 1400, 200)
        };

        _mockApiClient.Setup(x => x.GetItemsAsync(It.IsAny<TarkovGameMode>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(items);

        _mockFeeCalculator.Setup(x => x.CalculateFleaFee(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<double>()))
            .Returns(100);

        var filter = new FlipFilter(MinProfit: 0);
        var result = await _service.FindOpportunitiesAsync(filter);

        Assert.True(result[0].NetProfit >= result[1].NetProfit);
    }

    [Fact]
    public void RefreshPrices_CallsInvalidateCache()
    {
        _service.RefreshPrices(TarkovGameMode.Pve);

        _mockApiClient.Verify(x => x.InvalidateCache(TarkovGameMode.Pve), Times.Once);
    }

    private static TarkovItem CreateItem(string id, string name, int basePrice, int avg24h)
    {
        return new TarkovItem(
            Id: id,
            Name: name,
            NormalizedName: name.ToLower(),
            IconLink: null,
            BasePrice: basePrice,
            Avg24hPrice: avg24h,
            LastLowPrice: avg24h - 100,
            Low24hPrice: avg24h - 200,
            High24hPrice: avg24h + 200,
            BuyFromTrader: null,
            SellToTrader: null
        );
    }

    private static TarkovItem CreateItemWithTraderOffer(string id, string name, int basePrice, int avg24h, int traderPrice, int minProfit)
    {
        var offer = new TraderOffer(
            TraderId: "trader1",
            PriceRUB: traderPrice,
            Currency: "RUB",
            MinTraderLevel: 1,
            BuyLimit: null,
            TaskUnlock: null,
            BarterId: null
        ) { TraderName = "Trader" };

        return new TarkovItem(
            Id: id,
            Name: name,
            NormalizedName: name.ToLower(),
            IconLink: null,
            BasePrice: basePrice,
            Avg24hPrice: avg24h,
            LastLowPrice: avg24h - 100,
            Low24hPrice: avg24h - 200,
            High24hPrice: avg24h + 200,
            BuyFromTrader: new List<TraderOffer> { offer },
            SellToTrader: null
        );
    }

    private static TarkovItem CreateItemWithTaskLockedOffer(string id, string name, int basePrice, int avg24h, int traderPrice, int minProfit)
    {
        var offer = new TraderOffer(
            TraderId: "trader1",
            PriceRUB: traderPrice,
            Currency: "RUB",
            MinTraderLevel: 1,
            BuyLimit: null,
            TaskUnlock: "task123",
            BarterId: null
        ) { TraderName = "Trader" };

        return new TarkovItem(
            Id: id,
            Name: name,
            NormalizedName: name.ToLower(),
            IconLink: null,
            BasePrice: basePrice,
            Avg24hPrice: avg24h,
            LastLowPrice: avg24h - 100,
            Low24hPrice: avg24h - 200,
            High24hPrice: avg24h + 200,
            BuyFromTrader: new List<TraderOffer> { offer },
            SellToTrader: null
        );
    }

    private static TarkovItem CreateItemWithBarterOffer(string id, string name, int basePrice, int avg24h, int traderPrice, int minProfit)
    {
        var offer = new TraderOffer(
            TraderId: "trader1",
            PriceRUB: traderPrice,
            Currency: "RUB",
            MinTraderLevel: 1,
            BuyLimit: null,
            TaskUnlock: null,
            BarterId: "barter123"
        ) { TraderName = "Trader", IsBarterFlag = true };

        return new TarkovItem(
            Id: id,
            Name: name,
            NormalizedName: name.ToLower(),
            IconLink: null,
            BasePrice: basePrice,
            Avg24hPrice: avg24h,
            LastLowPrice: avg24h - 100,
            Low24hPrice: avg24h - 200,
            High24hPrice: avg24h + 200,
            BuyFromTrader: new List<TraderOffer> { offer },
            SellToTrader: null
        );
    }
}
