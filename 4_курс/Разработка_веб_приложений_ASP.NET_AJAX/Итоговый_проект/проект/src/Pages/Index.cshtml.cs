using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Features;

namespace VeloTracker.Pages;

public sealed class IndexModel(Queries queries) : PageModel
{
    public List<CycleRoute> Routes { get; private set; } = [];
    public List<Ride> Rides { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Routes = await queries.PublicRoutes.OrderByDescending(x => x.Likes.Count).ThenBy(x => x.Id).Take(3).ToListAsync();
        Rides = await Queries.RideGraph(queries.PublicRides.Where(x => x.Status == RideStatus.Planned && x.StartAt > DateTime.UtcNow))
            .OrderBy(x => x.StartAt).Take(3).ToListAsync();
    }
}
