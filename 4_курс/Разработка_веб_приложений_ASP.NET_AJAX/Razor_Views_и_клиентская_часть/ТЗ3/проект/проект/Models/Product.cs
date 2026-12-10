namespace ProductShowcase.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? DiscountPrice { get; set; }
    public string ImageUrl { get; set; } = "/img/placeholder.svg";
    public string Category { get; set; } = string.Empty;
    public int Stock { get; set; }
    public bool IsHit { get; set; }

    public bool HasDiscount => DiscountPrice.HasValue && DiscountPrice < Price;

    public decimal EffectivePrice => DiscountPrice ?? Price;

    public int DiscountPercent =>
        HasDiscount
            ? (int)Math.Round((1 - DiscountPrice!.Value / Price) * 100)
            : 0;
}
