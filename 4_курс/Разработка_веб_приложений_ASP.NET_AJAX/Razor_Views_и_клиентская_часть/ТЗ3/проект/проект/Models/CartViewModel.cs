namespace ProductShowcase.Models;

public class CartViewModel
{
    public List<CartItem> Items { get; set; } = new();
    public decimal TotalAmount => Items.Sum(i => i.Price * i.Quantity);
    public string? AlertMessage { get; set; }
    public string? AlertType { get; set; }
}
