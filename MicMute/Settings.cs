using System.Text.Json;

namespace MicMute;

sealed class Settings
{
    public string? DeviceId { get; set; }            // null = auto-detect Tonor TD520S
    public uint BindMods { get; set; } = 1 | 2;      // Ctrl=1 Alt=2 Shift=4 Win=8 (default Ctrl+Alt)
    public int BindVk { get; set; } = 0x4D;          // virtual key code (default M)
    public bool AutoStart { get; set; } = true;
    public bool Active { get; set; } = true;         // false = shortcut/button never mute
    public bool OsdEnabled { get; set; } = false;    // on-screen indicator
    public bool SoundEnabled { get; set; } = false;  // beeps on mute/unmute
    public bool UnmuteEnabled { get; set; } = false; // separate "unmute only" shortcut
    public uint UnmuteMods { get; set; } = 1 | 2;    // default Ctrl+Alt
    public int UnmuteVk { get; set; } = 0x55;        // default U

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
