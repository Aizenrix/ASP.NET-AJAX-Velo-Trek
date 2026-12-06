using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace VeloTracker.Data;

public static class Seed
{
    public static async Task Initialize(IServiceProvider services, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.MigrateAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var demo = config.GetValue<bool>("Seed:Demo");
        var adminEmail = config["Seed:AdminEmail"] ?? (demo ? "admin@velo.test" : null);
        var adminPassword = config["Seed:AdminPassword"] ?? (demo ? "VeloAdmin2026" : null);

        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var role in new[] { "User", "Organizer", "Admin" })
            if (!await roles.RoleExistsAsync(role)) Ensure(await roles.CreateAsync(new IdentityRole(role)));

        if (!(await users.GetUsersInRoleAsync("Admin")).Any() && adminEmail is not null)
        {
            if (adminPassword is null) throw new InvalidOperationException("Configure Seed:AdminPassword for the initial administrator.");
            if (await users.FindByEmailAsync(adminEmail) is not null)
                throw new InvalidOperationException("The initial administrator email must be unused.");
            await Account(users, adminEmail, "Администратор", adminPassword, "Admin");
        }

        if (demo)
        {
            var organizer = await Account(users, "organizer@velo.test", "Мария Соколова", "VeloDemo2026", "User", "Organizer");
            var user = await Account(users, "user@velo.test", "Иван Петров", "VeloDemo2026", "User");
            var second = await Account(users, "rider@velo.test", "Аня Волкова", "VeloDemo2026", "User");
            if (!await db.Routes.AnyAsync(x => x.AuthorId == organizer.Id && x.Title == "Вдоль Яузы"))
                await ExampleTrips(db, organizer, user, second);
        }
        await tx.CommitAsync();
    }

    private static async Task<AppUser> Account(UserManager<AppUser> users, string email, string name, string password, params string[] roles)
    {
        var account = await users.FindByEmailAsync(email);
        if (account is null)
        {
            account = new AppUser { Email = email, UserName = email, FullName = name, City = "Москва" };
            Ensure(await users.CreateAsync(account, password));
        }
        foreach (var role in roles)
            if (!await users.IsInRoleAsync(account, role)) Ensure(await users.AddToRoleAsync(account, role));
        return account;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(", ", result.Errors.Select(x => x.Description)));
    }

    private static async Task ExampleTrips(AppDb db, AppUser organizer, AppUser user, AppUser second)
    {
        var examples = new (string Title, string Start, string End, decimal Km, Difficulty Difficulty, SurfaceType Surface, string Description)[]
        {
            ("Вдоль Яузы", "Парк Яуза, вход у Дежнёва", "Ростокинский акведук", 16.4m, Difficulty.Easy, SurfaceType.Asphalt,
                "Спокойная прогулка вдоль воды. По пути есть несколько мест, где удобно остановиться и попить кофе."),
            ("Круг по Лосиному Острову", "Платформа Белокаменная", "Платформа Белокаменная", 28m, Difficulty.Medium, SurfaceType.Mixed,
                "Лесной круг с асфальтом и грунтом. После дождя местами бывает грязно."),
            ("Воробьёвы горы и набережные", "Парк Горького, главный вход", "Смотровая площадка", 21.7m, Difficulty.Medium, SurfaceType.Asphalt,
                "Едем вдоль Москвы-реки и заканчиваем подъёмом к смотровой площадке."),
            ("Гравийное кольцо в Битце", "Северный вход в Битцевский лес", "Северный вход в Битцевский лес", 34.2m, Difficulty.Hard, SurfaceType.Gravel,
                "Длинные грунтовые участки, короткие подъёмы и несколько спусков с корнями."),
            ("Утро в Измайлово", "Метро Партизанская", "Серебряно-Виноградный пруд", 12.5m, Difficulty.Easy, SurfaceType.Mixed,
                "Короткий маршрут по парку. Подойдёт для первой групповой поездки.")
        };
        var firstDate = DateTime.UtcNow.Date.AddDays(2).AddHours(7);
        for (var index = 0; index < examples.Length; index++)
        {
            var example = examples[index];
            var route = new CycleRoute
            {
                Title = example.Title, StartPoint = example.Start, EndPoint = example.End, DistanceKm = example.Km,
                Difficulty = example.Difficulty, SurfaceType = example.Surface, Description = example.Description, Author = organizer
            };
            var ride = new Ride
            {
                Route = route, Organizer = organizer, Title = example.Title,
                Description = "Собираемся за десять минут до старта. Возьмите воду и проверьте велосипед перед выездом.",
                MeetingPoint = example.Start, MaxParticipants = index == 1 ? 2 : 8, StartAt = firstDate.AddDays(index * 2)
            };
            db.Rides.Add(ride);
            db.Comments.Add(new Comment { Route = route, Author = second, Text = "Хороший маршрут, спасибо!", Rating = 5 });
            db.Likes.Add(new RouteLike { Route = route, User = second });
            db.Participations.Add(new Participation { Ride = ride, User = second });
            if (index == 1)
                db.Participations.Add(new Participation { Ride = ride, User = user });
            var recipient = index == 0 ? second : organizer;
            db.Notifications.Add(new Notification { User = recipient, Ride = ride, Type = "ParticipantJoined",
                Message = index == 0 ? "Вы записались на поездку «Вдоль Яузы»." : $"Аня Волкова записалась на поездку «{ride.Title}»." });
        }
        await db.SaveChangesAsync();
    }
}
