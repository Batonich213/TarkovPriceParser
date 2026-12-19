using TarkovPriceParser.Models;

namespace TarkovPriceParser.Interfaces;

public interface IFlipAnalyzerService
{
    Task<IReadOnlyList<FlipOpportunity>> FindOpportunitiesAsync(FlipFilter filter, CancellationToken cancellationToken = default);
    void RefreshPrices(TarkovGameMode mode);
}
