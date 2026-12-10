using DashboardAdmin.Services;
using Microsoft.AspNetCore.Mvc;

namespace DashboardAdmin.Controllers;

public class DashboardController : Controller
{
    private readonly IDashboardRepository _repository;

    public DashboardController(IDashboardRepository repository)
    {
        _repository = repository;
    }

    public IActionResult Index()
    {
        var cards = _repository.GetAllCards();
        ViewData["ReportPeriod"] = "Сентябрь 2026";
        ViewBag.Currency = "RUB";
        return View(cards);
    }

    public IActionResult Print()
    {
        var cards = _repository.GetAllCards();
        ViewData["Mode"] = "Print";
        ViewData["ReportPeriod"] = "Сентябрь 2026";
        ViewBag.Currency = "RUB";
        return View("Index", cards);
    }

    public IActionResult Settings()
    {
        ViewData["Title"] = "Настройки";
        return View();
    }
}
