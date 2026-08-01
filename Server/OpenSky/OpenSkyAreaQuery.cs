namespace Server.OpenSky;

public sealed record OpenSkyAreaQuery
{
    public double MinLatitude { get; init; }

    public double MinLongitude { get; init; }

    public double MaxLatitude { get; init; }

    public double MaxLongitude { get; init; }

    public OpenSkyBoundingBox ToBoundingBox() => new(MinLatitude, MinLongitude, MaxLatitude, MaxLongitude);

    public bool TryValidate(out Dictionary<string, string[]> errors)
    {
        errors = new Dictionary<string, string[]>();

        ValidateRange(nameof(MinLatitude), MinLatitude, -90, 90, errors);
        ValidateRange(nameof(MaxLatitude), MaxLatitude, -90, 90, errors);
        ValidateRange(nameof(MinLongitude), MinLongitude, -180, 180, errors);
        ValidateRange(nameof(MaxLongitude), MaxLongitude, -180, 180, errors);

        if (MaxLatitude <= MinLatitude)
        {
            errors.Add(nameof(MaxLatitude), ["MaxLatitude must be greater than MinLatitude."]);
        }

        if (MaxLongitude <= MinLongitude)
        {
            errors.Add(nameof(MaxLongitude), ["MaxLongitude must be greater than MinLongitude."]);
        }

        var area = AreaInSquareDegrees;
        if (area > OpenSkyService.MaxBoundingBoxAreaSquareDegrees)
        {
            errors.Add(nameof(AreaInSquareDegrees), [$"The requested area is {area:0.##} sq°, which exceeds the 25 sq° OpenSky limit."]);
        }

        return errors.Count == 0;
    }

    public double AreaInSquareDegrees => Math.Abs(MaxLatitude - MinLatitude) * Math.Abs(MaxLongitude - MinLongitude);

    private static void ValidateRange(string key, double value, double minimum, double maximum, Dictionary<string, string[]> errors)
    {
        if (value < minimum || value > maximum)
        {
            errors.Add(key, [$"{key} must be between {minimum} and {maximum}."]);
        }
    }
}