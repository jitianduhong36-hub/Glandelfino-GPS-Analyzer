using System.Text.Json;

namespace FormulaPpk;

public sealed class Settings
{
    public string Converter { get; set; } = @"C:\Program Files\Septentrio\RxTools\bin\sbf2rin.exe";
    public string SensorConverter { get; set; } = @"C:\Program Files\Septentrio\RxTools\bin\bin2asc.exe";
    public string Solver { get; set; } = "";
    public int Frequencies { get; set; } = 2;
    public double Elevation { get; set; } = 15;
    public double Ratio { get; set; } = 3;
    public double MaxAge { get; set; } = 30;
    public int Systems { get; set; } = 1;
    public string Direction { get; set; } = "combined";
    public string ExtraProfile { get; set; } = "";
    public string BaseXyz { get; set; } = "";
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FormulaPpk", "settings.json");
    public static Settings Read(string? path = null) => File.Exists(path ?? DefaultPath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(path ?? DefaultPath)) ?? new() : new();
    public void Save() { Directory.CreateDirectory(Path.GetDirectoryName(DefaultPath)!); File.WriteAllText(DefaultPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); }
    public void Validate(bool ppk = true, bool sensors = false)
    {
        if (ppk && !File.Exists(Converter)) throw new Exception("SBF変換ツールが見つかりません。設定で sbf2rin.exe を指定してください。");
        if (ppk && !File.Exists(Solver)) throw new Exception("解析ツールが見つかりません。設定で rnx2rtkp.exe を指定してください。");
        if (sensors && !File.Exists(SensorConverter)) throw new Exception("SBFデータ抽出ツールが見つかりません。設定で bin2asc.exe を指定してください。");
        if (Frequencies is < 1 or > 3 || Elevation is < 0 or > 90 || !double.IsFinite(Elevation) || Ratio <= 0 || !double.IsFinite(Ratio) || MaxAge <= 0 || !double.IsFinite(MaxAge) || Systems is < 1 or > 127 || !new[] { "forward", "backward", "combined" }.Contains(Direction)) throw new Exception("解析設定の数値または方向が範囲外です。");
        if (ExtraProfile.Length > 0 && !File.Exists(ExtraProfile)) throw new Exception("追加プロファイルが見つかりません。");
    }
}
public record Inputs(string Rover, string Base, string Nav, string Output, string Name = "", bool ExportSensors = true, bool CopySbf = true, bool RunPpk = true);
