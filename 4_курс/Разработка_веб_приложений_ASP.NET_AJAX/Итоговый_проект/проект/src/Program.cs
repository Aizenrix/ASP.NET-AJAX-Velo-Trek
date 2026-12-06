using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Hubs;
using VeloTracker.Security;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var builder = WebApplication.CreateBuilder(args);
var assets = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "wwwroot"));
var localWebRoot = Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
if (!Directory.Exists(localWebRoot) && Directory.Exists(assets))
{
    builder.Environment.WebRootPath = assets;
    builder.Environment.WebRootFileProvider = new PhysicalFileProvider(assets);
}

var dataDirectory = Path.GetFullPath(builder.Configuration["DataDirectory"] ?? "App_Data", builder.Environment.ContentRootPath);
Directory.CreateDirectory(dataDirectory);
builder.Services.AddDbContext<AppDb>(options => options.UseSqlite(builder.Configuration.GetConnectionString("VeloTracker")
    ?? $"Data Source={Path.Combine(dataDirectory, "velotracker.db")};Foreign Keys=True;Default Timeout=30"));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<AppDb>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
    options.Cookie.Name = "VeloTracker.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        if (context.Request.Path.StartsWithSegments("/web")) return Task.CompletedTask;
        context.Response.ContentType = "text/plain; charset=utf-8";
        return context.Response.WriteAsync("У вашего аккаунта нет прав на эту страницу.");
    };
    options.Events.OnValidatePrincipal = async context =>
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal?.Identity?.IsAuthenticated != true) return;
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
        var account = await users.GetUserAsync(context.Principal);
        if (account is null || account.IsBlocked ||
            context.Principal.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType) != account.SecurityStamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        var actualRoles = await users.GetRolesAsync(account);
        var cookieRoles = context.Principal.FindAll(ClaimTypes.Role).Select(x => x.Value);
        if (!actualRoles.ToHashSet().SetEquals(cookieRoles))
        {
            var factory = context.HttpContext.RequestServices.GetRequiredService<IUserClaimsPrincipalFactory<AppUser>>();
            context.ReplacePrincipal(await factory.CreateAsync(account));
            context.ShouldRenew = true;
        }
    };
});

var keyText = builder.Configuration["Jwt:SigningKey"];
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Seed:Demo"))
    keyText ??= builder.Configuration["Jwt:DemoSigningKey"];
var keyBytes = string.IsNullOrEmpty(keyText) ? RandomNumberGenerator.GetBytes(32) : Encoding.UTF8.GetBytes(keyText);
if (keyBytes.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes.");
var jwt = new JwtSettings(new SymmetricSecurityKey(keyBytes));
builder.Services.AddSingleton(jwt);
builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = JwtSettings.Issuer,
        ValidateAudience = true, ValidAudience = JwtSettings.Audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = jwt.Key,
        ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = ClaimTypes.NameIdentifier, RoleClaimType = ClaimTypes.Role
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
            var account = await users.FindByIdAsync(context.Principal!.UserId());
            var stamp = context.Principal!.FindFirstValue("security_version");
            if (account is null || account.IsBlocked || stamp != JwtSettings.SecurityVersion(account.SecurityStamp))
            {
                context.Fail("Account is unavailable.");
                return;
            }
            var identity = (ClaimsIdentity)context.Principal!.Identity!;
            var roles = await users.GetRolesAsync(account);
            foreach (var claim in identity.FindAll(ClaimTypes.Role).ToList()) identity.RemoveClaim(claim);
            foreach (var role in roles) identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }
    };
});

builder.Services.AddAuthorization(Access.Register);
builder.Services.AddSingleton<IAuthorizationHandler, ResourceHandler>();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
builder.Services.AddRazorPages(options =>
    options.Conventions.ConfigureFilter(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddWebEncoders(options => options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic));
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSignalR().AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddScoped<Queries>();
builder.Services.AddScoped<RouteService>();
builder.Services.AddScoped<RideService>();
builder.Services.AddScoped<SocialService>();
builder.Services.AddSingleton<HubConnections>();
builder.Services.AddSingleton<LiveEvents>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "ВелоТрекер API", Version = "v1" });
    options.SwaggerDoc("v2", new OpenApiInfo { Title = "ВелоТрекер API", Version = "v2" });
    options.DocInclusionPredicate((version, action) =>
        action.RelativePath?.StartsWith("api/auth/") == true || action.RelativePath?.StartsWith($"api/{version}/") == true);
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Description = "Получите token через POST /api/auth/login и вставьте его сюда."
    });
    options.OperationFilter<BearerOperation>();
});
builder.Services.AddProblemDetails();

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        return Task.CompletedTask;
    });
    if (context.Request.Path.StartsWithSegments("/hubs/rides") && context.Request.Headers.TryGetValue("Origin", out var origin))
    {
        var sameOrigin = Uri.TryCreate(origin.ToString(), UriKind.Absolute, out var source) &&
            source.Scheme.Equals(context.Request.Scheme, StringComparison.OrdinalIgnoreCase) &&
            HostString.FromUriComponent(source).Equals(context.Request.Host);
        if (!sameOrigin)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    await next();
});
app.UseExceptionHandler(error => error.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    if (exception is DomainException problem)
    {
        await Results.Problem(statusCode: problem.Status, title: problem.Message).ExecuteAsync(context);
        return;
    }
    await Results.Problem(statusCode: 500, title: "Не удалось выполнить запрос.").ExecuteAsync(context);
}));
app.UseWhen(context => context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/web"),
    branch =>
    {
        branch.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            await next();
        });
        branch.UseStatusCodePages(status =>
            Results.Problem(statusCode: status.HttpContext.Response.StatusCode).ExecuteAsync(status.HttpContext));
    });
app.UseStaticFiles();
app.UseSwagger();
// Swagger's assets remain local. The initialization script lives in wwwroot to keep script-src strict.
app.Use(async (context, next) =>
{
    if (context.Request.Path.Value is "/swagger" or "/swagger/" or "/swagger/index.html")
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "swagger.html"));
    }
    else await next();
});
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapControllers();
app.MapHub<RideHub>("/hubs/rides");
await Seed.Initialize(app.Services, app.Configuration);
await app.RunAsync();
