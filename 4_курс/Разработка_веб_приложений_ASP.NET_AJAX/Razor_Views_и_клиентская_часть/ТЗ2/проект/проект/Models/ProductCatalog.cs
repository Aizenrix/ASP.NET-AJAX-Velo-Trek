namespace ProductShowcase.Models;

public static class ProductCatalog
{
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
}
