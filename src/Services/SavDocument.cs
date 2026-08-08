using ii.AscendancyLib.Model.Sav;
using ii.AscendancyLib.Model.Sav.Enum;
using ii.AscendancyLib.Reader;
using ii.AscendancyLib.Writer;

namespace AscendancySGE.Services;

public sealed class SavDocument
{
    private readonly SavReader _reader = new();
    private readonly SavWriter _writer = new();

    public SavFile? File { get; private set; }
    public string? Path { get; private set; }
    public bool IsDirty { get; private set; }

    public bool HasFile => File is not null;

    public event EventHandler? Changed;

    public void Load(string path)
    {
        File = _reader.Read(path);
        Path = path;
        IsDirty = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Save()
    {
        if (File is null || string.IsNullOrWhiteSpace(Path))
            throw new InvalidOperationException("No save file loaded.");
        SaveAs(Path);
    }

    public void SaveAs(string path)
    {
        if (File is null)
            throw new InvalidOperationException("No save file loaded.");
        _writer.Write(path, File);
        Path = path;
        IsDirty = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void MarkDirty()
    {
        if (!IsDirty)
        {
            IsDirty = true;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<StarSystem> Systems => File?.StarSystems ?? (IReadOnlyList<StarSystem>)[];

    public IEnumerable<Planet> GetPlanets(int systemIndex) => File?.Planets.Where(p => p.SystemId == systemIndex) ?? Enumerable.Empty<Planet>();

    public IEnumerable<(StarLane Lane, bool IsSource)> GetStarlaneMouths(int systemIndex)
    {
        if (File is null) yield break;
        foreach (var lane in File.StarLanes)
        {
            if (lane.SourceSystem == systemIndex)
                yield return (lane, true);
            if (lane.DestinationSystem == systemIndex)
                yield return (lane, false);
        }
    }

    public static string CleanName(char[]? chars)
    {
        if (chars is null || chars.Length == 0)
            return string.Empty;
        var end = Array.IndexOf(chars, '\0');
        if (end < 0) end = chars.Length;
        return new string(chars, 0, end).Trim();
    }

    public static string FormatStarType(StarType type) =>
        type.ToString().Replace('_', ' ');
}