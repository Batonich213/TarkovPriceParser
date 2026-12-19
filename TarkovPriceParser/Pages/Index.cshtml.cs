using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;

namespace TarkovPriceParser.Pages;

public class IndexModel(IFlipAnalyzerService flipAnalyzer) : FlipPageModelBase(flipAnalyzer)
{
    public override TarkovGameMode GameMode => TarkovGameMode.Pve;
}
