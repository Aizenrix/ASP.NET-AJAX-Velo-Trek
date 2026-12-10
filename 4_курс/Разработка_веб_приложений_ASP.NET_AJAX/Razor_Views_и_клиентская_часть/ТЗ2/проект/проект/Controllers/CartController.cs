using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ProductShowcase.Models;

namespace ProductShowcase.Controllers;

public class CartController : Controller
{
    public IActionResult Index()
    {
        var model = new CartViewModel
        {
            Items = GetCart(),
            AlertMessage = TempData["AlertMessage"] as string,
            AlertType = TempData["AlertType"] as string
        };

        if (model.Items.Count == 0 && string.IsNullOrEmpty(model.AlertMessage))
        {
            model.AlertMessage = "Корзина пуста";
            model.AlertType = "warning";
        }

        return View(model);
    }

    [HttpPost]
    public IActionResult Confirm()
    {
        var cart = GetCart();
        if (cart.Count == 0)
            return RedirectToAction(nameof(Index));

        HttpContext.Session.Remove("Cart");
        return View("ThankYou", cart);
    }

    private List<CartItem> GetCart()
    {
        var json = HttpContext.Session.GetString("Cart");
        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
    }
}
