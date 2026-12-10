using Microsoft.AspNetCore.Mvc;
using ProductShowcase.Models;

namespace ProductShowcase.Controllers;

public class AdminController : Controller
{
    public IActionResult Index()
    {
        return View(ProductCatalog.All);
    }
}
