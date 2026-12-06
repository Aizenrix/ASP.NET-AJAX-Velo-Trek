using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Pages.Shared;
using VeloTracker.Security;

namespace VeloTracker.Pages.Rides;

public sealed class IndexModel(Queries queries) : PageModel
{
    [BindProperty(SupportsGet = true)] public RideStatus? Status { get; set; }
    public List<Ride> Rides { get; private set; } = [];

    public async Task OnGetAsync()
    {
        if (!ModelState.IsValid) return;
        var list = Status is { } status && Enum.IsDefined(status) ? queries.PublicRides.Where(x => x.Status == status) :
            queries.PublicRides.Where(x => x.Status == RideStatus.Planned && x.StartAt > DateTime.UtcNow);
        Rides = await Queries.RideGraph(list).OrderBy(x => x.StartAt).ToListAsync();
    }
}

public sealed class DetailsModel(Queries queries, RideService rides, IAuthorizationService authorization) : PageModel
{
    public Ride RideItem { get; private set; } = null!;
    public RideDetailsDto State { get; private set; } = null!;
    public DiscussionView Discussion { get; private set; } = null!;
    public bool CanManage { get; private set; }
    public bool CanEdit => CanManage && RideItem.Status is RideStatus.Planned or RideStatus.Started;
    public bool CanMarkAttendance => CanManage && RideItem.Status is RideStatus.Started or RideStatus.Completed;
    public bool RegistrationOpen => RideItem.Status == RideStatus.Planned && RideItem.StartAt > DateTime.UtcNow;
    public bool IsJoined => State.Participants.Any(x => x.UserId == User.UserId() && x.Status == ParticipationStatus.Confirmed);

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var ride = await queries.FindRide(id);
        if (ride is null || !User.CanSee(ride)) return NotFound();
        RideItem = ride;
        State = Queries.RideDetails(ride);
        CanManage = (await authorization.AuthorizeAsync(User, ride, Access.ManageRide)).Succeeded;
        Discussion = new(ride.RouteId, id, await queries.Comments(ride.RouteId, id, null, Queries.CommentPageSize + 1));
        return Page();
    }

    public async Task<IActionResult> OnPostAttendanceAsync(int id, string participantId, ParticipationStatus attendance)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(participantId)) return BadRequest();
        try { await rides.SetAttendance(id, participantId, attendance, User); }
        catch (DomainException ex) when (ex.Status == 403) { return Forbid(); }
        TempData["Message"] = "Явка сохранена.";
        return RedirectToPage(new { id });
    }
}

[Authorize]
public sealed class RideFormModel(Queries queries, RideService rides, IAuthorizationService authorization) : PageModel
{
    [BindProperty] public CreateRideDto Input { get; set; } = new();
    public bool Editing { get; private set; }
    public bool Closed { get; private set; }
    public List<CycleRoute> AvailableRoutes { get; private set; } = [];
    public RideStatus[] StatusOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync([FromRoute] int? id, int? routeId)
    {
        if (id is null)
        {
            await LoadAvailableRoutes();
            Input.RouteId = routeId ?? 0;
            Input.StartAt = DisplayText.ToMoscow(DateTime.UtcNow.Date.AddDays(1).AddHours(7));
            return Page();
        }

        var ride = await queries.FindRide(id.Value);
        if (ride is null) return NotFound();
        if (!(await authorization.AuthorizeAsync(User, ride, Access.ManageRide)).Succeeded) return Forbid();
        PrepareEdit(ride);
        Input = new CreateRideDto
        {
            RouteId = ride.RouteId, Title = ride.Title, Description = ride.Description, StartAt = DisplayText.ToMoscow(ride.StartAt),
            MeetingPoint = ride.MeetingPoint, MaxParticipants = ride.MaxParticipants, Status = ride.Status
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromRoute] int? id)
    {
        if (!ModelState.IsValid) return await ShowForm(id);
        try
        {
            var ride = id is { } key ? await rides.Update(key, Input, User) : await rides.Create(Input, User);
            TempData["Message"] = Editing ? "Поездка обновлена." : "Поездка запланирована.";
            return RedirectToPage("./Details", new { id = ride.Id });
        }
        catch (DomainException ex) when (ex.Status is 400 or 409)
        {
            ModelState.AddModelError("", ex.Message);
            return await ShowForm(id);
        }
        catch (DomainException ex) when (ex.Status == 403)
        {
            return Forbid();
        }
    }

    private async Task<IActionResult> ShowForm(int? id)
    {
        if (id is { } key)
        {
            var existing = await queries.FindRide(key);
            if (existing is null) return NotFound();
            if (!(await authorization.AuthorizeAsync(User, existing, Access.ManageRide)).Succeeded) return Forbid();
            PrepareEdit(existing);
        }
        else await LoadAvailableRoutes();
        return Page();
    }

    private async Task LoadAvailableRoutes() => AvailableRoutes = await queries.PublicRoutes.OrderBy(x => x.Title).ToListAsync();

    private void PrepareEdit(Ride ride)
    {
        Editing = true;
        Closed = ride.Status is RideStatus.Cancelled or RideStatus.Completed;
        AvailableRoutes = [ride.Route];
        StatusOptions = ride.Status switch
        {
            RideStatus.Planned => [RideStatus.Planned, RideStatus.Started, RideStatus.Cancelled],
            RideStatus.Started => [RideStatus.Started, RideStatus.Completed, RideStatus.Cancelled],
            _ => [ride.Status]
        };
    }
}

[Authorize]
public sealed class MyRidesModel(AppDb db) : PageModel
{
    public List<Ride> Rides { get; private set; } = [];

    public async Task OnGetAsync() => Rides = await Queries.RideGraph(db.Rides.Where(x => x.OrganizerId == User.UserId()))
        .OrderByDescending(x => x.StartAt).ToListAsync();
}

[Authorize]
public sealed class MyParticipationsModel(AppDb db) : PageModel
{
    public List<Participation> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await db.Participations.Include(x => x.Ride)
        .Where(x => x.UserId == User.UserId() && x.Status != ParticipationStatus.Cancelled)
        .OrderByDescending(x => x.Ride.StartAt).ToListAsync();
}
