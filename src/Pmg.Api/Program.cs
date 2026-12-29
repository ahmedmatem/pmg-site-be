using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Pmg.Application;
using Pmg.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var development = builder.Environment.IsDevelopment();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration, development);
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Administration", policy => policy.RequireRole(Roles.Admin));
    options.AddPolicy("Publishing", policy => policy.RequireRole(Roles.Admin, Roles.Publisher));
    options.AddPolicy("NewsDesk", policy => policy.RequireRole(Roles.Admin, Roles.Publisher, Roles.Editor));
});
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "Pmg.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("Login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

if (development)
{
    builder.Services.AddOpenApi();
    var origin = builder.Configuration["AngularOrigin"];
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        || uri.Scheme is not ("http" or "https") || uri.UserInfo.Length != 0
        || origin != uri.GetLeftPart(UriPartial.Authority) || origin.Contains('*'))
    {
        throw new InvalidOperationException("AngularOrigin must be a single HTTP(S) origin without a trailing slash.");
    }

    builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        policy.WithOrigins(origin)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .AllowAnyHeader()
            .AllowCredentials()));
}

var app = builder.Build();
_ = app.Services.GetRequiredService<IObjectStorage>();
if (args.FirstOrDefault() == "copy-covers")
{
    if (args is not ["copy-covers", "dry-run" or "apply"])
        throw new InvalidOperationException("Specify copy-covers dry-run or copy-covers apply.");
    await using var scope = app.Services.CreateAsyncScope();
    Environment.ExitCode = await scope.ServiceProvider.GetRequiredService<ICoverTransfer>()
        .RunAsync(args[1] == "dry-run", Console.Out, app.Lifetime.ApplicationStopping);
    return;
}
app.UseExceptionHandler(handler => handler.Run(context =>
    Results.Problem(statusCode: 500, title: "Internal server error").ExecuteAsync(context)));
app.UseStatusCodePages();
if (development)
{
    app.UseCors();
    app.MapOpenApi();
}

if (args is ["bootstrap-admin"])
{
    var email = app.Configuration["Bootstrap:Email"];
    var password = app.Configuration["Bootstrap:Password"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length > 256)
        throw new InvalidOperationException("Set Bootstrap:Email and Bootstrap:Password for this command.");
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IAccounts>()
        .BootstrapAsync(email, password, app.Lifetime.ApplicationStopping);
    return;
}

app.UseRateLimiter();
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/api/v1/health"),
    branch => branch.UseAuthentication());
app.UseAuthorization();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    var method = context.Request.Method;
    if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
    {
        var csrf = context.RequestServices.GetRequiredService<IAntiforgery>();
        if (!context.Request.Headers.ContainsKey("X-XSRF-TOKEN") || !await csrf.IsRequestValidAsync(context))
        {
            await Results.Problem(statusCode: 400, title: "Invalid CSRF token.").ExecuteAsync(context);
            return;
        }
    }

    try
    {
        await next();
    }
    catch (DocumentError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, title: error.Message).ExecuteAsync(context);
    }
    catch (PageError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, title: error.Message).ExecuteAsync(context);
    }
    catch (EventError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, title: error.Message).ExecuteAsync(context);
    }
    catch (NewsError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, title: error.Message).ExecuteAsync(context);
    }
    catch (AccountError error) when (!context.Response.HasStarted)
    {
        await Results.Problem(statusCode: error.Status, title: error.Message).ExecuteAsync(context);
    }
});
app.MapControllers();
app.Run();

public partial class Program;
