using DashboardAdmin.Models;

namespace DashboardAdmin.Services;

public class InMemoryDashboardRepository : IDashboardRepository
{
    private static readonly List<DashboardCard> Cards =
    [
        new DashboardCard
        {
            Id = 1,
            Title = "Выручка",
            Value = 125000m,
            Trend = Trend.Up,
            Unit = "руб.",
            Description = "Выручка за текущий месяц"
        },
        new DashboardCard
        {
            Id = 2,
            Title = "Заказы",
            Value = 342m,
            Trend = Trend.Up,
            Unit = "шт.",
            Description = "Количество оформленных заказов"
        },
        new DashboardCard
        {
            Id = 3,
            Title = "Возвраты",
            Value = 18m,
            Trend = Trend.Down,
            Unit = "шт.",
            Description = "Число возвращённых позиций"
        },
        new DashboardCard
        {
            Id = 4,
            Title = "Конверсия",
            Value = 3.7m,
            Trend = Trend.Stable,
            Unit = "%",
            Description = "Конверсия визитов в покупки"
        },
        new DashboardCard
        {
            Id = 5,
            Title = "Убыток по акциям",
            Value = -4500m,
            Trend = Trend.Down,
            Unit = "руб.",
            Description = "Отрицательный баланс по промо-акциям"
        },
        new DashboardCard
        {
            Id = 6,
            Title = "Средний чек",
            Value = 2850m,
            Trend = Trend.Stable,
            Unit = "руб.",
            Description = "Средняя сумма заказа"
        }
    ];

    public IEnumerable<DashboardCard> GetAllCards() => Cards;

    public DashboardCard? GetById(int id) =>
        Cards.FirstOrDefault(c => c.Id == id);

    public IEnumerable<DashboardCard> GetLatest(int count) =>
        Cards.OrderByDescending(c => c.Id).Take(count);
}
