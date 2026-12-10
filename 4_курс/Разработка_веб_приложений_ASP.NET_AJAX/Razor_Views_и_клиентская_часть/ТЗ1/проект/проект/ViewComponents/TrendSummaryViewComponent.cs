using DashboardAdmin.Models;
using DashboardAdmin.Services;
using Microsoft.AspNetCore.Mvc;

namespace DashboardAdmin.ViewComponents;

public class TrendSummaryViewComponent : ViewComponent
{
    private readonly IDashboardRepository _repository;

    public TrendSummaryViewComponent(IDashboardRepository repository)
    {
        _repository = repository;
    }

    public IViewComponentResult Invoke()
    {
        var cards = _repository.GetAllCards().ToList();

        var summaries = cards
            .GroupBy(c => c.Trend)
            .Select(g => new DashboardViewModel
            {
                Trend = g.Key,
                TrendName = g.Key switch
                {
                    Trend.Up => "Рост",
                    Trend.Down => "Снижение",
                    Trend.Stable => "Стабильно",
                    _ => g.Key.ToString()
                },
                Count = g.Count(),
                Sum = g.Sum(c => c.Value)
            })
            .OrderBy(s => s.Trend)
            .ToList();

        return View(summaries);
    }
}
