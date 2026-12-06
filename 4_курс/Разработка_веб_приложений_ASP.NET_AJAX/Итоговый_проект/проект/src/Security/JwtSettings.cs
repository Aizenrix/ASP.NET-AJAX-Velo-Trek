using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace VeloTracker.Security;

public sealed record JwtSettings(SymmetricSecurityKey Key)
{
    public const string Issuer = "VeloTracker";
    public const string Audience = "VeloTrackerApi";

    public static string SecurityVersion(string? stamp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp ?? "")));
}

public sealed class BearerOperation : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath ?? "";
        var method = context.ApiDescription.HttpMethod;
        var resource = path.Contains("/routes") ? "routes" :
            path.Contains("/rides") ? "rides" : path.Contains("/notifications") ? "notifications" : "auth";
        var details = path.Contains("{id}");
        (operation.Summary, operation.Description) = (resource, method, details) switch
        {
            ("auth", _, _) => ("Выпустить JWT", "Вход по e-mail и паролю. Токен действует один час."),
            ("routes", "GET", false) => ("Список маршрутов", "Пользователь видит свои маршруты, администратор видит все. Доступны фильтры по длине и сложности с пагинацией."),
            ("routes", "GET", true) => ("Карточка маршрута", "Доступно автору и администратору. В v2 добавлены автор, оценки и статистика."),
            ("routes", "POST", _) => ("Создать маршрут", "Автор определяется по токену. Ответ 201 содержит ссылку на маршрут."),
            ("routes", "PUT", _) => ("Обновить маршрут", "Действие доступно автору и администратору."),
            ("routes", "DELETE", _) => ("Удалить маршрут", "Связанные поездки, участия, обсуждения и лайки удаляются каскадно."),
            ("rides", "POST", _) when path.EndsWith("/join") => ("Записаться на поездку", "Повторная запись, закрытая запись или заполненная поездка дают 409."),
            ("rides", "POST", _) => ("Отменить участие", "Отменяет запись пользователя из токена и освобождает место."),
            ("rides", "GET", false) => ("Список поездок", "Список включает организованные поездки и собственные записи. У администратора полный список."),
            ("rides", "GET", true) => ("Карточка поездки", "Детали поездки доступны организатору, участнику и администратору."),
            ("notifications", "GET", _) => ("Список уведомлений", "Возвращает только личные уведомления текущего пользователя."),
            _ => ("Отметить уведомление прочитанным", "Изменить статус может только получатель уведомления.")
        };
        if (context.MethodInfo.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).Length > 0) return;
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
        });
    }
}
