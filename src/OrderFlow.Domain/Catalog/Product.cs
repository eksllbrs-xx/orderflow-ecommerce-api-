using System.Text.RegularExpressions;
using OrderFlow.Domain.Errors;

namespace OrderFlow.Domain.Catalog;

/// <summary>
/// Something the shop sells. Prices are in Philippine pesos (PHP) with at most two decimals.
/// Stock is changed only through single atomic SQL statements (ADR-002), never by
/// read-modify-write in memory, so this class validates stock changes but does not apply them.
/// </summary>
public sealed partial class Product
{
    public const int SkuMaxLength = 32;
    public const int NameMaxLength = 120;
    public const int DescriptionMaxLength = 2000;
    public const int CategoryMaxLength = 50;
    public const decimal MaxPrice = 1_000_000m;
    public const int MaxStock = 1_000_000;

    // Required by EF Core.
    private Product()
    {
    }

    public Product(string sku, string name, string? description, string category, decimal price, int stockOnHand, DateTime createdUtc)
    {
        var errors = new Dictionary<string, string[]>();
        var normalizedSku = NormalizeSku(sku);
        if (!SkuPattern().IsMatch(normalizedSku))
        {
            errors["sku"] = [$"Use 3–{SkuMaxLength} letters, digits or hyphens, starting with a letter or digit."];
        }

        if (stockOnHand is < 0 or > MaxStock)
        {
            errors["stockOnHand"] = [$"Stock must be between 0 and {MaxStock:N0}."];
        }

        Validate(name, category, price, errors);
        ThrowIfAny(errors);

        Id = Guid.CreateVersion7(createdUtc);
        Sku = normalizedSku;
        StockOnHand = stockOnHand;
        IsActive = true;
        CreatedUtc = createdUtc;
        Apply(name, description, category, price, createdUtc);
    }

    public Guid Id { get; private set; }

    /// <summary>Stock-keeping unit, stored upper-case. Unique and never changes.</summary>
    public string Sku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string Category { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public int StockOnHand { get; private set; }

    /// <summary>Inactive products are hidden from customers and cannot be added to carts.</summary>
    public bool IsActive { get; private set; }

    public DateTime CreatedUtc { get; private set; }

    public DateTime UpdatedUtc { get; private set; }

    public static string NormalizeSku(string sku) => (sku ?? string.Empty).Trim().ToUpperInvariant();

    public void Update(string name, string? description, string category, decimal price, bool isActive, DateTime nowUtc)
    {
        var errors = new Dictionary<string, string[]>();
        Validate(name, category, price, errors);
        ThrowIfAny(errors);

        IsActive = isActive;
        Apply(name, description, category, price, nowUtc);
    }

    /// <summary>Checks a manual stock adjustment (delivery, write-off, stock count) before it is applied in SQL.</summary>
    public static void ValidateStockAdjustment(int delta)
    {
        if (delta == 0 || Math.Abs(delta) > MaxStock)
        {
            throw new DomainValidationException("delta", $"Adjust by a non-zero amount of at most {MaxStock:N0} units.");
        }
    }

    private void Apply(string name, string? description, string category, decimal price, DateTime nowUtc)
    {
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Category = category.Trim();
        Price = price;
        UpdatedUtc = nowUtc;
    }

    private static void Validate(string name, string category, decimal price, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > NameMaxLength)
        {
            errors["name"] = [$"Name is required and at most {NameMaxLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(category) || category.Trim().Length > CategoryMaxLength)
        {
            errors["category"] = [$"Category is required and at most {CategoryMaxLength} characters."];
        }

        if (price <= 0 || price > MaxPrice || decimal.Round(price, 2) != price)
        {
            errors["price"] = [$"Price must be more than 0 and at most {MaxPrice:N0}, with at most two decimals."];
        }
    }

    private static void ThrowIfAny(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    [GeneratedRegex("^[A-Z0-9][A-Z0-9-]{2,31}$")]
    private static partial Regex SkuPattern();
}
