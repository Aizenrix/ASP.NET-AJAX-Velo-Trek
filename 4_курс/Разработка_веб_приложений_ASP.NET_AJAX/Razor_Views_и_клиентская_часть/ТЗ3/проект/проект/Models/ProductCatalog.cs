namespace ProductShowcase.Models;

public static class ProductCatalog
{
    private const int DefaultPageSize = 6;

    private static readonly List<Product> Products =
    [
        new Product
        {
            Id = 1,
            Name = "Беспроводные наушники",
            Description = "Шумоподавление, до 30 часов работы от батареи.",
            Price = 8990m,
            DiscountPrice = 5990m,
            ImageUrl = "/img/headphones.svg",
            Category = "Электроника",
            Stock = 12,
            IsHit = true
        },
        new Product
        {
            Id = 2,
            Name = "Умные часы Pro",
            Description = "Пульс, GPS и уведомления со смартфона.",
            Price = 14990m,
            DiscountPrice = 12990m,
            ImageUrl = "/img/watch.svg",
            Category = "Электроника",
            Stock = 5,
            IsHit = true
        },
        new Product
        {
            Id = 3,
            Name = "Худи Classic",
            Description = "Мягкий хлопок, унисекс, размеры S–XXL.",
            Price = 3990m,
            ImageUrl = "/img/hoodie.svg",
            Category = "Одежда",
            Stock = 20,
            IsHit = false
        },
        new Product
        {
            Id = 4,
            Name = "Кроссовки Run",
            Description = "Лёгкая подошва для ежедневных тренировок.",
            Price = 7490m,
            DiscountPrice = 4990m,
            ImageUrl = "/img/sneakers.svg",
            Category = "Одежда",
            Stock = 0,
            IsHit = false
        },
        new Product
        {
            Id = 5,
            Name = "Чистый код",
            Description = "Классика по проектированию и читаемости кода.",
            Price = 1990m,
            ImageUrl = "/img/book.svg",
            Category = "Книги",
            Stock = 8,
            IsHit = false
        },
        new Product
        {
            Id = 6,
            Name = "Паттерны проектирования",
            Description = "GoF-паттерны с примерами на C#.",
            Price = 2490m,
            DiscountPrice = 1690m,
            ImageUrl = "/img/book.svg",
            Category = "Книги",
            Stock = 3,
            IsHit = true
        },
        new Product
        {
            Id = 7,
            Name = "Ноутбук Air 14",
            Description = "Лёгкий ноутбук для учёбы и офиса, SSD 512 ГБ.",
            Price = 74990m,
            DiscountPrice = 69990m,
            ImageUrl = "/img/placeholder.svg",
            Category = "Электроника",
            Stock = 4,
            IsHit = true
        },
        new Product
        {
            Id = 8,
            Name = "Клавиатура Mech",
            Description = "Механическая клавиатура с подсветкой.",
            Price = 5990m,
            ImageUrl = "/img/placeholder.svg",
            Category = "Электроника",
            Stock = 15,
            IsHit = false
        },
        new Product
        {
            Id = 9,
            Name = "Футболка Code",
            Description = "Хлопок 100%, принт для разработчиков.",
            Price = 1490m,
            DiscountPrice = 990m,
            ImageUrl = "/img/hoodie.svg",
            Category = "Одежда",
            Stock = 30,
            IsHit = false
        },
        new Product
        {
            Id = 10,
            Name = "Рюкзак Daypack",
            Description = "Отделение для ноутбука 15 дюймов.",
            Price = 4490m,
            ImageUrl = "/img/placeholder.svg",
            Category = "Одежда",
            Stock = 9,
            IsHit = false
        },
        new Product
        {
            Id = 11,
            Name = "Рефакторинг",
            Description = "Улучшение дизайна существующего кода.",
            Price = 2290m,
            ImageUrl = "/img/book.svg",
            Category = "Книги",
            Stock = 6,
            IsHit = false
        },
        new Product
        {
            Id = 12,
            Name = "ASP.NET Core в действии",
            Description = "Практическое руководство по веб-приложениям.",
            Price = 2790m,
            DiscountPrice = 1890m,
            ImageUrl = "/img/book.svg",
            Category = "Книги",
            Stock = 7,
            IsHit = true
        }
    ];

    public static IReadOnlyList<Product> All => Products;

    public static IEnumerable<string> Categories =>
        Products.Select(p => p.Category).Distinct().OrderBy(c => c);

    public static Product? GetById(int id) =>
        Products.FirstOrDefault(p => p.Id == id);

    public static IEnumerable<Product> Filter(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return Products;

        return Products.Where(p =>
            p.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<Product> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Products;

        query = query.Trim();
        return Products.Where(p =>
            p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            p.Description.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<Product> Page(IEnumerable<Product> source, int page, int pageSize = DefaultPageSize)
    {
        if (page < 1) page = 1;
        return source.Skip((page - 1) * pageSize).Take(pageSize);
    }

    public static IReadOnlyList<ProductReview> GetReviews(int productId) => productId switch
    {
        1 =>
        [
            new ProductReview { Author = "Анна", Text = "Отличный звук и батарея.", Rating = 5 },
            new ProductReview { Author = "Игорь", Text = "Удобно носить в дороге.", Rating = 4 }
        ],
        2 =>
        [
            new ProductReview { Author = "Мария", Text = "Точные датчики, красивый экран.", Rating = 5 }
        ],
        5 or 6 or 11 or 12 =>
        [
            new ProductReview { Author = "Студент", Text = "Полезные примеры, всё по делу.", Rating = 5 }
        ],
        7 =>
        [
            new ProductReview { Author = "Алексей", Text = "Лёгкий и быстрый ноут.", Rating = 4 },
            new ProductReview { Author = "Ольга", Text = "Хватает для учёбы.", Rating = 5 }
        ],
        _ => []
    };
}
