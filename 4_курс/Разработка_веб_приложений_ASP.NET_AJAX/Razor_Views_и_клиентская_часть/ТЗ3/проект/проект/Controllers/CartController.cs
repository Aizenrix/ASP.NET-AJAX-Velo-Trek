using Microsoft.AspNetCore.Mvc;
using ProductShowcase.Models;

namespace ProductShowcase.Controllers;

public class CartController : Controller
{
    public IActionResult Index()
    {
        var model = new CartViewModel
        {
            Items = CartSession.Get(HttpContext.Session),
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
        var cart = CartSession.Get(HttpContext.Session);
        if (cart.Count == 0)
            return RedirectToAction(nameof(Index));

        CartSession.Clear(HttpContext.Session);
        return View("ThankYou", cart);
    }
}
