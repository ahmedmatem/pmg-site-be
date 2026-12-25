using Pmg.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var development = builder.Environment.IsDevelopment();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration, development);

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
app.UseExceptionHandler(handler => handler.Run(context =>
    Results.Problem(statusCode: 500, title: "Internal server error").ExecuteAsync(context)));
app.UseStatusCodePages();
if (development)
{
    app.UseCors();
    app.MapOpenApi();
}
app.MapControllers();
app.Run();

public partial class Program;
