using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace AscendancySGE.Rendering;

public static class BillboardFactory
{
    public static (GeometryModel3D Model, MeshGeometry3D Mesh) CreateQuad(BitmapSource? texture, double width, double height, Color? tint = null)
    {
        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection
            {
                new(-width / 2, -height / 2, 0),
                new(width / 2, -height / 2, 0),
                new(width / 2, height / 2, 0),
                new(-width / 2, height / 2, 0),
            },
            TextureCoordinates = new PointCollection
            {
                new(0, 1),
                new(1, 1),
                new(1, 0),
                new(0, 0),
            },
            TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 },
        };

        Material material;
        if (texture is not null)
        {
            var brush = new ImageBrush(texture)
            {
                Stretch = Stretch.Fill,
                ViewportUnits = BrushMappingMode.RelativeToBoundingBox,
            };
            material = new EmissiveMaterial(brush);
        }
        else
        {
            material = new EmissiveMaterial(new SolidColorBrush(tint ?? Colors.White));
        }

        var model = new GeometryModel3D(mesh, material)
        {
            BackMaterial = material,
        };
        return (model, mesh);
    }

    public static GeometryModel3D CreateDropLine(Color color, double thicknessHint = 1)
    {
        var mesh = new MeshGeometry3D
        {
            Positions = new Point3DCollection
            {
                new(0, 0, 0),
                new(0, 0, 0),
                new(0, 0, 0),
                new(0, 0, 0),
            },
            TriangleIndices = [0, 1, 2, 0, 2, 3],
        };

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var material = new DiffuseMaterial(brush);
        return new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    public static void UpdateDropLine(MeshGeometry3D mesh, Point3D top, Point3D ground, Vector3D cameraRight, double halfWidth = 4)
    {
        var right = cameraRight;

        if (right.LengthSquared < 1e-8)
            right = new Vector3D(1, 0, 0);

        right.Normalize();
        right *= halfWidth;

        mesh.Positions = new Point3DCollection
        {
            top - right,
            top + right,
            ground + right,
            ground - right,
        };
    }

    public static GeometryModel3D CreateSelectionRing(Color color, double radius = 40)
    {
        const int segments = 32;
        const double half = 3.0;
        var mesh = new MeshGeometry3D();
        var positions = new Point3DCollection();
        var indices = new Int32Collection();

        for (var i = 0; i < segments; i++)
        {
            var a0 = i * (Math.PI * 2 / segments);
            var a1 = (i + 1) * (Math.PI * 2 / segments);
            var c0 = new Point3D(Math.Cos(a0) * radius, Math.Sin(a0) * radius, 0);
            var c1 = new Point3D(Math.Cos(a1) * radius, Math.Sin(a1) * radius, 0);
            var o0 = new Point3D(Math.Cos(a0) * (radius + half), Math.Sin(a0) * (radius + half), 0);
            var o1 = new Point3D(Math.Cos(a1) * (radius + half), Math.Sin(a1) * (radius + half), 0);
            var baseIndex = positions.Count;
            positions.Add(c0);
            positions.Add(o0);
            positions.Add(o1);
            positions.Add(c1);
            indices.Add(baseIndex);
            indices.Add(baseIndex + 1);
            indices.Add(baseIndex + 2);
            indices.Add(baseIndex);
            indices.Add(baseIndex + 2);
            indices.Add(baseIndex + 3);
        }

        mesh.Positions = positions;
        mesh.TriangleIndices = indices;

        var brush = new SolidColorBrush(color) { Opacity = 0.85 };
        brush.Freeze();
        var material = new DiffuseMaterial(brush);
        return new GeometryModel3D(mesh, material) { BackMaterial = material };
    }

    public static Matrix3D FaceCamera(Point3D position, Point3D cameraPosition)
    {
        var look = cameraPosition - position;

        if (look.LengthSquared < 1e-8)
            look = new Vector3D(0, 0, 1);

        look.Normalize();

        var up = new Vector3D(0, 1, 0);
        var right = Vector3D.CrossProduct(up, look);
        if (right.LengthSquared < 1e-8)
        {
            up = new Vector3D(0, 0, 1);
            right = Vector3D.CrossProduct(up, look);
        }
        right.Normalize();
        up = Vector3D.CrossProduct(look, right);
        up.Normalize();

        return new Matrix3D(right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, look.X, look.Y, look.Z, 0, position.X, position.Y, position.Z, 1);
    }
}