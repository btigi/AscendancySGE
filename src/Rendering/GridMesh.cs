using System.Windows.Media;
using System.Windows.Media.Media3D;
using AscendancySGE.Services;

namespace AscendancySGE.Rendering;

public static class GridMesh
{
    public static ModelVisual3D CreateCircularGrid(
        double radius = GameCoords.SystemEdge,
        int rings = 6,
        int spokes = 16,
        Color? color = null)
    {
        var c = color ?? Color.FromRgb(40, 120, 220);
        var group = new Model3DGroup();

        for (var r = 1; r <= rings; r++)
        {
            var rad = radius * r / rings;
            group.Children.Add(CreateRing(rad, 64, c, r == rings ? 0.9 : 0.45));
        }

        for (var s = 0; s < spokes; s++)
        {
            var angle = s * (Math.PI * 2 / spokes);
            var x = Math.Cos(angle) * radius;
            var z = Math.Sin(angle) * radius;
            group.Children.Add(CreateSegment(new Point3D(0, 0, 0), new Point3D(x, 0, z), c, 0.35));
        }

        // Axes hint
        group.Children.Add(CreateSegment(new Point3D(-radius, 0, 0), new Point3D(radius, 0, 0), Color.FromRgb(60, 90, 140), 0.25));
        group.Children.Add(CreateSegment(new Point3D(0, 0, -radius), new Point3D(0, 0, radius), Color.FromRgb(60, 90, 140), 0.25));

        return new ModelVisual3D { Content = group };
    }

    private static GeometryModel3D CreateRing(double radius, int segments, Color color, double opacity)
    {
        var group = new Model3DGroup();
        for (var i = 0; i < segments; i++)
        {
            var a0 = i * (Math.PI * 2 / segments);
            var a1 = (i + 1) * (Math.PI * 2 / segments);
            var p0 = new Point3D(Math.Cos(a0) * radius, 0, Math.Sin(a0) * radius);
            var p1 = new Point3D(Math.Cos(a1) * radius, 0, Math.Sin(a1) * radius);
            group.Children.Add(CreateSegment(p0, p1, color, opacity));
        }
        // Flatten into one model via first child path — use a single mesh instead
        return Flatten(group, color, opacity);
    }

    private static GeometryModel3D Flatten(Model3DGroup group, Color color, double opacity)
    {
        var mesh = new MeshGeometry3D();
        var positions = new Point3DCollection();
        var indices = new Int32Collection();
        foreach (GeometryModel3D child in group.Children)
        {
            var src = (MeshGeometry3D)child.Geometry;
            var baseIndex = positions.Count;
            foreach (var p in src.Positions)
                positions.Add(p);
            foreach (var i in src.TriangleIndices)
                indices.Add(baseIndex + i);
        }
        mesh.Positions = positions;
        mesh.TriangleIndices = indices;
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        var material = new DiffuseMaterial(brush);
        return new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    public static GeometryModel3D CreateSegment(Point3D a, Point3D b, Color color, double opacity, double halfWidth = 3)
    {
        var dir = b - a;
        if (dir.LengthSquared < 1e-8)
            dir = new Vector3D(1, 0, 0);
        dir.Normalize();

        var up = Math.Abs(dir.Y) > 0.9 ? new Vector3D(1, 0, 0) : new Vector3D(0, 1, 0);
        var side = Vector3D.CrossProduct(dir, up);
        side.Normalize();
        side *= halfWidth;

        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection
            {
                a - side,
                a + side,
                b + side,
                b - side,
            },
            TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 },
        };

        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        var material = new DiffuseMaterial(brush);
        return new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    public static ModelVisual3D CreateLaneDirectionHint(Point3D mouth, Point3D toward, Color color)
    {
        var model = CreateSegment(mouth, toward, color, 0.55, 5);
        return new ModelVisual3D { Content = model };
    }
}
