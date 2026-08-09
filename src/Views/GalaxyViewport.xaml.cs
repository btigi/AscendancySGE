using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AscendancySGE.ViewModels;

namespace AscendancySGE.Views;

public partial class GalaxyViewport : UserControl
{
    private const double StarSize = 28;
    private const double RotationSensitivity = 0.007;
    private MainViewModel? _vm;
    private bool _rebuildPending;
    private bool _isRotating;
    private Point _lastMousePosition;
    private double _yaw;
    private double _pitch;

    public GalaxyViewport()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            AttachViewModel(DataContext as MainViewModel);
            RebuildMap();
        };
        Unloaded += (_, _) => AttachViewModel(null);
        DataContextChanged += (_, _) => AttachViewModel(DataContext as MainViewModel);
        SizeChanged += (_, _) => RebuildMap();
        PreviewMouseRightButtonDown += OnRightButtonDown;
        PreviewMouseRightButtonUp += OnRightButtonUp;
        PreviewMouseMove += OnMouseMove;
    }

    public void ResetView()
    {
        _yaw = 0;
        _pitch = 0;
        RebuildMap();
    }

    private void OnRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_vm?.Systems.Count <= 0)
            return;

        _isRotating = true;
        _lastMousePosition = e.GetPosition(this);
        CaptureMouse();
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void OnRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isRotating)
            return;

        _isRotating = false;
        ReleaseMouseCapture();
        ClearValue(CursorProperty);
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isRotating)
            return;

        if (e.RightButton != MouseButtonState.Pressed)
        {
            _isRotating = false;
            ReleaseMouseCapture();
            ClearValue(CursorProperty);
            return;
        }

        var position = e.GetPosition(this);
        var delta = position - _lastMousePosition;
        _lastMousePosition = position;

        if (delta.X == 0 && delta.Y == 0)
            return;

        _yaw = NormalizeAngle(_yaw + delta.X * RotationSensitivity);
        _pitch = NormalizeAngle(_pitch - delta.Y * RotationSensitivity);
        RebuildMap();
        e.Handled = true;
    }

    private static double NormalizeAngle(double angle)
    {
        const double fullTurn = Math.PI * 2;
        angle %= fullTurn;
        return angle < 0 ? angle + fullTurn : angle;
    }

    private void AttachViewModel(MainViewModel? vm)
    {
        if (ReferenceEquals(_vm, vm))
            return;

        if (_vm is not null)
            _vm.Systems.CollectionChanged -= OnSystemsChanged;

        _vm = vm;
        if (_vm is not null)
            _vm.Systems.CollectionChanged += OnSystemsChanged;

        RebuildMap();
    }

    private void OnSystemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_rebuildPending)
            return;

        _rebuildPending = true;
        Dispatcher.BeginInvoke(() =>
        {
            _rebuildPending = false;
            RebuildMap();
        });
    }

    private void RebuildMap()
    {
        MapCanvas.Children.Clear();
        if (_vm is null || _vm.Systems.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        var minWorldX = _vm.Systems.Min(item => (double)item.System.X);
        var maxWorldX = _vm.Systems.Max(item => (double)item.System.X);
        var minWorldY = _vm.Systems.Min(item => (double)item.System.Y);
        var maxWorldY = _vm.Systems.Max(item => (double)item.System.Y);
        var minWorldZ = _vm.Systems.Min(item => (double)item.System.Z);
        var maxWorldZ = _vm.Systems.Max(item => (double)item.System.Z);
        var centerX = (minWorldX + maxWorldX) / 2;
        var centerY = (minWorldY + maxWorldY) / 2;
        var centerZ = (minWorldZ + maxWorldZ) / 2;
        var cosYaw = Math.Cos(_yaw);
        var sinYaw = Math.Sin(_yaw);
        var cosPitch = Math.Cos(_pitch);
        var sinPitch = Math.Sin(_pitch);

        var projected = _vm.Systems.Select(item =>
        {
            var system = item.System;
            var x = system.X - centerX;
            var y = system.Y - centerY;
            var z = system.Z - centerZ;

            var yawedX = x * cosYaw + z * sinYaw;
            var yawedZ = -x * sinYaw + z * cosYaw;
            var pitchedY = y * cosPitch - yawedZ * sinPitch;
            var pitchedZ = y * sinPitch + yawedZ * cosPitch;

            return (Item: item, X: yawedX + pitchedZ * 0.45, Y: -pitchedY + pitchedZ * 0.25);
        }).ToList();

        const double margin = 45;
        var availableWidth = Math.Max(1, ActualWidth - margin * 2);
        var availableHeight = Math.Max(1, ActualHeight - margin * 2);
        var radius = Math.Max(1, _vm.Systems.Max(item =>
        {
            var x = item.System.X - centerX;
            var y = item.System.Y - centerY;
            var z = item.System.Z - centerZ;
            return Math.Sqrt(x * x + y * y + z * z);
        }));
        var projectedRadiusX = radius * Math.Sqrt(1 + 0.45 * 0.45);
        var projectedRadiusY = radius * Math.Sqrt(1 + 0.25 * 0.25);
        var scale = Math.Min(
            availableWidth / (projectedRadiusX * 2),
            availableHeight / (projectedRadiusY * 2));

        Point ToScreen(double x, double y) => new(ActualWidth / 2 + x * scale, ActualHeight / 2 + y * scale);

        var positions = projected.ToDictionary(p => p.Item.Index, p => ToScreen(p.X, p.Y));
        if (_vm.Document.File is { } file)
        {
            foreach (var lane in file.StarLanes)
            {
                if (!positions.TryGetValue(lane.SourceSystem, out var source) ||
                    !positions.TryGetValue(lane.DestinationSystem, out var destination))
                    continue;

                MapCanvas.Children.Add(new Line
                {
                    X1 = source.X,
                    Y1 = source.Y,
                    X2 = destination.X,
                    Y2 = destination.Y,
                    Stroke = new SolidColorBrush(Color.FromRgb(34, 82, 103)),
                    StrokeThickness = 1,
                    Opacity = 0.7,
                    IsHitTestVisible = false,
                });
            }
        }

        foreach (var point in projected)
        {
            var position = positions[point.Item.Index];
            var star = CreateStarVisual(point.Item);
            Canvas.SetLeft(star, position.X - StarSize / 2);
            Canvas.SetTop(star, position.Y - StarSize / 2);
            Panel.SetZIndex(star, 1);
            MapCanvas.Children.Add(star);
        }
    }

    private FrameworkElement CreateStarVisual(SystemListItem item)
    {
        FrameworkElement visual;
        try
        {
            visual = new Image
            {
                Source = _vm!.Assets.GetStarSprite(item.System.StarType),
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false,
            };
        }
        catch
        {
            visual = new Ellipse
            {
                Fill = new SolidColorBrush(StarColor(item.Index)),
                Stroke = Brushes.White,
                StrokeThickness = 0.5,
                Margin = new Thickness(8),
                IsHitTestVisible = false,
            };
        }

        var hitTarget = new Grid
        {
            Width = StarSize,
            Height = StarSize,
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = item.Name,
        };
        hitTarget.Children.Add(visual);
        hitTarget.MouseEnter += (_, _) => _vm?.SetHoveredStar(item);
        hitTarget.MouseLeave += (_, _) => _vm?.SetHoveredStar(null);
        hitTarget.MouseLeftButtonDown += (_, e) =>
        {
            _vm?.ShowSystem(item);
            e.Handled = true;
        };
        return hitTarget;
    }

    private static Color StarColor(int index)
    {
        Color[] colors =
        [
            Colors.DeepSkyBlue, Colors.Orange, Colors.Red, Colors.Gold,
            Colors.Cyan, Colors.White, Colors.LimeGreen, Colors.Orchid,
        ];
        return colors[index % colors.Length];
    }
}
