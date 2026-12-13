using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using ProtectYou.Claims.Application;
using ProtectYou.Claims.Domain;
using ProtectYou.Claims.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Claims");
var migrate = builder.Configuration.GetValue<bool>("Database:MigrateAndSeed", true);
if (migrate && string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Configure ConnectionStrings__Claims with a SQL Server connection string.");

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ClaimsExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<ClaimsDbContext>(options => options.UseSqlServer(connection,
    sql => sql.EnableRetryOnFailure(4, TimeSpan.FromSeconds(3), null)));
builder.Services.AddScoped<IClaimsRepository, ClaimsRepository>();
builder.Services.AddScoped<ClaimsService>();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();
if (migrate)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
    await db.Database.MigrateAsync();
    await DemoData.SeedAsync(db, CancellationToken.None);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (http, next) =>
{
    http.Response.Headers.XContentTypeOptions = "nosniff";
    if (http.Request.Path.StartsWithSegments("/api"))
        http.Response.Headers.CacheControl = "no-store";
    await next(http);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Claims Workbench API"));
app.MapControllers();
app.MapGet("/api/health", async (ClaimsDbContext db, CancellationToken cancellation) =>
    await db.Database.CanConnectAsync(cancellation) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: 404, title: "API endpoint not found."));
app.MapFallbackToFile("index.html");
await app.RunAsync();

public partial class Program;

file sealed class ClaimsExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var status = exception switch
        {
            ClaimNotFoundException => 404,
            ClaimConflictException => 409,
            ClaimRuleException => 400,
            _ => 0
        };
        if (status == 0) return false;
        await Results.Problem(title: exception.Message, statusCode: status).ExecuteAsync(context);
        return true;
    }
}
