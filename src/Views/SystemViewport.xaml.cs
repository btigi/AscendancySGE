using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using AscendancySGE.Interaction;
using AscendancySGE.Rendering;
using AscendancySGE.Services;
using AscendancySGE.ViewModels;

namespace AscendancySGE.Views;

public partial class SystemViewport : UserControl
{
    private MainViewModel? _vm;
    private SystemScene? _scene;
    private ModelVisual3D? _sceneRoot;
    private bool _renderingHooked;

    public SystemViewport()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        MouseWheel += OnMouseWheel;
        MouseMove += OnMouseMove;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonDown += OnLeftDown;
        MouseRightButtonDown += OnRightDown;
        DataContextChanged += (_, _) => AttachVm(DataContext as MainViewModel);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachVm(DataContext as MainViewModel);
        if (!_renderingHooked)
        {
            CompositionTarget.Rendering += OnRendering;
            _renderingHooked = true;
        }
        Focus();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _vm?.SetHoveredObject(null);
        if (_renderingHooked)
        {
            CompositionTarget.Rendering -= OnRendering;
            _renderingHooked = false;
        }
        DetachVm();
    }

    private void AttachVm(MainViewModel? vm)
    {
        if (ReferenceEquals(_vm, vm))
            return;
        DetachVm();
        _vm = vm;
        if (_vm is null)
            return;
        _vm.SystemSelectionChanged += OnSystemSelectionChanged;
        _vm.SelectionMoved += OnSelectionMoved;
        RebuildScene();
    }

    private void DetachVm()
    {
        if (_vm is null)
            return;
        _vm.SystemSelectionChanged -= OnSystemSelectionChanged;
        _vm.SelectionMoved -= OnSelectionMoved;
        _vm = null;
    }

    private void OnSystemSelectionChanged(object? sender, EventArgs e) => RebuildScene();

    private void OnSelectionMoved(object? sender, SceneObject e)
    {
        OrientBillboards();
    }

    private void RebuildScene()
    {
        if (_vm is null)
            return;

        _vm.SetHoveredObject(null);
        if (_vm.DragController.IsDragging)
            _vm.DragController.Cancel();

        if (_sceneRoot is not null)
        {
            Viewport.Children.Remove(_sceneRoot);
            _sceneRoot = null;
        }
        _scene = null;

        if (_vm.SelectedSystem is null || !_vm.Document.HasFile)
            return;

        var selected = _vm.SelectedSystem;
        _scene = _vm.SceneBuilder.Build(selected.System, selected.Index, _vm.Document);
        _sceneRoot = _scene.Root;
        Viewport.Children.Add(_sceneRoot);
        _vm.SelectedObject = null;
        OrientBillboards();
    }

    private void OnRendering(object? sender, EventArgs e) => OrientBillboards();

    private void OrientBillboards()
    {
        if (_scene is null)
            return;
        var camPos = Camera.Position;
        foreach (var obj in _scene.Objects)
            SystemSceneBuilder.UpdateBillboardOrientation(obj, camPos);
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        const double stepAmount = 120.0;
        const int ClosestZoom = 600;
        const int FurthestZoom = 8000;

        var look = Camera.LookDirection;
        look.Normalize();
        var step = e.Delta > 0 ? stepAmount : -stepAmount;
        var next = Camera.Position + look * step;
        var dist = new Vector3D(next.X, next.Y, next.Z).Length;
        if (dist is >= ClosestZoom and <= FurthestZoom)
            Camera.Position = next;
        e.Handled = true;
    }

    private void OnLeftDown(object sender, MouseButtonEventArgs e)
    {
        if (_vm is null || _scene is null)
            return;
        Focus();
        var pos = e.GetPosition(Viewport);
        var drag = _vm.DragController;

        if (drag.Phase == DragPhase.Idle)
        {
            var hit = HitTestObject(pos);
            var wasSelected = ReferenceEquals(_vm.SelectedObject, hit);
            Select(hit);
            if (!wasSelected || hit is null || !hit.IsMovable)
                return;

            drag.BeginOrAdvance(hit);
            // Anchor the grab point so the object keeps its offset from the cursor
            drag.UpdateFromMouse(RayIntersectHorizontalPlane(pos, drag.WorkingWpfY), null);
        }
        else if (drag.Phase == DragPhase.HorizontalBound)
        {
            drag.BeginOrAdvance(null);
            drag.UpdateFromMouse(null, RayIntersectVerticalPlane(pos, drag.Target!));
        }
        else if (drag.Phase == DragPhase.HeightBound)
        {
            drag.BeginOrAdvance(null);
            _vm.NotifyCommittedMove();
        }

        e.Handled = true;
    }

    private void OnRightDown(object sender, MouseButtonEventArgs e)
    {
        if (_vm is null)
            return;
        if (_vm.DragController.IsDragging)
        {
            _vm.DragController.Cancel();
            OrientBillboards();
            if (_vm.SelectedObject is { } sel)
                _vm.RefreshSelectionReadout(sel);
            e.Handled = true;
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_vm is null)
            return;

        var pos = e.GetPosition(Viewport);
        var drag = _vm.DragController;

        if (!drag.IsDragging || drag.Target is null)
        {
            _vm.SetHoveredObject(HitTestObject(pos));
            return;
        }

        drag.UpdateFromMouse(RayIntersectHorizontalPlane(pos, drag.WorkingWpfY), RayIntersectVerticalPlane(pos, drag.Target));
        OrientBillboards();
    }

    private void OnMouseLeave(object sender, MouseEventArgs e) => _vm?.SetHoveredObject(null);

    private Point3D? RayIntersectHorizontalPlane(Point screenPos, double wpfY)
    {
        if (!TryGetRay(screenPos, out var origin, out var direction))
            return null;
        // If the ray is 'too parallel' we end up flying off into the horizon
        if (Math.Abs(direction.Y) < 0.02)
            return null;
        var t = (wpfY - origin.Y) / direction.Y;
        if (t <= 0)
            return null;
        return origin + direction * t;
    }

    private Point3D? RayIntersectVerticalPlane(Point screenPos, SceneObject target)
    {
        if (!TryGetRay(screenPos, out var origin, out var direction))
            return null;

        var game = target.GetGamePosition();
        var center = GameCoords.ToWpf(game.X, game.Y, game.Z);

        var normal = new Vector3D(Camera.LookDirection.X, 0, Camera.LookDirection.Z);
        if (normal.LengthSquared < 1e-8)
            normal = new Vector3D(0, 0, 1);
        normal.Normalize();

        var denom = Vector3D.DotProduct(normal, direction);
        if (Math.Abs(denom) < 0.02)
            return null;
        var t = Vector3D.DotProduct(normal, center - origin) / denom;
        if (t <= 0)
            return null;
        var hit = origin + direction * t;
        return new Point3D(center.X, hit.Y, center.Z);
    }

    private bool TryGetRay(Point screenPos, out Point3D origin, out Vector3D direction)
    {
        origin = default;
        direction = default;
        if (!ViewportMath.TryGetTotalTransform(Viewport, Camera, out var matrix) || !matrix.HasInverse)
            return false;

        var inv = matrix;
        inv.Invert();
        var near = inv.Transform(new Point3D(screenPos.X, screenPos.Y, 0));
        var far = inv.Transform(new Point3D(screenPos.X, screenPos.Y, 1));
        origin = near;
        direction = far - near;
        if (direction.LengthSquared < 1e-12)
            return false;
        direction.Normalize();
        return true;
    }

    private void Select(SceneObject? obj)
    {
        if (_vm is null)
            return;
        SystemSceneBuilder.SetSelected(_vm.SelectedObject, obj);
        _vm.SelectedObject = obj;
    }

    private SceneObject? HitTestObject(Point screenPos)
    {
        if (_scene is null)
            return null;

        SceneObject? picked = null;
        VisualTreeHelper.HitTest(
            Viewport,
            _ => HitTestFilterBehavior.Continue,
            result =>
            {
                if (result is not RayMeshGeometry3DHitTestResult meshHit)
                    return HitTestResultBehavior.Continue;

                foreach (var obj in _scene.Objects)
                {
                    if (IsGeometryInVisual(obj, meshHit.MeshHit))
                    {
                        picked = obj;
                        return HitTestResultBehavior.Stop;
                    }
                }
                return HitTestResultBehavior.Continue;
            },
            new PointHitTestParameters(screenPos));

        if (picked is not null)
            return picked;

        const double threshold = 36;
        double best = threshold;
        SceneObject? nearest = null;
        foreach (var obj in _scene.Objects.Where(o => o.IsMovable))
        {
            var game = obj.GetGamePosition();
            var wpf = GameCoords.ToWpf(game.X, game.Y, game.Z);
            if (!TryProject(wpf, out var sp)) continue;
            var d = (sp - screenPos).Length;
            if (d < best)
            {
                best = d;
                nearest = obj;
            }
        }
        return nearest;
    }

    private static bool IsGeometryInVisual(SceneObject obj, MeshGeometry3D mesh)
    {
        if (obj.BillboardModel?.Geometry == mesh)
            return true;
        if (obj.DropLineModel?.Geometry == mesh)
            return true;
        if (obj.SelectionRingModel?.Geometry == mesh)
            return true;
        if (obj.Visual.Content is Model3DGroup group)
        {
            foreach (var child in group.Children)
            {
                if (child is GeometryModel3D gm && gm.Geometry == mesh)
                    return true;
                if (child is Model3DGroup nested)
                {
                    foreach (var n in nested.Children)
                    {
                        if (n is GeometryModel3D ngm && ngm.Geometry == mesh)
                            return true;
                    }
                }
            }
        }
        return false;
    }

    private bool TryProject(Point3D world, out Point screen)
    {
        screen = default;
        if (!ViewportMath.TryGetTotalTransform(Viewport, Camera, out var matrix))
            return false;
        var p = matrix.Transform(world);
        if (double.IsNaN(p.X) || double.IsNaN(p.Y))
            return false;
        screen = new Point(p.X, p.Y);
        return true;
    }
}

public static class ViewportMath
{
    public static bool TryGetTotalTransform(Viewport3D viewport, PerspectiveCamera camera, out Matrix3D matrix)
    {
        matrix = default;
        if (viewport.ActualWidth <= 0 || viewport.ActualHeight <= 0)
            return false;

        var aspect = viewport.ActualWidth / viewport.ActualHeight;
        var view = LookAtRH(camera.Position, camera.Position + camera.LookDirection, camera.UpDirection);
        var zn = camera.NearPlaneDistance > 0 ? camera.NearPlaneDistance : 0.125;
        var zf = double.IsInfinity(camera.FarPlaneDistance) || camera.FarPlaneDistance <= zn ? 100000.0 : camera.FarPlaneDistance;
        var proj = PerspectiveFovHorizontalRH(camera.FieldOfView, aspect, zn, zf);
        var hom = HomogeneousToViewport(viewport.ActualWidth, viewport.ActualHeight);
        matrix = view * proj * hom;
        return true;
    }

    private static Matrix3D LookAtRH(Point3D eye, Point3D center, Vector3D up)
    {
        var z = eye - center;
        z.Normalize();
        var x = Vector3D.CrossProduct(up, z);
        x.Normalize();
        var y = Vector3D.CrossProduct(z, x);
        var eyeV = new Vector3D(eye.X, eye.Y, eye.Z);

        return new Matrix3D(
            x.X, y.X, z.X, 0,
            x.Y, y.Y, z.Y, 0,
            x.Z, y.Z, z.Z, 0,
            -Vector3D.DotProduct(x, eyeV),
            -Vector3D.DotProduct(y, eyeV),
            -Vector3D.DotProduct(z, eyeV),
            1);
    }

    private static Matrix3D PerspectiveFovHorizontalRH(double fovDegrees, double aspect, double zn, double zf)
    {
        var fov = fovDegrees * Math.PI / 180.0;
        var xScale = 1.0 / Math.Tan(fov / 2);
        var yScale = xScale * aspect;

        return new Matrix3D(
            xScale, 0, 0, 0,
            0, yScale, 0, 0,
            0, 0, zf / (zn - zf), -1,
            0, 0, zn * zf / (zn - zf), 0);
    }

    private static Matrix3D HomogeneousToViewport(double width, double height) =>
        new(
            width / 2, 0, 0, 0,
            0, -height / 2, 0, 0,
            0, 0, 1, 0,
            width / 2, height / 2, 0, 1);
}