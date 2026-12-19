using System.Text.Json.Serialization;

namespace TarkovPriceParser.Models;

public enum TarkovGameMode { Pve, Pvp }
public enum FlipDirection { TraderToFlea, FleaToTrader }
public enum TradeLocation { Flea, Traders }

public record TaskUnlockInfo(string Name, string TraderName, int? MinPlayerLevel);

public record TraderOffer(
    [property: JsonPropertyName("trader")] string TraderId,
    [property: JsonPropertyName("priceRUB")] int PriceRUB,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("minTraderLevel")] int? MinTraderLevel,
    [property: JsonPropertyName("buyLimit")] int? BuyLimit,
    [property: JsonPropertyName("taskUnlock")] string? TaskUnlock,
    [property: JsonPropertyName("barter")] string? BarterId
)
{
    [JsonIgnore] public bool IsBarterFlag { get; init; }
    [JsonIgnore] public bool IsBarter => IsBarterFlag || !string.IsNullOrEmpty(BarterId);
    [JsonIgnore] public string TraderName { get; init; } = TraderId;
    [JsonIgnore] public TaskUnlockInfo? TaskInfo { get; init; }
}

public record TarkovItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("normalizedName")] string? NormalizedName,
    [property: JsonPropertyName("iconLink")] string? IconLink,
    [property: JsonPropertyName("basePrice")] int BasePrice,
    [property: JsonPropertyName("avg24hPrice")] int? Avg24hPrice,
    [property: JsonPropertyName("lastLowPrice")] int? LastLowPrice,
    [property: JsonPropertyName("low24hPrice")] int? Low24hPrice,
    [property: JsonPropertyName("high24hPrice")] int? High24hPrice,
    [property: JsonPropertyName("buyFromTrader")] List<TraderOffer>? BuyFromTrader,
    [property: JsonPropertyName("sellToTrader")] List<TraderOffer>? SellToTrader
);

public record FlipOpportunity(
    TarkovItem Item,
    FlipDirection Direction,
    TraderOffer? TraderOffer,
    int BuyPrice,
    int SellPrice,
    int Fee,
    int NetProfit,
    string? BulkEstimate = null
);

public record FlipFilter(
    TarkovGameMode GameMode = TarkovGameMode.Pve,
    string? SearchQuery = null,
    TradeLocation? BuyFrom = null,
    TradeLocation? SellTo = null,
    int MinProfit = 2000,
    bool HideTaskLocked = false,
    bool HideBarters = false
);
