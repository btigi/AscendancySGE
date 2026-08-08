using System.Windows.Media.Media3D;

namespace AscendancySGE.Services;

/// <summary>
/// Maps Ascendancy system-view coordinates into WPF 3D space.
/// Game X/Z are the horizontal plane; game Y is height where negative values move upward.
/// WPF uses Y-up, so we flip the Y axis: WpfY = -GameY.
/// </summary>
public static class GameCoords
{
    /// <summary>Approximate system edge radius in game units.</summary>
    public const double SystemEdge = 2150.0;

    public static Point3D ToWpf(double gameX, double gameY, double gameZ)
        => new(gameX, -gameY, gameZ);

    public static Point3D ToWpf(float gameX, float gameY, float gameZ)
        => ToWpf((double)gameX, gameY, gameZ);

    public static (double X, double Y, double Z) ToGame(Point3D wpf)
        => (wpf.X, -wpf.Y, wpf.Z);

    public static Point3D ToWpfHorizontal(double gameX, double gameZ, double gameYHeld = 0)
        => ToWpf(gameX, gameYHeld, gameZ);

    /// <summary>Project onto the horizontal grid plane (WPF Y = 0).</summary>
    public static Point3D OnGrid(double gameX, double gameZ)
        => new(gameX, 0, gameZ);
}
