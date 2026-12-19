using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;

namespace TarkovPriceParser.Pages;

public abstract class FlipPageModelBase(IFlipAnalyzerService flipAnalyzer) : PageModel
{
    public abstract TarkovGameMode GameMode { get; }
    public IReadOnlyList<FlipOpportunity> Opportunities { get; private set; } = [];
    public int TotalFound { get; private set; }

    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public TradeLocation? BuyFrom { get; set; }
    [BindProperty(SupportsGet = true)] public TradeLocation? SellTo { get; set; }
    [BindProperty(SupportsGet = true)] public int MinProfit { get; set; } = 2000;
    [BindProperty(SupportsGet = true)] public bool HideTaskLocked { get; set; }
    [BindProperty(SupportsGet = true)] public bool HideBarters { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var filter = new FlipFilter(GameMode, Search, BuyFrom, SellTo, MinProfit, HideTaskLocked, HideBarters);
        var results = await flipAnalyzer.FindOpportunitiesAsync(filter, cancellationToken);
        TotalFound = results.Count;

        Opportunities = string.IsNullOrWhiteSpace(Search)
            ? results.Take(250).ToList()
            : results;
    }

    public IActionResult OnPostRefresh()
    {
        flipAnalyzer.RefreshPrices(GameMode);
        return RedirectToPage(new { Search, BuyFrom, SellTo, MinProfit, HideTaskLocked, HideBarters });
    }
}
