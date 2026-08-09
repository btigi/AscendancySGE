using System.Windows.Media;
using System.Windows.Media.Media3D;
using AscendancySGE.Services;
using ii.AscendancyLib.Model.Sav;

namespace AscendancySGE.Rendering;

public sealed class SystemSceneBuilder
{
    private readonly AssetCache _assets;

    public SystemSceneBuilder(AssetCache assets)
    {
        _assets = assets;
    }

    public SystemScene Build(StarSystem system, int systemIndex, SavDocument document)
    {
        var scene = new SystemScene();
        var root = new ModelVisual3D();
        scene.Root = root;
        scene.Grid = GridMesh.CreateCircularGrid();
        root.Children.Add(scene.Grid);

        var starName = SavDocument.CleanName(system.Name);

        // Star at origin
        {
            var sprite = _assets.GetStarSprite(system.StarType);
            const double size = 180.0;
            var (billboard, _) = BillboardFactory.CreateQuad(sprite, size, size);
            var transform = new Transform3DGroup();
            transform.Children.Add(new MatrixTransform3D());
            var visual = new ModelVisual3D { Content = billboard, Transform = transform };
            root.Children.Add(visual);

            var obj = new SceneObject
            {
                Kind = SceneObjectKind.Star,
                Name = $"{starName} ({SavDocument.FormatStarType(system.StarType)})",
                Visual = visual,
                Transform = transform,
                BillboardModel = billboard,
            };
            scene.Objects.Add(obj);
            ApplyPosition(obj, 0, 0, 0, includeDropLine: false);
        }

        foreach (var planet in document.GetPlanets(systemIndex))
        {
            var sprite = _assets.GetPlanetSprite(planet.PlanetType, planet.PlanetSize);
            var size = PlanetBillboardSize(planet.PlanetSize);
            var (billboard, _) = BillboardFactory.CreateQuad(sprite, size, size);
            var drop = BillboardFactory.CreateDropLine(Color.FromRgb(70, 160, 255));
            var ring = BillboardFactory.CreateSelectionRing(Color.FromRgb(255, 220, 80), size * 0.55);
            HideRing(ring);

            var content = new Model3DGroup();
            content.Children.Add(billboard);
            content.Children.Add(ring);

            var transform = new Transform3DGroup();
            transform.Children.Add(new MatrixTransform3D());
            var visual = new ModelVisual3D { Content = content, Transform = transform };
            var dropVisual = new ModelVisual3D { Content = drop };
            root.Children.Add(visual);
            root.Children.Add(dropVisual);

            var name = SavDocument.CleanName(planet.Name);
            if (string.IsNullOrWhiteSpace(name))
                name = $"{starName} {ToRoman(planet.PlanetIndex)}";

            var obj = new SceneObject
            {
                Kind = SceneObjectKind.Planet,
                Name = name,
                Visual = visual,
                Transform = transform,
                BillboardModel = billboard,
                DropLineModel = drop,
                DropLineVisual = dropVisual,
                SelectionRingModel = ring,
                Planet = planet,
            };
            scene.Objects.Add(obj);
            ApplyPosition(obj, planet.X, planet.Y, planet.Z);
        }

        foreach (var (lane, isSource) in document.GetStarlaneMouths(systemIndex))
        {
            var otherIndex = isSource ? lane.DestinationSystem : lane.SourceSystem;
            var other = otherIndex >= 0 && otherIndex < document.Systems.Count ? document.Systems[otherIndex] : null;
            var otherName = other is null ? otherIndex.ToString() : SavDocument.CleanName(other.Name);

            var sprite = _assets.GetLaneMouthSprite(lane.StarlaneType);
            var (billboard, _) = BillboardFactory.CreateQuad(sprite, 120, 120);
            var drop = BillboardFactory.CreateDropLine(Color.FromRgb(120, 220, 255));
            var ring = BillboardFactory.CreateSelectionRing(Color.FromRgb(255, 220, 80), 50);
            HideRing(ring);

            var billboardGroup = new Model3DGroup();
            billboardGroup.Children.Add(billboard);
            billboardGroup.Children.Add(ring);

            var transform = new Transform3DGroup();
            transform.Children.Add(new MatrixTransform3D());
            var billboardVisual = new ModelVisual3D { Content = billboardGroup, Transform = transform };
            var dropVisual = new ModelVisual3D { Content = drop };
            root.Children.Add(billboardVisual);
            root.Children.Add(dropVisual);

            var obj = new SceneObject
            {
                Kind = SceneObjectKind.StarlaneMouth,
                Name = $"Starlane to {otherName}",
                Visual = billboardVisual,
                Transform = transform,
                BillboardModel = billboard,
                DropLineModel = drop,
                DropLineVisual = dropVisual,
                SelectionRingModel = ring,
                StarLane = lane,
                IsSourceMouth = isSource,
            };
            scene.Objects.Add(obj);

            var pos = obj.GetGamePosition();
            ApplyPosition(obj, pos.X, pos.Y, pos.Z);
        }

        return scene;
    }

    public static void ApplyPosition(SceneObject obj, double gameX, double gameY, double gameZ, bool includeDropLine = true)
    {
        var wpf = GameCoords.ToWpf(gameX, gameY, gameZ);
        if (obj.Transform.Children[0] is MatrixTransform3D mt)
        {
            var m = mt.Matrix;
            // If orientation not yet set, use identity axes
            if (Math.Abs(m.M11) + Math.Abs(m.M22) + Math.Abs(m.M33) < 1e-6)
            {
                m = Matrix3D.Identity;
            }
            m.OffsetX = wpf.X;
            m.OffsetY = wpf.Y;
            m.OffsetZ = wpf.Z;
            mt.Matrix = m;
        }

        if (includeDropLine && obj.DropLineModel?.Geometry is MeshGeometry3D dropMesh)
        {
            var ground = new Point3D(wpf.X, 0, wpf.Z);
            BillboardFactory.UpdateDropLine(dropMesh, wpf, ground, new Vector3D(1, 0, 0));
        }
    }

    public static void UpdateBillboardOrientation(SceneObject obj, Point3D cameraPosition)
    {
        Point3D wpf;
        if (obj.Kind == SceneObjectKind.Star)
            wpf = new Point3D(0, 0, 0);
        else
        {
            var game = obj.GetGamePosition();
            wpf = GameCoords.ToWpf(game.X, game.Y, game.Z);
        }

        var matrix = BillboardFactory.FaceCamera(wpf, cameraPosition);
        if (obj.Transform.Children[0] is MatrixTransform3D mt)
            mt.Matrix = matrix;

        if (obj.DropLineModel?.Geometry is MeshGeometry3D dropMesh)
        {
            var ground = new Point3D(wpf.X, 0, wpf.Z);
            var look = cameraPosition - wpf;
            var up = new Vector3D(0, 1, 0);
            var right = Vector3D.CrossProduct(up, look);
            if (right.LengthSquared < 1e-8)
                right = new Vector3D(1, 0, 0);
            BillboardFactory.UpdateDropLine(dropMesh, wpf, ground, right);
        }
    }

    public static void SetSelected(SceneObject? previous, SceneObject? next)
    {
        SetRingVisible(previous, false);
        SetRingVisible(next, true);
    }

    private static void HideRing(GeometryModel3D ring)
    {
        var brush = new SolidColorBrush(Colors.Transparent);
        brush.Freeze();
        var mat = new DiffuseMaterial(brush);
        ring.Material = mat;
        ring.BackMaterial = mat;
    }

    private static void SetRingVisible(SceneObject? obj, bool visible)
    {
        if (obj?.SelectionRingModel is null)
            return;
        var brush = new SolidColorBrush(visible ? Color.FromRgb(255, 220, 80) : Colors.Transparent)
        {
            Opacity = visible ? 0.9 : 0,
        };
        brush.Freeze();
        var mat = new DiffuseMaterial(brush);
        obj.SelectionRingModel.Material = mat;
        obj.SelectionRingModel.BackMaterial = mat;
    }

    private static double PlanetBillboardSize(ii.AscendancyLib.Model.Sav.Enum.PlanetSize size) => size switch
    {
        ii.AscendancyLib.Model.Sav.Enum.PlanetSize.Tiny => 70,
        ii.AscendancyLib.Model.Sav.Enum.PlanetSize.Small => 90,
        ii.AscendancyLib.Model.Sav.Enum.PlanetSize.Medium => 110,
        ii.AscendancyLib.Model.Sav.Enum.PlanetSize.Large => 140,
        ii.AscendancyLib.Model.Sav.Enum.PlanetSize.Enormous => 170,
        _ => 100,
    };

    private static string ToRoman(int number) => number switch
    {
        1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V",
        6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X",
        _ => number.ToString(),
    };
}

public sealed class SystemScene
{
    public ModelVisual3D Root { get; set; } = new();
    public ModelVisual3D? Grid { get; set; }
    public List<SceneObject> Objects { get; } = [];
    public List<ModelVisual3D> Decorations { get; } = [];
}