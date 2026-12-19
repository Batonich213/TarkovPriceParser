using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;

namespace TarkovPriceParser.Services;

public class FlipAnalyzerService(ITarkovApiClient apiClient, IFeeCalculator feeCalculator) : IFlipAnalyzerService
{
    public void RefreshPrices(TarkovGameMode mode) => apiClient.InvalidateCache(mode);

    public async Task<IReadOnlyList<FlipOpportunity>> FindOpportunitiesAsync(FlipFilter filter, CancellationToken cancellationToken = default)
    {
        var items = await apiClient.GetItemsAsync(filter.GameMode, cancellationToken);
        bool isSearching = !string.IsNullOrWhiteSpace(filter.SearchQuery);

        IEnumerable<TarkovItem> sourceItems = isSearching
            ? items.Where(x => x.Name.Contains(filter.SearchQuery!, StringComparison.OrdinalIgnoreCase))
            : items;

        int effectiveMinProfit = isSearching ? int.MinValue : filter.MinProfit;

        bool checkTraderToFlea = filter.BuyFrom is null or TradeLocation.Traders
                                 && filter.SellTo is null or TradeLocation.Flea;

        bool checkFleaToTrader = filter.BuyFrom is null or TradeLocation.Flea
                                 && filter.SellTo is null or TradeLocation.Traders;

        var opportunities = new List<FlipOpportunity>();

        foreach (var item in sourceItems)
        {
            int avgPrice = item.Avg24hPrice ?? 0;
            int lastLow = item.LastLowPrice ?? avgPrice;

            int baseFleaPrice = avgPrice > 0 ? avgPrice : lastLow;
            if (baseFleaPrice <= 0) continue;

            if (checkTraderToFlea)
            {
                int sellPrice = (avgPrice > 0 && lastLow > 0) ? Math.Min(lastLow, avgPrice) : baseFleaPrice;
                var op = EvaluateTraderToFlea(item, sellPrice, effectiveMinProfit, filter.HideTaskLocked, filter.HideBarters);
                if (op != null) opportunities.Add(op);
            }

            if (checkFleaToTrader && (isSearching || avgPrice <= 0 || lastLow >= avgPrice * 0.75))
            {
                int buyPrice = lastLow > 0 ? lastLow : avgPrice;
                var op = EvaluateFleaToTrader(item, buyPrice, avgPrice, effectiveMinProfit);
                if (op != null) opportunities.Add(op);
            }
        }

        return opportunities
            .OrderByDescending(x => x.NetProfit)
            .ToList();
    }

    private FlipOpportunity? EvaluateTraderToFlea(TarkovItem item, int fleaPrice, int minProfit, bool hideTaskLocked, bool hideBarters)
    {
        var offers = item.BuyFromTrader?.Where(b => b.PriceRUB > 0) ?? [];
        if (hideTaskLocked) offers = offers.Where(b => string.IsNullOrEmpty(b.TaskUnlock));
        if (hideBarters) offers = offers.Where(b => !b.IsBarter);

        var bestBuy = offers.OrderBy(b => b.PriceRUB).FirstOrDefault();
        if (bestBuy is null) return null;

        int fee = feeCalculator.CalculateFleaFee(item.BasePrice, fleaPrice);
        int profit = fleaPrice - bestBuy.PriceRUB - fee;
        if (profit < minProfit) return null;

        return new FlipOpportunity(item, FlipDirection.TraderToFlea, bestBuy, bestBuy.PriceRUB, fleaPrice, fee, profit);
    }

    private static FlipOpportunity? EvaluateFleaToTrader(TarkovItem item, int buyPrice, int avgPrice, int minProfit)
    {
        var bestSell = item.SellToTrader?
            .Where(s => s.PriceRUB > 0)
            .OrderByDescending(s => s.PriceRUB)
            .FirstOrDefault();

        if (bestSell is null) return null;

        int profit = bestSell.PriceRUB - buyPrice;
        if (profit < minProfit) return null;

        string bulkHint = EstimateBulkVolume(bestSell.PriceRUB, buyPrice, avgPrice, item.High24hPrice ?? avgPrice);

        return new FlipOpportunity(item, FlipDirection.FleaToTrader, bestSell, buyPrice, bestSell.PriceRUB, 0, profit, bulkHint);
    }

    private static string EstimateBulkVolume(int maxTraderSellPrice, int lastLow, int avg24h, int high24h)
    {
        if (avg24h <= 0) return "—";
        if (high24h <= maxTraderSellPrice) return "~15+ шт. (весь рынок ниже скупа)";
        if (avg24h < maxTraderSellPrice) return "~5–15 шт. (ниже средней 24ч)";
        if (lastLow < maxTraderSellPrice) return "~1–3 шт. (единичные лоты)";
        return "В минус";
    }
}
