namespace TarkovPriceParser.Interfaces;

public interface IFeeCalculator
{
    int CalculateFleaFee(int basePrice, int offerPrice, double discountMultiplier = 1.0);
}
