using ATCControl.Shared;
using Microsoft.AspNetCore.SignalR.Client;

namespace Blazor.Services;

public sealed class LiveTelemetryClient : IAsyncDisposable
{
    private readonly HubConnection connection;
    private IReadOnlyList<OpenSkyAircraftDto> flights = [];
    private readonly Lock gate = new();

    public LiveTelemetryClient(IConfiguration configuration)
    {
        var serverBaseUrl = configuration["BackendBaseUrl"]
            ?? throw new InvalidOperationException("Missing BackendBaseUrl configuration for SignalR.");

        var hubUrl = new Uri(new Uri(serverBaseUrl.TrimEnd('/') + "/"), "hubs/live");

        connection = new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect()
            .Build();

        connection.Reconnecting += _ =>
        {
            StateChanged?.Invoke();
            return Task.CompletedTask;
        };

        connection.Reconnected += _ =>
        {
            StateChanged?.Invoke();
            return Task.CompletedTask;
        };

        connection.Closed += _ =>
        {
            StateChanged?.Invoke();
            return Task.CompletedTask;
        };

        connection.On<IReadOnlyList<OpenSkyAircraftDto>>("telemetry", newFlights =>
        {
            lock (gate)
            {
                flights = [.. newFlights.OrderBy(aircraft => aircraft.AirportDistance ?? double.MaxValue)
                    .ThenBy(aircraft => aircraft.CallSign ?? aircraft.Icao24)];
            }

            Changed?.Invoke();
        });
    }

    public event Action? Changed;
    public event Action? StateChanged;

    public HubConnectionState State => connection.State;

    public IReadOnlyList<OpenSkyAircraftDto> Updates
    {
        get
        {
            lock (gate)
            {
                return [.. flights];
            }
        }
    }

    public async Task StartAsync()
    {
        if (connection.State == HubConnectionState.Disconnected)
        {
            await connection.StartAsync();
            StateChanged?.Invoke();
        }
    }

    public async ValueTask DisposeAsync() => await connection.DisposeAsync();
}
