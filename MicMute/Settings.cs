using System.Text.Json;

namespace MicMute;

sealed class Settings
{
    public string? DeviceId { get; set; }
    public uint BindMods { get; set; } = 1 | 2;
    public int BindVk { get; set; } = 0x4D;
    public bool AutoStart { get; set; } = true;
    public bool Active { get; set; } = true;
    public bool OsdEnabled { get; set; } = false;
    public bool SoundEnabled { get; set; } = false;
    public bool UnmuteEnabled { get; set; } = false;
    public uint UnmuteMods { get; set; } = 1 | 2;
    public int UnmuteVk { get; set; } = 0x55;
    public int OsdX { get; set; } = -1;
    public int OsdY { get; set; } = -1;
    public int OsdSize { get; set; } = 0; // 0 = default size (pixels)

    static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TonorMicMute", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}
