using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);
var origins = builder.Configuration.GetSection("FrontendOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddSignalR();
builder.Services.AddSingleton<Presence>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors();
app.MapHub<MonitorHub>("/monitor");
app.MapPost("/api/system", (Presence presence) =>
    presence.SystemMessage("Отправлено системное уведомление."));
app.MapPost("/api/room", async (Notice notice, Presence presence) =>
{
    if (!MonitorHub.Valid(notice.Target, 50) || !MonitorHub.Valid(notice.Text, 500))
        return Results.BadRequest();
    await presence.RoomMessage(notice.Target!.Trim(), "Система", notice.Text!.Trim());
    return Results.NoContent();
});
app.MapPost("/api/private", async (Notice notice, Presence presence) =>
{
    if (!MonitorHub.Valid(notice.Target, 100) || !MonitorHub.Valid(notice.Text, 500))
        return Results.BadRequest();
    return await presence.PrivateMessage(notice.Target!.Trim(), "Система", notice.Text!.Trim())
        ? Results.NoContent() : Results.NotFound();
});
app.Run();

record Notice(string? Target, string? Text);
