using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace VeloTracker.Data;

public sealed class AppDb(DbContextOptions<AppDb> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<CycleRoute> Routes => Set<CycleRoute>();
    public DbSet<Ride> Rides => Set<Ride>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<RouteLike> Likes => Set<RouteLike>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        var route = builder.Entity<CycleRoute>();
        route.Property(x => x.Title).HasMaxLength(150);
        route.Property(x => x.DistanceKm).HasPrecision(6, 2);
        route.HasIndex(x => x.Difficulty);
        route.HasIndex(x => x.CreatedAt);
        route.HasOne(x => x.Author).WithMany(x => x.Routes).OnDelete(DeleteBehavior.Restrict);

        var ride = builder.Entity<Ride>();
        ride.Property(x => x.StartAt).IsRequired();
        ride.Property(x => x.MaxParticipants).IsRequired();
        ride.HasIndex(x => x.StartAt);
        ride.HasIndex(x => x.Status);
        ride.HasOne(x => x.Route).WithMany(x => x.Rides).OnDelete(DeleteBehavior.Cascade);
        ride.HasOne(x => x.Organizer).WithMany(x => x.OrganizedRides).OnDelete(DeleteBehavior.Restrict);

        var participation = builder.Entity<Participation>();
        participation.HasKey(x => new { x.RideId, x.UserId });
        participation.HasOne(x => x.User).WithMany(x => x.Participations).OnDelete(DeleteBehavior.Restrict);
        participation.HasIndex(x => new { x.RideId, x.Status });

        var like = builder.Entity<RouteLike>();
        like.HasKey(x => new { x.RouteId, x.UserId });
        like.HasOne(x => x.User).WithMany(x => x.Likes).OnDelete(DeleteBehavior.Restrict);

        var comment = builder.Entity<Comment>();
        comment.HasIndex(x => new { x.RouteId, x.RideId, x.Id });
        comment.HasOne(x => x.Author).WithMany(x => x.Comments).OnDelete(DeleteBehavior.Restrict);
        comment.HasOne(x => x.Ride).WithMany(x => x.Comments).OnDelete(DeleteBehavior.Cascade);
        comment.HasIndex(x => new { x.RouteId, x.AuthorId }).IsUnique()
            .HasFilter("\"Rating\" IS NOT NULL AND \"IsDeleted\" = 0");

        var notification = builder.Entity<Notification>();
        notification.HasOne(x => x.User).WithMany(x => x.Notifications).OnDelete(DeleteBehavior.Restrict);
        notification.HasOne(x => x.Ride).WithMany(x => x.Notifications).OnDelete(DeleteBehavior.SetNull);
        notification.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
    }
}
