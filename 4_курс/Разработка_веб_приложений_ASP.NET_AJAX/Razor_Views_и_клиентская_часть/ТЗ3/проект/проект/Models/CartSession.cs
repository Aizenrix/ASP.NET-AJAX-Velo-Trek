using System.Text.Json;

namespace ProductShowcase.Models;

public static class CartSession
{
    private const string Key = "Cart";

    public static List<CartItem> Get(ISession session)
    {
        var json = session.GetString(Key);
        if (string.IsNullOrEmpty(json))
            return new List<CartItem>();

        return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
    }

    public static void Save(ISession session, List<CartItem> cart) =>
        session.SetString(Key, JsonSerializer.Serialize(cart));

    public static void Clear(ISession session) => session.Remove(Key);

    public static int TotalCount(ISession session) =>
        Get(session).Sum(i => i.Quantity);
}
