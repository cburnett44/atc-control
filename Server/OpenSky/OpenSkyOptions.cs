namespace Server.OpenSky;

public sealed class OpenSkyOptions
{
    public const string SectionName = "OpenSky";

    public string ApiBaseUrl { get; set; } = "https://opensky-network.org/api/";

    public string AuthTokenUrl { get; set; } = "https://auth.opensky-network.org/auth/realms/opensky-network/protocol/openid-connect/token";

    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public bool HasCredentials => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}