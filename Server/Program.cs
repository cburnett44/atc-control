using Server;
using Server.OpenSky;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorClient", policy =>
        policy.WithOrigins("https://localhost:7224", "http://localhost:5098")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

builder.Services.AddSignalR();
builder.Services.AddHostedService<LiveTelemetryBroadcaster>();
builder.Services.AddMemoryCache();
builder.Services.AddOptions<OpenSkyOptions>()
    .Bind(builder.Configuration.GetSection(OpenSkyOptions.SectionName))
    .Validate(options =>
        Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out _) &&
        Uri.TryCreate(options.AuthTokenUrl, UriKind.Absolute, out _) &&
        (string.IsNullOrWhiteSpace(options.ClientId) == string.IsNullOrWhiteSpace(options.ClientSecret)),
        "OpenSky configuration is invalid.")
    .ValidateOnStart();
builder.Services.AddHttpClient<OpenSkyTokenProvider>();
builder.Services.AddHttpClient<OpenSkyService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseHttpsRedirection();
app.UseCors("BlazorClient");

app.MapHub<LiveTelemetryHub>("/hubs/live");

app.Run();
