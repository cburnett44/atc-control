using ATCControl.Shared;
using Microsoft.AspNetCore.SignalR;
using Server.OpenSky;

namespace Server;

public sealed class LiveTelemetryBroadcaster(IHubContext<LiveTelemetryHub> hubContext, OpenSkyService openSkyService) : BackgroundService
{
    private readonly IHubContext<LiveTelemetryHub> hubContext = hubContext;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                OpenSkyBoundingBox boundingBox = new(32.0, -113.3, 33.9, -111.7);
                AirportDto airport = new(33.4342778, -112.0115833);
                IReadOnlyList<OpenSkyAircraftDto> updates = await openSkyService.GetAircraftAsync(boundingBox, airport, stoppingToken);
                await hubContext.Clients.All.SendAsync("telemetry", updates, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
