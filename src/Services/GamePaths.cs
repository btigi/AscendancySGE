namespace AscendancySGE.Services;

public static class GamePaths
{
    public static string GameDirectory { get; set; } = @"d:\Games\ASCEND";

    public static IEnumerable<string> CobFiles =>
    [
        System.IO.Path.Combine(GameDirectory, "ASCEND00.COB"),
        System.IO.Path.Combine(GameDirectory, "ASCEND01.COB"),
        System.IO.Path.Combine(GameDirectory, "ASCEND02.COB"),
    ];

    public static string DefaultSavePath => System.IO.Path.Combine(GameDirectory, "01.SAV");
}