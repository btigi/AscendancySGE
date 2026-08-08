using System.Windows.Media.Media3D;
using ii.AscendancyLib.Model.Sav;

namespace AscendancySGE.Rendering;

public sealed class SceneObject
{
    public required SceneObjectKind Kind { get; init; }
    public required string Name { get; init; }
    public required ModelVisual3D Visual { get; init; }
    public required Transform3DGroup Transform { get; init; }
    public GeometryModel3D? BillboardModel { get; init; }
    public GeometryModel3D? DropLineModel { get; init; }
    public ModelVisual3D? DropLineVisual { get; init; }
    public GeometryModel3D? SelectionRingModel { get; init; }

    public Planet? Planet { get; init; }

    public StarLane? StarLane { get; init; }

    public bool IsSourceMouth { get; init; }

    public bool IsMovable => Kind is SceneObjectKind.Planet or SceneObjectKind.StarlaneMouth;

    public Point3D GetGamePosition()
    {
        return Kind switch
        {
            SceneObjectKind.Planet when Planet is not null => new Point3D(Planet.X, Planet.Y, Planet.Z),

            // TODO: update ii.AscendancyLib - starlane mouth XYZ are IEEE floats stored in int fields in the SAV layout
            SceneObjectKind.StarlaneMouth when StarLane is not null && IsSourceMouth =>
                new Point3D(
                    BitConverter.Int32BitsToSingle(StarLane.Source_X),
                    BitConverter.Int32BitsToSingle(StarLane.Source_Y),
                    BitConverter.Int32BitsToSingle(StarLane.Source_Z)),
            SceneObjectKind.StarlaneMouth when StarLane is not null =>
                new Point3D(
                    BitConverter.Int32BitsToSingle(StarLane.Destination_X),
                    BitConverter.Int32BitsToSingle(StarLane.Destination_Y),
                    BitConverter.Int32BitsToSingle(StarLane.Destination_Z)),
            _ => new Point3D(0, 0, 0),
        };
    }

    public void SetGamePosition(double x, double y, double z)
    {
        switch (Kind)
        {
            case SceneObjectKind.Planet when Planet is not null:
                Planet.X = (float)x;
                Planet.Y = (float)y;
                Planet.Z = (float)z;
                break;
            case SceneObjectKind.StarlaneMouth when StarLane is not null && IsSourceMouth:
                StarLane.Source_X = BitConverter.SingleToInt32Bits((float)x);
                StarLane.Source_Y = BitConverter.SingleToInt32Bits((float)y);
                StarLane.Source_Z = BitConverter.SingleToInt32Bits((float)z);
                break;
            case SceneObjectKind.StarlaneMouth when StarLane is not null:
                StarLane.Destination_X = BitConverter.SingleToInt32Bits((float)x);
                StarLane.Destination_Y = BitConverter.SingleToInt32Bits((float)y);
                StarLane.Destination_Z = BitConverter.SingleToInt32Bits((float)z);
                break;
        }
    }
}

