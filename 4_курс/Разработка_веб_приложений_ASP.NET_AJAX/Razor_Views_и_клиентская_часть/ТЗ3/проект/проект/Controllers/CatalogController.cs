using Microsoft.AspNetCore.Mvc;
using ProductShowcase.Models;

namespace ProductShowcase.Controllers;

public class CatalogController : Controller
{
    private const int PageSize = 6;

    public IActionResult Index(string? category, int page = 1)
    {
        ViewBag.SelectedCategory = category;
        ViewBag.Categories = ProductCatalog.Categories;
        ViewBag.CurrentPage = page;

        var all = ProductCatalog.Filter(category).ToList();
        var products = ProductCatalog.Page(all, page, PageSize).ToList();
        ViewBag.HasMore = all.Count > page * PageSize;

        return View(products);
    }

    [HttpGet]
    public IActionResult Search(string? query)
    {
        var products = ProductCatalog.Search(query).ToList();
        return PartialView("_ProductList", products);
    }

    [HttpGet]
    public IActionResult LoadMore(string? category, int page = 1)
    {
        var all = ProductCatalog.Filter(category).ToList();
        var products = ProductCatalog.Page(all, page, PageSize).ToList();
        return PartialView("_ProductList", products);
    }

    [HttpPost]
    public IActionResult AddToCart(int id)
    {
        var product = ProductCatalog.GetById(id);
        if (product is null)
            return Json(new { success = false, message = "Товар не найден" });

        if (product.Stock == 0)
            return Json(new { success = false, message = "Товара нет в наличии" });

        var cart = CartSession.Get(HttpContext.Session);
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

        CartSession.Save(HttpContext.Session, cart);

        return Json(new
        {
            success = true,
            cartCount = cart.Sum(i => i.Quantity),
            productName = product.Name
        });
    }

    [HttpGet]
    public IActionResult GetCartCount()
    {
        var count = CartSession.TotalCount(HttpContext.Session);
        return Json(new { count });
    }

    [HttpGet]
    public IActionResult GetProductDetails(int id)
    {
        var product = ProductCatalog.GetById(id);
        if (product is null)
            return NotFound();

        return Json(new
        {
            name = product.Name,
            price = product.EffectivePrice.ToString("C"),
            description = product.Description,
            imageUrl = product.ImageUrl
        });
    }

    [HttpGet]
    public IActionResult GetProductReviews(int id)
    {
        var reviews = ProductCatalog.GetReviews(id)
            .Select(r => new { author = r.Author, text = r.Text, rating = r.Rating });
        return Json(reviews);
    }
}
