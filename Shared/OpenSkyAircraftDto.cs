namespace ATCControl.Shared;

public sealed record OpenSkyAircraftDto(
    string Icao24,
    string? CallSign,
    string? OriginCountry,
    double? Latitude,
    double? Longitude,
    double? AltitudeFeet,
    double? GroundSpeedKnots,
    double? TrackDegrees,
    bool OnGround,
    DateTimeOffset? LastContact,
    int? Category,
    double? AirportDistance);