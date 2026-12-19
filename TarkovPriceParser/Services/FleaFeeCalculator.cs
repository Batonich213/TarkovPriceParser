using TarkovPriceParser.Interfaces;

namespace TarkovPriceParser.Services;

public class FleaFeeCalculator : IFeeCalculator
{
    public int CalculateFleaFee(int basePrice, int offerPrice, double discountMultiplier = 1.0)
    {
        if (basePrice <= 0 || offerPrice <= 0) return 0;

        double p0 = Math.Log10((double)basePrice / offerPrice);
        double pr = Math.Log10((double)offerPrice / basePrice);

        if (offerPrice < basePrice) p0 = Math.Pow(p0, 1.08);
        if (offerPrice >= basePrice) pr = Math.Pow(pr, 1.08);

        double rawFee = basePrice * 0.05 * Math.Pow(4, p0) + offerPrice * 0.05 * Math.Pow(4, pr);
        return (int)Math.Round(rawFee * discountMultiplier);
    }
}
