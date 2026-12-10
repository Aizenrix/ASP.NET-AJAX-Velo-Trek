namespace DashboardAdmin.Models;

/// <summary>
/// Сводка по одному тренду для ViewComponent TrendSummary.
/// </summary>
public class DashboardViewModel
{
    public Trend Trend { get; set; }
    public string TrendName { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Sum { get; set; }
}
