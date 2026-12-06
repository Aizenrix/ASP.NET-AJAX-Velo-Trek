using Microsoft.AspNetCore.Identity;

namespace VeloTracker.Data;

public enum Difficulty { Easy = 1, Medium, Hard }
public enum SurfaceType { Asphalt = 1, Gravel, Mixed, Trail }
public enum RideStatus { Planned, Started, Completed, Cancelled }
public enum ParticipationStatus { Confirmed, Cancelled, Attended, NoShow }
public enum ModerationStatus { Visible, Removed }

public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public string? City { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsBlocked { get; set; }
    public List<CycleRoute> Routes { get; set; } = [];
    public List<Ride> OrganizedRides { get; set; } = [];
    public List<Participation> Participations { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<RouteLike> Likes { get; set; } = [];
    public List<Notification> Notifications { get; set; } = [];
}

public sealed class CycleRoute
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string StartPoint { get; set; } = "";
    public string EndPoint { get; set; } = "";
    public decimal DistanceKm { get; set; }
    public Difficulty Difficulty { get; set; }
    public SurfaceType SurfaceType { get; set; }
    public string? TrackUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public string AuthorId { get; set; } = "";
    public AppUser Author { get; set; } = null!;
    public bool IsPublished { get; set; } = true;
    public bool IsModerated { get; set; }
    public bool IsDeleted { get; set; }
    public List<Ride> Rides { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<RouteLike> Likes { get; set; } = [];
}

public sealed class Ride
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public CycleRoute Route { get; set; } = null!;
    public string OrganizerId { get; set; } = "";
    public AppUser Organizer { get; set; } = null!;
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime StartAt { get; set; }
    public string MeetingPoint { get; set; } = "";
    public int MaxParticipants { get; set; }
    public RideStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Participation> Participants { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
    public List<Notification> Notifications { get; set; } = [];
}

public sealed class Participation
{
    public int RideId { get; set; }
    public Ride Ride { get; set; } = null!;
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public ParticipationStatus Status { get; set; }
    public string? Comment { get; set; }
}

public sealed class Comment
{
    public int Id { get; set; }
    public int RouteId { get; set; }
    public CycleRoute Route { get; set; } = null!;
    public int? RideId { get; set; }
    public Ride? Ride { get; set; }
    public string AuthorId { get; set; } = "";
    public AppUser Author { get; set; } = null!;
    public string Text { get; set; } = "";
    public int? Rating { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public ModerationStatus ModerationStatus { get; set; }
}

public sealed class RouteLike
{
    public int RouteId { get; set; }
    public CycleRoute Route { get; set; } = null!;
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public string Type { get; set; } = "";
    public string Message { get; set; } = "";
    public int? RideId { get; set; }
    public Ride? Ride { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
}
