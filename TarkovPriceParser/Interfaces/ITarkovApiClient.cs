using TarkovPriceParser.Models;

namespace TarkovPriceParser.Interfaces;

public interface ITarkovApiClient
{
    Task<IReadOnlyList<TarkovItem>> GetItemsAsync(TarkovGameMode mode, CancellationToken cancellationToken = default);
    void InvalidateCache(TarkovGameMode mode);
}
