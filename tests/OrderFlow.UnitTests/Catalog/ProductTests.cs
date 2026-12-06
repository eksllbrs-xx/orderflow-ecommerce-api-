using OrderFlow.Domain.Catalog;
using OrderFlow.Domain.Errors;

namespace OrderFlow.UnitTests.Catalog;

public class ProductTests
{
    private static readonly DateTime Now = new(2027, 1, 10, 3, 0, 0, DateTimeKind.Utc);

    private static Product NewProduct(string sku = "mug-001", decimal price = 349.50m, int stock = 10) =>
        new(sku, "  Coffee mug ", "  Stoneware, 350 ml ", " Kitchen ", price, stock, Now);

    [Fact]
    public void A_new_product_is_active_and_normalised()
    {
        var product = NewProduct();

        Assert.Equal("MUG-001", product.Sku);
        Assert.Equal("Coffee mug", product.Name);
        Assert.Equal("Stoneware, 350 ml", product.Description);
        Assert.Equal("Kitchen", product.Category);
        Assert.Equal(349.50m, product.Price);
        Assert.Equal(10, product.StockOnHand);
        Assert.True(product.IsActive);
        Assert.Equal(Now, product.UpdatedUtc);
    }

    [Theory]
    [InlineData("ab")]                                // too short
    [InlineData("-MUG")]                              // must start with a letter or digit
    [InlineData("MUG 001")]                           // no spaces
    [InlineData("MUG_001")]                           // no underscores
    [InlineData("A23456789012345678901234567890123")] // 33 characters
    public void Invalid_skus_are_rejected(string sku)
    {
        var error = Assert.Throws<DomainValidationException>(() => NewProduct(sku: sku));
        Assert.Contains("sku", error.Errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.005)]    // three decimals
    [InlineData(1000000.01)]
    public void Invalid_prices_are_rejected(decimal price)
    {
        var error = Assert.Throws<DomainValidationException>(() => NewProduct(price: price));
        Assert.Contains("price", error.Errors.Keys);
    }

    [Fact]
    public void All_problems_are_reported_together()
    {
        var error = Assert.Throws<DomainValidationException>(() => new Product("x", " ", null, "", -5m, -1, Now));

        Assert.Equal(["category", "name", "price", "sku", "stockOnHand"], error.Errors.Keys.Order());
    }

    [Fact]
    public void Update_changes_details_and_can_deactivate()
    {
        var product = NewProduct();
        var later = Now.AddHours(1);

        product.Update("Travel mug", null, "Outdoor", 499m, isActive: false, later);

        Assert.Equal("Travel mug", product.Name);
        Assert.Null(product.Description);
        Assert.Equal("Outdoor", product.Category);
        Assert.Equal(499m, product.Price);
        Assert.False(product.IsActive);
        Assert.Equal(later, product.UpdatedUtc);
        Assert.Equal("MUG-001", product.Sku); // SKU never changes
    }

    [Fact]
    public void An_invalid_update_changes_nothing()
    {
        var product = NewProduct();

        Assert.Throws<DomainValidationException>(() => product.Update("Mug", null, "Kitchen", 0m, true, Now.AddHours(1)));

        Assert.Equal("Coffee mug", product.Name);
        Assert.Equal(349.50m, product.Price);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_001)]
    [InlineData(-1_000_001)]
    public void Stock_adjustments_must_be_non_zero_and_bounded(int delta) =>
        Assert.Throws<DomainValidationException>(() => Product.ValidateStockAdjustment(delta));
}
