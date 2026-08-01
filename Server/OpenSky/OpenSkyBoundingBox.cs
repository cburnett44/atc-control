namespace Server.OpenSky;

public sealed record OpenSkyBoundingBox(double MinLatitude, double MinLongitude, double MaxLatitude, double MaxLongitude)
{
    public double AreaInSquareDegrees => Math.Abs(MaxLatitude - MinLatitude) * Math.Abs(MaxLongitude - MinLongitude);
}