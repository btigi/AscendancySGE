using System.Windows.Media.Media3D;
using AscendancySGE.Rendering;
using AscendancySGE.Services;

namespace AscendancySGE.Interaction;

public enum DragPhase
{
    Idle,
    HorizontalBound,
    HeightBound,
}

public sealed class DragController
{
    private Point3D _originalGame;
    private Point3D _workingGame;
    private double _grabOffsetX;
    private double _grabOffsetZ;
    private bool _horizontalAnchored;
    private double _grabOffsetY;
    private bool _heightAnchored;

    public DragPhase Phase { get; private set; } = DragPhase.Idle;
    public SceneObject? Target { get; private set; }

    // Height of the drag plane in WPF space (game Y is inverted)
    public double WorkingWpfY => GameCoords.ToWpf(0, _workingGame.Y, 0).Y;

    public event EventHandler? PhaseChanged;
    public event EventHandler? PositionChanged;

    public bool IsDragging => Phase != DragPhase.Idle;

    public void BeginOrAdvance(SceneObject? hit)
    {
        switch (Phase)
        {
            case DragPhase.Idle:
                if (hit is null || !hit.IsMovable)
                    return;
                Target = hit;
                _originalGame = hit.GetGamePosition();
                _workingGame = _originalGame;
                _horizontalAnchored = false;
                _heightAnchored = false;
                Phase = DragPhase.HorizontalBound;
                PhaseChanged?.Invoke(this, EventArgs.Empty);
                break;

            case DragPhase.HorizontalBound:
                _heightAnchored = false;
                Phase = DragPhase.HeightBound;
                PhaseChanged?.Invoke(this, EventArgs.Empty);
                break;

            case DragPhase.HeightBound:
                Commit();
                break;
        }
    }

    public void UpdateFromMouse(Point3D? horizontalHit, Point3D? heightHit)
    {
        if (Phase == DragPhase.HorizontalBound && horizontalHit is { } h)
            UpdateHorizontal(h);
        else if (Phase == DragPhase.HeightBound && heightHit is { } v)
            UpdateHeight(v);
    }

    public void Cancel()
    {
        if (Phase == DragPhase.Idle || Target is null)
            return;
        Target.SetGamePosition(_originalGame.X, _originalGame.Y, _originalGame.Z);
        SystemSceneBuilder.ApplyPosition(Target, _originalGame.X, _originalGame.Y, _originalGame.Z);
        PositionChanged?.Invoke(this, EventArgs.Empty);
        Clear();
    }

    public void Commit() => Clear();

    private void Clear()
    {
        Target = null;
        Phase = DragPhase.Idle;
        _horizontalAnchored = false;
        _heightAnchored = false;
        PhaseChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateHorizontal(Point3D wpfOnDragPlane)
    {
        if (Target is null)
            return;

        var (hitX, _, hitZ) = GameCoords.ToGame(wpfOnDragPlane);

        if (!_horizontalAnchored)
        {
            _grabOffsetX = _workingGame.X - hitX;
            _grabOffsetZ = _workingGame.Z - hitZ;
            _horizontalAnchored = true;
            return;
        }

        _workingGame = new Point3D(hitX + _grabOffsetX, _workingGame.Y, hitZ + _grabOffsetZ);
        Push();
    }

    private void UpdateHeight(Point3D wpfOnVerticalPlane)
    {
        if (Target is null)
            return;
        var (_, hitY, _) = GameCoords.ToGame(wpfOnVerticalPlane);

        if (!_heightAnchored)
        {
            _grabOffsetY = _workingGame.Y - hitY;
            _heightAnchored = true;
            return;
        }

        _workingGame = new Point3D(_workingGame.X, hitY + _grabOffsetY, _workingGame.Z);
        Push();
    }

    private void Push()
    {
        if (Target is null)
            return;
        Target.SetGamePosition(_workingGame.X, _workingGame.Y, _workingGame.Z);
        SystemSceneBuilder.ApplyPosition(Target, _workingGame.X, _workingGame.Y, _workingGame.Z);
        PositionChanged?.Invoke(this, EventArgs.Empty);
    }
}