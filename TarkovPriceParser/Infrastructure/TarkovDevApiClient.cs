using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.Text.Json;
using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;

namespace TarkovPriceParser.Infrastructure;

public class TarkovDevApiClient(HttpClient httpClient, IMemoryCache cache, ILogger<TarkovDevApiClient> logger, IOptions<TarkovApiOptions> options) : ITarkovApiClient
{
    private readonly TarkovApiOptions _options = options.Value;
    private static readonly SemaphoreSlim SyncLock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static string GetCacheKey(TarkovGameMode mode) => $"tarkov_items_v6_{mode}";

    public void InvalidateCache(TarkovGameMode mode) => cache.Remove(GetCacheKey(mode));

    public async Task<IReadOnlyList<TarkovItem>> GetItemsAsync(TarkovGameMode mode, CancellationToken cancellationToken = default)
    {
        string cacheKey = GetCacheKey(mode);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<TarkovItem>? cached) && cached is not null)
            return cached;

        await SyncLock.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(cacheKey, out cached) && cached is not null)
                return cached;

            string apiMode = mode == TarkovGameMode.Pvp ? "regular" : "pve";
            var itemsTask = DownloadItemsAsync($"{_options.BaseHost}/{apiMode}/items", CancellationToken.None);
            var bartersTask = DownloadBartersAsync($"{_options.BaseHost}/{apiMode}/barters", CancellationToken.None);
            var itemsRuTask = DownloadNamesMapAsync($"{_options.BaseHost}/{apiMode}/items_ru", CancellationToken.None);
            var tradersRuTask = DownloadNamesMapAsync($"{_options.BaseHost}/{apiMode}/traders_ru", CancellationToken.None);
            var tasksDataTask = DownloadTasksMetaAsync($"{_options.BaseHost}/{apiMode}/tasks", CancellationToken.None);
            var tasksRuTask = DownloadNamesMapAsync($"{_options.BaseHost}/{apiMode}/tasks_ru", CancellationToken.None);

            await Task.WhenAll(itemsTask, bartersTask, itemsRuTask, tradersRuTask, tasksDataTask, tasksRuTask);

            var itemsList = await itemsTask;
            if (itemsList.Count == 0) return [];

            var bartersMap = BuildBartersMap(itemsList, await bartersTask);


            var itemsRu = await itemsRuTask;
            var tradersRu = await tradersRuTask;
            var tasksMeta = await tasksDataTask;
            var tasksRu = await tasksRuTask;

            foreach (var kv in _options.Traders)
                tradersRu.TryAdd(kv.Key, kv.Value);

            var result = itemsList.Select(item =>
            {
                string displayName = itemsRu.TryGetValue(item.Id, out var ruName)
                    ? ruName
                    : FormatFallbackName(item.NormalizedName ?? item.Name);
                var combinedBuy = new List<TraderOffer>();
                if (item.BuyFromTrader is not null) combinedBuy.AddRange(item.BuyFromTrader);
                if (bartersMap.TryGetValue(item.Id, out var itemBarters)) combinedBuy.AddRange(itemBarters);
                var mappedBuy = combinedBuy.Select(b =>
                {
                    string traderName = tradersRu.GetValueOrDefault(b.TraderId, b.TraderId);
                    TaskUnlockInfo? taskInfo = null;

                    if (!string.IsNullOrEmpty(b.TaskUnlock))
                    {
                        tasksMeta.TryGetValue(b.TaskUnlock, out var meta);
                        string tName = (!string.IsNullOrEmpty(meta.Name) ? tasksRu.GetValueOrDefault(meta.Name) : null)
                                       ?? tasksRu.GetValueOrDefault(b.TaskUnlock)
                                       ?? tasksRu.GetValueOrDefault($"{b.TaskUnlock} name")
                                       ?? meta.Name
                                       ?? "Квестовый предмет";

                        string giver = !string.IsNullOrEmpty(meta.TraderId)
                            ? tradersRu.GetValueOrDefault(meta.TraderId, traderName)
                            : traderName;

                        taskInfo = new TaskUnlockInfo(tName, giver, meta.MinPlayerLevel);
                    }

                    return b with { TraderName = traderName, TaskInfo = taskInfo };
                }).ToList();

                var mappedSell = item.SellToTrader?
                    .Select(s => s with { TraderName = tradersRu.GetValueOrDefault(s.TraderId, s.TraderId) })
                    .ToList();

                return item with { Name = displayName, BuyFromTrader = mappedBuy, SellToTrader = mappedSell };
            }).ToList();

            cache.Set(cacheKey, (IReadOnlyList<TarkovItem>)result, TimeSpan.FromMinutes(_options.CacheDurationMinutes));
            return result;
        }
        finally
        {
            SyncLock.Release();
        }
    }
    private async Task<List<JsonElement>> DownloadBartersAsync(string url, CancellationToken ct)
    {
        var list = new List<JsonElement>();
        try
        {
            string rawJson = await httpClient.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var dataEl))
                root = dataEl;

            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in root.EnumerateArray()) list.Add(el.Clone());
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                // Ищем свойство "barters" или любое другое свойство-массив/словарь внутри data
                JsonElement target = default;
                if (root.TryGetProperty("barters", out var bEl))
                    target = bEl;
                else
                    target = root.EnumerateObject()
                        .FirstOrDefault(p => p.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                        .Value;

                if (target.ValueKind == JsonValueKind.Array)
                    foreach (var el in target.EnumerateArray()) list.Add(el.Clone());
                else if (target.ValueKind == JsonValueKind.Object)
                    foreach (var prop in target.EnumerateObject()) list.Add(prop.Value.Clone());
            }

            if (list.Count == 0)
                logger.LogWarning("Бартеры пусты. Начало ответа {Url}: {Sample}", url, rawJson[..Math.Min(300, rawJson.Length)]);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Ошибка загрузки бартеров из {Url}", url); }
        return list;
    }




    private Dictionary<string, List<TraderOffer>> BuildBartersMap(List<TarkovItem> items, List<JsonElement> barters)
    {
        var priceMap = items.ToDictionary(x => x.Id, x => x.LastLowPrice ?? x.Avg24hPrice ?? x.BasePrice, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, List<TraderOffer>>(StringComparer.OrdinalIgnoreCase);

        foreach (var el in barters)
        {
            if (el.ValueKind != JsonValueKind.Object) continue;

            string id = el.TryGetProperty("id", out var idP) ? idP.GetString() ?? "" : "";
            string trader = el.TryGetProperty("trader", out var trP) ? trP.GetString() ?? "" : "";
            int? level = el.TryGetProperty("minTraderLevel", out var lvP) && lvP.ValueKind == JsonValueKind.Number ? lvP.GetInt32() : null;
            int? limit = el.TryGetProperty("buyLimit", out var blP) && blP.ValueKind == JsonValueKind.Number ? blP.GetInt32() : null;
            string? task = el.TryGetProperty("taskUnlock", out var tuP) && tuP.ValueKind == JsonValueKind.String ? tuP.GetString() : null;

            if (!el.TryGetProperty("requiredItems", out var reqs) || reqs.ValueKind != JsonValueKind.Array) continue;
            if (!el.TryGetProperty("offeredItem", out var offered) || offered.ValueKind != JsonValueKind.Object) continue;

            int totalCost = 0;
            foreach (var r in reqs.EnumerateArray())
            {
                string reqId = r.TryGetProperty("item", out var iP) ? iP.GetString() ?? "" : "";
                int count = r.TryGetProperty("count", out var cP) && cP.ValueKind == JsonValueKind.Number ? (int)Math.Ceiling(cP.GetDouble()) : 1;
                if (!string.IsNullOrEmpty(reqId) && priceMap.TryGetValue(reqId, out int p) && p > 0)
                    totalCost += p * count;
            }

            string rewId = offered.TryGetProperty("item", out var rewP) ? rewP.GetString() ?? "" : "";
            int rewCount = offered.TryGetProperty("count", out var rewCP) && rewCP.ValueKind == JsonValueKind.Number ? (int)Math.Ceiling(rewCP.GetDouble()) : 1;
            if (string.IsNullOrEmpty(rewId)) continue;

            int unitCost = totalCost > 0 ? totalCost / Math.Max(1, rewCount) : 1;
            var offer = new TraderOffer(trader, unitCost, null, level, limit, task, id) { IsBarterFlag = true };

            if (!result.TryGetValue(rewId, out var list)) result[rewId] = list = [];
            list.Add(offer);
        }

        logger.LogInformation("Загружено бартеров: {RawCount}, сматчено предметов: {MatchedCount}", barters.Count, result.Count);
        return result;
    }




    private async Task<List<TarkovItem>> DownloadItemsAsync(string url, CancellationToken ct)
    {
        try
        {
            await using var stream = await httpClient.GetStreamAsync(url, ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var dataElement))
                root = dataElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("items", out var itemsElement) && itemsElement.ValueKind == JsonValueKind.Object)
            {
                var list = new List<TarkovItem>();
                foreach (var prop in itemsElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                    var item = prop.Value.Deserialize<TarkovItem>(JsonOptions);
                    if (item is not null)
                        list.Add(string.IsNullOrEmpty(item.Id) ? item with { Id = prop.Name } : item);
                }
                return list;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка или таймаут при скачивании предметов из {Url}", url);
        }
        return [];
    }

    private async Task<Dictionary<string, string>> DownloadNamesMapAsync(string url, CancellationToken ct)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            await using var stream = await httpClient.GetStreamAsync(url, ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            ExtractNamesRecursive(doc.RootElement, result);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Ошибка загрузки переводов из {Url}", url); }
        return result;
    }

    private async Task<Dictionary<string, (string Name, string TraderId, int? MinPlayerLevel)>> DownloadTasksMetaAsync(string url, CancellationToken ct)
    {
        var result = new Dictionary<string, (string, string, int?)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            await using var stream = await httpClient.GetStreamAsync(url, ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var dataElement))
                root = dataElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("tasks", out var tasksElement) && tasksElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in tasksElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind != JsonValueKind.Object) continue;

                    string fallbackName = prop.Value.TryGetProperty("name", out var nProp) && nProp.ValueKind == JsonValueKind.String
                        ? nProp.GetString() ?? prop.Name
                        : prop.Name;

                    string traderId = prop.Value.TryGetProperty("trader", out var tProp) && tProp.ValueKind == JsonValueKind.String
                        ? tProp.GetString() ?? ""
                        : "";

                    int? minLvl = prop.Value.TryGetProperty("minPlayerLevel", out var lProp) && lProp.ValueKind == JsonValueKind.Number
                        ? lProp.GetInt32()
                        : null;

                    result[prop.Name] = (fallbackName, traderId, minLvl);
                }
            }
        }
        catch (Exception ex) { logger.LogWarning(ex, "Ошибка загрузки квестов из {Url}", url); }
        return result;
    }

    private static void ExtractNamesRecursive(JsonElement element, Dictionary<string, string> result)
    {
        if (element.ValueKind != JsonValueKind.Object) return;

        foreach (var prop in element.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.String &&
                prop.Value.GetString() is string directStr &&
                !string.IsNullOrWhiteSpace(directStr))
            {
                result[prop.Name] = directStr;
            }
            else if (prop.Value.ValueKind == JsonValueKind.Object)
            {
                if (prop.Value.TryGetProperty("name", out var nameProp) &&
                    nameProp.ValueKind == JsonValueKind.String &&
                    nameProp.GetString() is string nestedName &&
                    !string.IsNullOrWhiteSpace(nestedName))
                {
                    result[prop.Name] = nestedName;
                }
                else
                {
                    ExtractNamesRecursive(prop.Value, result);
                }
            }
        }
    }
    private static string FormatFallbackName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        var clean = raw.Replace('-', ' ');
        return char.ToUpper(clean[0]) + clean[1..];
    }
}
