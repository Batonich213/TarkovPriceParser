namespace TarkovPriceParser.Infrastructure;

public class TarkovApiOptions
{
    public string BaseHost { get; set; } = "https://json.tarkov.dev";
    public int CacheDurationMinutes { get; set; } = 3;
    public Dictionary<string, string> Traders { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
