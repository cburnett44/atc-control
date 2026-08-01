using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using ATCControl.Shared;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Server.OpenSky;

public sealed class OpenSkyService(HttpClient httpClient, OpenSkyTokenProvider tokenProvider, IOptions<OpenSkyOptions> options, ILogger<OpenSkyService> logger)
{
    public const double MaxBoundingBoxAreaSquareDegrees = 25;

    private readonly HttpClient httpClient = httpClient;
    private readonly OpenSkyTokenProvider tokenProvider = tokenProvider;
    private readonly OpenSkyOptions options = options.Value;
    private readonly ILogger<OpenSkyService> logger = logger;

    public async Task<IReadOnlyList<OpenSkyAircraftDto>> GetAircraftAsync(OpenSkyBoundingBox boundingBox, AirportDto airport, CancellationToken cancellationToken)
    {
        if (boundingBox.AreaInSquareDegrees > MaxBoundingBoxAreaSquareDegrees)
        {
            throw new ArgumentOutOfRangeException(nameof(boundingBox), $"OpenSky limits bounding box requests to {MaxBoundingBoxAreaSquareDegrees} sq° or less.");
        }

        var query = new Dictionary<string, string?>
        {
            ["lamin"] = boundingBox.MinLatitude.ToString(CultureInfo.InvariantCulture),
            ["lomin"] = boundingBox.MinLongitude.ToString(CultureInfo.InvariantCulture),
            ["lamax"] = boundingBox.MaxLatitude.ToString(CultureInfo.InvariantCulture),
            ["lomax"] = boundingBox.MaxLongitude.ToString(CultureInfo.InvariantCulture),
            ["extended"] = "1"
        };

        var requestUri = QueryHelpers.AddQueryString("states/all", query);

        var apiBaseUri = EnsureTrailingSlash(new Uri(options.ApiBaseUrl, UriKind.Absolute));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(apiBaseUri, requestUri));

        var accessToken = await tokenProvider.GetAccessTokenAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty("states", out var statesElement) || statesElement.ValueKind != JsonValueKind.Array)
        {
            logger.LogWarning("OpenSky response did not contain a states array.");
            return [];
        }

        var aircraft = new List<OpenSkyAircraftDto>();
        foreach (var state in statesElement.EnumerateArray())
        {
            if (state.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var aircraftDto = MapStateVector(state, airport);
            if (aircraftDto is not null)
            {
                aircraft.Add(aircraftDto);
            }
        }

        return aircraft;
    }

    private static OpenSkyAircraftDto? MapStateVector(JsonElement state, AirportDto airport)
    {
        if (state.GetArrayLength() < 18)
        {
            return null;
        }

        var latitude = ReadNullableDouble(state[6]);
        var longitude = ReadNullableDouble(state[5]);

        if (latitude is null || longitude is null)
        {
            return null;
        }

        return new OpenSkyAircraftDto(
            Icao24: state[0].GetString() ?? string.Empty,
            CallSign: ReadNullableString(state[1]),
            OriginCountry: ReadNullableString(state[2]),
            Latitude: latitude,
            Longitude: longitude,
            AltitudeFeet: ConvertMetersToFeet(ReadNullableDouble(state[13]) ?? ReadNullableDouble(state[7])),
            GroundSpeedKnots: ConvertMetersPerSecondToKnots(ReadNullableDouble(state[9])),
            TrackDegrees: ReadNullableDouble(state[10]),
            OnGround: state[8].GetBoolean(),
            LastContact: ReadNullableUnixTimeSeconds(state[4]),
            Category: ReadNullableInt32(state[17]),
            AirportDistance: CalculateNauticalMiles(airport.Latitude, airport.Longitude, latitude.Value, longitude.Value));
    }

    private static string? ReadNullableString(JsonElement element)
    {
        return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : element.GetString()?.Trim();
    }

    private static double? ReadNullableDouble(JsonElement element)
    {
        return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : element.GetDouble();
    }

    private static int? ReadNullableInt32(JsonElement element)
    {
        return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : element.GetInt32();
    }

    private static DateTimeOffset? ReadNullableUnixTimeSeconds(JsonElement element)
    {
        return element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : DateTimeOffset.FromUnixTimeSeconds(element.GetInt64());
    }

    private static double? ConvertMetersToFeet(double? meters) => meters is null ? null : meters * 3.280839895;

    private static double? ConvertMetersPerSecondToKnots(double? metersPerSecond) => metersPerSecond is null ? null : metersPerSecond * 1.943844492;

    private static double CalculateNauticalMiles(double startLatitude, double startLongitude, double endLatitude, double endLongitude)
    {
        const double earthRadiusNauticalMiles = 3440.065;

        var startLatitudeRadians = DegreesToRadians(startLatitude);
        var endLatitudeRadians = DegreesToRadians(endLatitude);
        var deltaLatitudeRadians = DegreesToRadians(endLatitude - startLatitude);
        var deltaLongitudeRadians = DegreesToRadians(endLongitude - startLongitude);

        var a = Math.Pow(Math.Sin(deltaLatitudeRadians / 2), 2) +
                Math.Cos(startLatitudeRadians) * Math.Cos(endLatitudeRadians) *
                Math.Pow(Math.Sin(deltaLongitudeRadians / 2), 2);

        var centralAngle = 2 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        return earthRadiusNauticalMiles * centralAngle;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;

    private static Uri EnsureTrailingSlash(Uri uri)
    {
        var builder = new UriBuilder(uri);
        if (!builder.Path.EndsWith('/'))
        {
            builder.Path += '/';
        }

        return builder.Uri;
    }
}