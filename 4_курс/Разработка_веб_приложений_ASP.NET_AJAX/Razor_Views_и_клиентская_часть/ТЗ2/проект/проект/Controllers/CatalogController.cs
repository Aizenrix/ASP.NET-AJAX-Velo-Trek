using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ProductShowcase.Models;

namespace ProductShowcase.Controllers;

public class CatalogController : Controller
{
    public IActionResult Index(string? category)
    {
        ViewBag.SelectedCategory = category;
        ViewBag.Categories = ProductCatalog.Categories;
        var products = ProductCatalog.Filter(category).ToList();
        return View(products);
    }

    [HttpPost]
    public IActionResult AddToCart(int id)
    {
        var product = ProductCatalog.GetById(id);
        if (product is null || product.Stock == 0)
            return RedirectToAction(nameof(Index));

        var cart = GetCart();
        var existing = cart.FirstOrDefault(i => i.ProductId == id);
        if (existing is not null)
            existing.Quantity++;
        else
        {
            cart.Add(new CartItem
            {
                ProductId = product.Id,
                Name = product.Name,
                Price = product.EffectivePrice
            });
        }

        SaveCart(cart);
        TempData["AlertMessage"] = "Товар добавлен в корзину";
        TempData["AlertType"] = "success";
        return RedirectToAction("Index", "Cart");
    }

    private List<CartItem> GetCart()
    {
        var json = HttpContext.Session.GetString("Cart");
        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
    }

    private void SaveCart(List<CartItem> cart)
    {
        HttpContext.Session.SetString("Cart", JsonSerializer.Serialize(cart));
    }
}
