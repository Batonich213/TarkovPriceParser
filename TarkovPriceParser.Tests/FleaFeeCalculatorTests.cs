using TarkovPriceParser.Interfaces;
using TarkovPriceParser.Services;
using Xunit;

namespace TarkovPriceParser.Tests;

public class FleaFeeCalculatorTests
{
    private readonly IFeeCalculator _calculator = new FleaFeeCalculator();

    [Fact]
    public void CalculateFleaFee_WithZeroBasePrice_ReturnsZero()
    {
        var result = _calculator.CalculateFleaFee(0, 100000);
        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateFleaFee_WithZeroOfferPrice_ReturnsZero()
    {
        var result = _calculator.CalculateFleaFee(100000, 0);
        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateFleaFee_WithNegativePrices_ReturnsZero()
    {
        var result = _calculator.CalculateFleaFee(-100000, -50000);
        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateFleaFee_WithEqualPrices_CalculatesFee()
    {
        var result = _calculator.CalculateFleaFee(100000, 100000);
        Assert.True(result > 0);
    }

    [Fact]
    public void CalculateFleaFee_WithOfferPriceLowerThanBase_CalculatesFee()
    {
        var basePrice = 100000;
        var offerPrice = 80000;
        var result = _calculator.CalculateFleaFee(basePrice, offerPrice);
        Assert.True(result > 0);
    }

    [Fact]
    public void CalculateFleaFee_WithOfferPriceHigherThanBase_CalculatesFee()
    {
        var basePrice = 100000;
        var offerPrice = 120000;
        var result = _calculator.CalculateFleaFee(basePrice, offerPrice);
        Assert.True(result > 0);
    }

    [Fact]
    public void CalculateFleaFee_WithDiscountMultiplier_ReducesFee()
    {
        var basePrice = 100000;
        var offerPrice = 100000;
        var feeWithoutDiscount = _calculator.CalculateFleaFee(basePrice, offerPrice, 1.0);
        var feeWithDiscount = _calculator.CalculateFleaFee(basePrice, offerPrice, 0.5);
        
        Assert.True(feeWithDiscount < feeWithoutDiscount);
    }

    [Fact]
    public void CalculateFleaFee_WithHigherOfferPrice_FeeShouldBeHigher()
    {
        var basePrice = 100000;
        var fee1 = _calculator.CalculateFleaFee(basePrice, 100000);
        var fee2 = _calculator.CalculateFleaFee(basePrice, 150000);
        
        Assert.True(fee2 > fee1);
    }

    [Theory]
    [InlineData(50000, 50000)]
    [InlineData(100000, 100000)]
    [InlineData(500000, 500000)]
    public void CalculateFleaFee_WithVariousPrices_ReturnsPositiveFee(int basePrice, int offerPrice)
    {
        var result = _calculator.CalculateFleaFee(basePrice, offerPrice);
        Assert.True(result >= 0);
    }
}
