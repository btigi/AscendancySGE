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
    private MainViewModel? _vm;
    private bool _rebuildPending;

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

        var projected = _vm.Systems.Select(item =>
        {
            var system = item.System;
            return (Item: item, X: system.X + system.Z * 0.45, Y: -system.Y + system.Z * 0.25);
        }).ToList();

        const double margin = 45;
        var minX = projected.Min(p => p.X);
        var maxX = projected.Max(p => p.X);
        var minY = projected.Min(p => p.Y);
        var maxY = projected.Max(p => p.Y);
        var rangeX = Math.Max(1, maxX - minX);
        var rangeY = Math.Max(1, maxY - minY);
        var availableWidth = Math.Max(1, ActualWidth - margin * 2);
        var availableHeight = Math.Max(1, ActualHeight - margin * 2);
        var scale = Math.Min(availableWidth / rangeX, availableHeight / rangeY);
        var usedWidth = rangeX * scale;
        var usedHeight = rangeY * scale;
        var offsetX = (ActualWidth - usedWidth) / 2;
        var offsetY = (ActualHeight - usedHeight) / 2;

        Point ToScreen(double x, double y) =>
            new(offsetX + (x - minX) * scale, offsetY + (y - minY) * scale);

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
