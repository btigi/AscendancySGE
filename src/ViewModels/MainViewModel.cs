using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using AscendancySGE.Interaction;
using AscendancySGE.Rendering;
using AscendancySGE.Services;
using Microsoft.Win32;

namespace AscendancySGE.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly SavDocument _document = new();
    private readonly AssetCache _assets = new();
    private SystemListItem? _selectedSystem;
    private SceneObject? _selectedObject;
    private string _selectionName = "—";
    private string _selectionCoords = "";
    private string _statusText = "";
    private bool _isDirty;
    private bool _isGalaxyView = true;

    public MainViewModel()
    {
        Systems = new ObservableCollection<SystemListItem>();
        DragController = new DragController();
        SceneBuilder = new SystemSceneBuilder(_assets);

        OpenCommand = new RelayCommand(_ => Open());
        SaveCommand = new RelayCommand(_ => Save(), _ => _document.HasFile);
        SaveAsCommand = new RelayCommand(_ => SaveAs(), _ => _document.HasFile);
        SetGameDirCommand = new RelayCommand(_ => SetGameDirectory());
        GalaxyCommand = new RelayCommand(_ => ShowGalaxy(), _ => _document.HasFile);

        _document.Changed += (_, _) =>
        {
            IsDirty = _document.IsDirty;
            UpdateStatus();
            SaveCommand.RaiseCanExecuteChanged();
            SaveAsCommand.RaiseCanExecuteChanged();
        };

        DragController.PositionChanged += (_, _) =>
        {
            if (DragController.Target is { } t)
            {
                RefreshSelectionReadout(t);
                SelectionMoved?.Invoke(this, t);
            }
        };
    }

    public ObservableCollection<SystemListItem> Systems { get; }
    public SavDocument Document => _document;
    public AssetCache Assets => _assets;
    public SystemSceneBuilder SceneBuilder { get; }
    public DragController DragController { get; }

    public RelayCommand OpenCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand SaveAsCommand { get; }
    public RelayCommand SetGameDirCommand { get; }
    public RelayCommand GalaxyCommand { get; }

    public event EventHandler? SystemSelectionChanged;
    public event EventHandler<SceneObject>? SelectionMoved;
    public event EventHandler<SceneObject?>? ObjectSelectionChanged;

    public SystemListItem? SelectedSystem
    {
        get => _selectedSystem;
        set
        {
            if (!SetField(ref _selectedSystem, value))
                return;
            if (value is not null)
                IsGalaxyView = false;
            SystemSelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsGalaxyView
    {
        get => _isGalaxyView;
        private set
        {
            if (!SetField(ref _isGalaxyView, value))
                return;
            Raise(nameof(IsSystemView));
        }
    }

    public bool IsSystemView => !IsGalaxyView;

    public SceneObject? SelectedObject
    {
        get => _selectedObject;
        set
        {
            if (!SetField(ref _selectedObject, value))
                return;
            RefreshSelectionReadout(value);
            ObjectSelectionChanged?.Invoke(this, value);
        }
    }

    public string SelectionName
    {
        get => _selectionName;
        private set => SetField(ref _selectionName, value);
    }

    public string SelectionCoords
    {
        get => _selectionCoords;
        private set => SetField(ref _selectionCoords, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set => SetField(ref _isDirty, value);
    }

    public void RefreshSelectionReadout(SceneObject? obj)
    {
        if (obj is null)
        {
            SelectionName = "—";
            SelectionCoords = "";
            return;
        }

        SelectionName = obj.Name;
        var p = obj.GetGamePosition();
        SelectionCoords = $"X={p.X:0.##}  Y={p.Y:0.##}  Z={p.Z:0.##}";
    }

    public void NotifyCommittedMove()
    {
        _document.MarkDirty();
    }

    public void ShowGalaxy()
    {
        SelectedSystem = null;
        SelectedObject = null;
        IsGalaxyView = true;
        UpdateStatus();
    }

    public void ShowSystem(SystemListItem system)
    {
        SelectedSystem = system;
        UpdateStatus();
    }

    public void SetHoveredStar(SystemListItem? system)
    {
        if (system is not null)
            StatusText = system.Name;
        else
            UpdateStatus();
    }

    public void SetHoveredObject(SceneObject? obj)
    {
        if (obj is not null)
            StatusText = obj.Name;
        else
            UpdateStatus();
    }

    private void Open()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Open Ascendancy save",
            Filter = "Save games (*.SAV;*.GAM)|*.SAV;*.GAM|All files (*.*)|*.*",
            InitialDirectory = Directory.Exists(GamePaths.GameDirectory) ? GamePaths.GameDirectory : null,
            FileName = File.Exists(GamePaths.DefaultSavePath) ? Path.GetFileName(GamePaths.DefaultSavePath) : null,
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            _document.Load(dlg.FileName!);
            ReloadSystems();
            UpdateStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to load save:\n{ex.Message}", "Ascendancy SGE", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Save()
    {
        try
        {
            _document.Save();
            UpdateStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save:\n{ex.Message}", "Ascendancy SGE", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveAs()
    {
        var dlg = new SaveFileDialog
        {
            Title = "Save As",
            Filter = "Save games (*.SAV)|*.SAV|All files (*.*)|*.*",
            InitialDirectory = Path.GetDirectoryName(_document.Path) ?? GamePaths.GameDirectory,
            FileName = Path.GetFileName(_document.Path) ?? "edited.SAV",
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            _document.SaveAs(dlg.FileName);
            UpdateStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save:\n{ex.Message}", "Ascendancy SGE", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SetGameDirectory()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select game directory",
            InitialDirectory = GamePaths.GameDirectory,
        };
        if (dlg.ShowDialog() != true)
            return;
        GamePaths.GameDirectory = dlg.FolderName;
        StatusText = $"Game directory: {GamePaths.GameDirectory}";
    }

    private void ReloadSystems()
    {
        Systems.Clear();
        var sortedSystems = _document.Systems
            .Select((system, index) => new SystemListItem(system, index))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase);
        foreach (var system in sortedSystems)
            Systems.Add(system);
        ShowGalaxy();
    }

    private void UpdateStatus()
    {
        if (!_document.HasFile)
        {
            StatusText = "Open a SAV file to begin.";
            return;
        }
        var name = Path.GetFileName(_document.Path) ?? "(unsaved)";
        var dirty = _document.IsDirty ? " • modified" : "";
        StatusText = $"{name}{dirty}  ·  {_document.Systems.Count} systems  ·  {_document.File!.Planets.Count} planets  ·  {_document.File.StarLanes.Count} lanes";
    }

    public bool TryLoadDefault()
    {
        if (!File.Exists(GamePaths.DefaultSavePath))
            return false;
        try
        {
            _document.Load(GamePaths.DefaultSavePath);
            ReloadSystems();
            UpdateStatus();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
