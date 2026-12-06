using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Security;

namespace VeloTracker.Controllers;

[ApiController, Route("api/auth")]
public sealed class ApiAuthController(UserManager<AppUser> users, SignInManager<AppUser> signIn, JwtSettings settings) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Login(LoginRequestDto input)
    {
        var account = await users.FindByEmailAsync(input.Email.Trim());
        if (account is null || account.IsBlocked || !(await signIn.CheckPasswordSignInAsync(account, input.Password, true)).Succeeded)
            return Unauthorized();

        var roles = await users.GetRolesAsync(account);
        var expires = DateTime.UtcNow.AddMinutes(60);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id), new(ClaimTypes.Email, account.Email!),
            new("security_version", JwtSettings.SecurityVersion(account.SecurityStamp)), new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var token = new JwtSecurityToken(JwtSettings.Issuer, JwtSettings.Audience, claims, DateTime.UtcNow, expires,
            new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256));
        return new LoginResponseDto(new JwtSecurityTokenHandler().WriteToken(token), expires, account.Id, roles);
    }
}

[ApiController, Route("api/v1/routes"), Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class RoutesV1Controller(Queries queries, RouteService routes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RouteListItemDto>>> List([FromQuery] RouteFilter filter)
    {
        var items = await queries.FilterRoutes(filter, queries.ApiRoutes(User)).Take(Queries.PageSize).ToListAsync();
        return items.Select(Queries.ListItem).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RouteDetailsDto>> Details(int id)
    {
        var route = await queries.FindRoute(id);
        if (route is null) return NotFound();
        if (!User.IsAdmin() && route.AuthorId != User.UserId()) return Forbid();
        return Queries.RouteDetails(route);
    }

    [HttpPost]
    public async Task<ActionResult<RouteDetailsDto>> Create(CreateRouteDto input)
    {
        var route = await routes.Create(input, User);
        return CreatedAtAction(nameof(Details), new { id = route.Id }, Queries.RouteDetails(route));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<RouteDetailsDto>> Update(int id, UpdateRouteDto input) =>
        Queries.RouteDetails(await routes.Update(id, input, User));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await routes.Delete(id, User);
        return NoContent();
    }
}

[ApiController, Route("api/v2/routes"), Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class RoutesV2Controller(Queries queries, RouteService routes) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RouteV2DetailsDto>>> List([FromQuery] RouteFilter filter)
    {
        var items = await queries.FilterRoutes(filter, queries.ApiRoutes(User)).Include(x => x.Author).Take(Queries.PageSize).ToListAsync();
        var result = new List<RouteV2DetailsDto>();
        foreach (var route in items) result.Add(await queries.V2(route));
        return result;
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RouteV2DetailsDto>> Details(int id)
    {
        var route = await queries.FindRoute(id);
        if (route is null) return NotFound();
        if (!User.IsAdmin() && route.AuthorId != User.UserId()) return Forbid();
        return await queries.V2(route);
    }

    [HttpPost]
    public async Task<ActionResult<RouteV2DetailsDto>> Create(CreateRouteDto input)
    {
        var route = await routes.Create(input, User);
        return CreatedAtAction(nameof(Details), new { id = route.Id }, await queries.V2(route));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<RouteV2DetailsDto>> Update(int id, UpdateRouteDto input) =>
        await queries.V2(await routes.Update(id, input, User));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await routes.Delete(id, User);
        return NoContent();
    }
}

[ApiController, Route("api/v1/rides"), Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class RidesController(Queries queries, RideService rides) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RideDetailsDto>>> List()
    {
        var items = await Queries.RideGraph(queries.ApiRides(User)).OrderBy(x => x.StartAt).ToListAsync();
        return items.Select(Queries.RideDetails).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RideDetailsDto>> Details(int id)
    {
        var ride = await Queries.RideGraph(queries.ApiRides(User)).FirstOrDefaultAsync(x => x.Id == id);
        if (ride is null) return NotFound();
        return Queries.RideDetails(ride);
    }

    [HttpPost("{id:int}/join")]
    public Task<RideDetailsDto> Join(int id) => rides.ChangeParticipation(id, User, true);

    [HttpPost("{id:int}/leave")]
    public Task<RideDetailsDto> Leave(int id) => rides.ChangeParticipation(id, User, false);
}

[ApiController, Route("api/v1/notifications"), Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class NotificationsController(Queries queries, SocialService social) : ControllerBase
{
    [HttpGet]
    public Task<List<NotificationDto>> List() => queries.Notifications(User.UserId());

    [HttpPut("{id:int}/read")]
    public Task<NotificationDto> Read(int id) => social.ReadNotice(id, User);
}
