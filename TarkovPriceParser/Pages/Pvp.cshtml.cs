
using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Models;

namespace TarkovPriceParser.Pages;

public class PvpModel(IFlipAnalyzerService flipAnalyzer) : FlipPageModelBase(flipAnalyzer)
{
    public override TarkovGameMode GameMode => TarkovGameMode.Pvp;
}
