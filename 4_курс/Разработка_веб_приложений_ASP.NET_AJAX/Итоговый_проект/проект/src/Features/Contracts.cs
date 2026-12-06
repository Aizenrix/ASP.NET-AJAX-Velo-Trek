using System.ComponentModel.DataAnnotations;
using VeloTracker.Data;

namespace VeloTracker.Features;

public record LoginRequestDto(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);
public record LoginResponseDto(string Token, DateTime ExpiresAt, string UserId, IList<string> Roles);

public class CreateRouteDto : IValidatableObject
{
    [Required, StringLength(150), Display(Name = "Название")]
    public string Title { get; set; } = "";
    [Required, StringLength(4000), Display(Name = "Описание")]
    public string Description { get; set; } = "";
    [Required, StringLength(180), Display(Name = "Точка старта")]
    public string StartPoint { get; set; } = "";
    [Required, StringLength(180), Display(Name = "Точка финиша")]
    public string EndPoint { get; set; } = "";
    [Range(typeof(decimal), "0.01", "9999.99"), Display(Name = "Длина, км")]
    public decimal DistanceKm { get; set; }
    [EnumDataType(typeof(Difficulty)), Display(Name = "Сложность")]
    public Difficulty Difficulty { get; set; } = Difficulty.Easy;
    [EnumDataType(typeof(SurfaceType)), Display(Name = "Покрытие")]
    public SurfaceType SurfaceType { get; set; } = SurfaceType.Asphalt;
    [StringLength(2048), WebUrl, Display(Name = "Ссылка на трек")]
    public string? TrackUrl { get; set; }
    [Display(Name = "Опубликовать")]
    public bool IsPublished { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (decimal.Round(DistanceKm, 2) != DistanceKm)
            yield return new ValidationResult("Укажите длину с точностью до сотых километра.", [nameof(DistanceKm)]);
    }
}
public sealed class UpdateRouteDto : CreateRouteDto;

public sealed class CreateRideDto
{
    [Range(1, int.MaxValue), Display(Name = "Маршрут")]
    public int RouteId { get; set; }
    [Required, StringLength(150), Display(Name = "Название")]
    public string Title { get; set; } = "";
    [Required, StringLength(4000), Display(Name = "Описание")]
    public string Description { get; set; } = "";
    [Required, Display(Name = "Дата и время (МСК)")]
    public DateTime? StartAt { get; set; }
    [Required, StringLength(180), Display(Name = "Место встречи")]
    public string MeetingPoint { get; set; } = "";
    [Range(2, 100), Display(Name = "Лимит участников")]
    public int MaxParticipants { get; set; } = 8;
    [EnumDataType(typeof(RideStatus)), Display(Name = "Статус")]
    public RideStatus Status { get; set; }
}

public sealed class RouteFilter : IValidatableObject
{
    [EnumDataType(typeof(Difficulty))] public Difficulty? Difficulty { get; set; }
    [Range(typeof(decimal), "0", "9999.99")] public decimal? MinKm { get; set; }
    [Range(typeof(decimal), "0", "9999.99")] public decimal? MaxKm { get; set; }
    [Range(1, 100000)] public int Page { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinKm > MaxKm)
            yield return new ValidationResult("Минимальная длина больше максимальной.", [nameof(MinKm), nameof(MaxKm)]);
    }
}

public record RouteListItemDto(int Id, string Title, decimal DistanceKm, Difficulty Difficulty);
public record RouteDetailsDto(int Id, string Title, decimal DistanceKm, Difficulty Difficulty, string Description,
    string StartPoint, string EndPoint, SurfaceType SurfaceType, string? TrackUrl, DateTime CreatedAt, DateTime? UpdatedAt,
    bool IsPublished);
public record AuthorDto(string Id, string FullName);
public record RouteStatisticsDto(int UpcomingRides, int CompletedRides, int RatingsCount);
public record RouteV2DetailsDto(int Id, string Title, decimal DistanceKm, Difficulty Difficulty, string Description,
    string StartPoint, string EndPoint, SurfaceType SurfaceType, string? TrackUrl, DateTime CreatedAt, DateTime? UpdatedAt,
    bool IsPublished, decimal? AverageRating, int LikesCount, int CommentsCount, AuthorDto Author, RouteStatisticsDto RouteStatistics);
public record ParticipantDto(string UserId, string FullName, ParticipationStatus Status);
public record RideDetailsDto(int Id, int RouteId, string RouteTitle, string Title, string Description, DateTime StartAt,
    string MeetingPoint, int MaxParticipants, RideStatus Status, AuthorDto Organizer, int Spots, List<ParticipantDto> Participants);
public record CommentDto(int Id, AuthorDto Author, string Text, DateTime CreatedAt, int? Rating);
public record NotificationDto(int Id, string Type, string Message, int? RideId, DateTime CreatedAt, bool IsRead);
public record CommentInput([Required, StringLength(1500)] string Text, [Range(1, 5)] int? Rating);
public record AttendanceInput([Required] string UserId, [EnumDataType(typeof(ParticipationStatus))] ParticipationStatus Status);

public sealed class WebUrlAttribute : ValidationAttribute
{
    public WebUrlAttribute() : base("Укажите ссылку с http:// или https://.") { }

    public override bool IsValid(object? value) => value is null || value is string url &&
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0;
}

public static class DisplayText
{
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");

    public static DateTime ToMoscow(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(AsUtc(utc), Moscow);
    public static DateTime FromMoscow(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Moscow);
    public static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    public static string Date(DateTime utc) => ToMoscow(utc).ToString("dd.MM.yyyy, HH:mm") + " МСК";
    public static string DifficultyName(Difficulty value) => value switch
    {
        Difficulty.Easy => "Лёгкий", Difficulty.Medium => "Средний", Difficulty.Hard => "Сложный", _ => value.ToString()
    };
    public static string SurfaceName(SurfaceType value) => value switch
    {
        SurfaceType.Asphalt => "Асфальт", SurfaceType.Gravel => "Гравий", SurfaceType.Mixed => "Смешанное",
        SurfaceType.Trail => "Грунт", _ => value.ToString()
    };
    public static string RideStatusName(RideStatus value) => value switch
    {
        RideStatus.Planned => "Запланирована", RideStatus.Started => "В пути", RideStatus.Completed => "Завершена",
        RideStatus.Cancelled => "Отменена", _ => value.ToString()
    };
    public static string ParticipationName(ParticipationStatus value) => value switch
    {
        ParticipationStatus.Confirmed => "Записан", ParticipationStatus.Cancelled => "Отменил участие",
        ParticipationStatus.Attended => "Участвовал", ParticipationStatus.NoShow => "Не пришёл", _ => value.ToString()
    };
}
