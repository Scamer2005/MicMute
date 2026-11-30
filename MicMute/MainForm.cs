using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace MicMute;

enum IconState { Live, Muted, Off }

sealed class MainForm : Form
{
    const int WH_KEYBOARD_LL = 13;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppName = "TonorMicMute";

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc cb, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    sealed class Hotkey
    {
        public uint Mods;
        public int Vk;
        public Func<bool> IsOn = () => true;
        public Action Do = () => { };
        public Action<uint, int> Store = (_, _) => { };
        public Label Msg = new();
        public bool TapHeld, TapArmed;
    }

    readonly Settings _s = Settings.Load();
    readonly MMDeviceEnumerator _enum = new();
    readonly NotifyIcon _tray = new();
    readonly Icon _iconOn = MakeIcon(IconState.Live), _iconMuted = MakeIcon(IconState.Muted), _iconOff = MakeIcon(IconState.Off);
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 5000 };
    readonly SoundPlayer _sndMute = MakeSound(620, 380), _sndUnmute = MakeSound(380, 700);
    readonly OsdForm _osd = new();

    readonly Panel _pageMain, _pageSet;
    readonly Label _sub;
    readonly RoundButton _btn, _stop, _gear, _back, _osdPlace, _osdReset;
    readonly ToggleSwitch _activeSwitch, _autoSwitch, _osdSwitch, _soundSwitch, _unmuteSwitch;
    readonly DropButton _drop;
    readonly ToolStripMenuItem _miToggle, _miActive;
    readonly Hotkey _keyMain, _keyUnmute;
    readonly Hotkey[] _keys;

    MMDevice? _dev;
    string _devName = "";
    bool? _lastMuted;
    bool _hidden, _exiting, _loading = true;

    // keyboard hook state
    IntPtr _hook;
    HookProc? _hookProc;
    readonly HashSet<int> _swallowed = new();
    bool _capturing, _candArmed;
    int _candVk;
    Hotkey? _capTarget;

    static Label Lbl(string t, string font, float size, Color c, int x, int y, Color bg) => new()
    {
        Text = t, Font = new Font(font, size), ForeColor = c, BackColor = bg, AutoSize = true, Location = new Point(x, y)
    };

    static ToggleSwitch SwitchCard(Control parent, int y, string title, string sub, bool on)
    {
        var card = new RoundPanel { Location = new Point(24, y), Size = new Size(352, 58) };
        card.Controls.Add(Lbl(title, "Segoe UI Semibold", 10f, Ui.Text, 16, 9, Ui.Card));
        card.Controls.Add(Lbl(sub, "Segoe UI", 8.5f, Ui.Muted, 16, 32, Ui.Card));
        var sw = new ToggleSwitch { Location = new Point(352 - 16 - 46, 16), On = on };
        card.Controls.Add(sw);
        parent.Controls.Add(card);
        return sw;
    }

    void HkField(Hotkey hk, Control parent, int x, int y, int w)
    {
        var panel = new RoundPanel { Location = new Point(x, y), Size = new Size(w, 40), Cursor = Cursors.Hand };
        var box = new TextBox
        {
            ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Ui.Card, ForeColor = Ui.Text,
            Font = new Font("Segoe UI", 10f), Location = new Point(14, 10), Width = w - 28, ShortcutsEnabled = false,
            Cursor = Cursors.Hand
        };
        box.Top = (40 - box.Height) / 2;
        panel.Controls.Add(box);
        panel.Click += (_, _) => box.Focus();
        box.Enter += (_, _) =>
        {
            _capturing = true; _capTarget = hk; _candVk = 0; _candArmed = false;
            box.Text = "Press any key or combination…  (Esc to cancel)";
            panel.Highlight = true;
        };
        box.Leave += (_, _) =>
        {
            _capturing = false; _candVk = 0; _candArmed = false;
            box.Text = BindText(hk.Mods, hk.Vk);
            panel.Highlight = false;
        };
        box.Text = BindText(hk.Mods, hk.Vk);
        hk.Msg = Lbl("", "Segoe UI", 8.5f, Color.FromArgb(255, 120, 110), x, y + 44, Ui.Bg);
        parent.Controls.Add(panel);
        parent.Controls.Add(hk.Msg);
    }

    public MainForm(bool startHidden)
    {
        _hidden = startHidden;
        Text = "MicMute";
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Ui.Bg;
        ForeColor = Ui.Text;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(400, 520);
        Icon = LoadAppIcon(_iconOn);

        const int X = 24, W = 352;

        _pageMain = new Panel { Location = Point.Empty, Size = new Size(400, 520), BackColor = Ui.Bg };
        _pageSet = new Panel { Location = Point.Empty, Size = new Size(400, 520), BackColor = Ui.Bg, Visible = false };
        Controls.Add(_pageMain);
        Controls.Add(_pageSet);

        _keyMain = new Hotkey
        {
            Mods = _s.BindMods, Vk = _s.BindVk, Do = Toggle,
            Store = (m, v) => { _s.BindMods = m; _s.BindVk = v; _s.Save(); }
        };
        _keyUnmute = new Hotkey
        {
            Mods = _s.UnmuteMods, Vk = _s.UnmuteVk, IsOn = () => _s.UnmuteEnabled, Do = UnmuteOnly,
            Store = (m, v) => { _s.UnmuteMods = m; _s.UnmuteVk = v; _s.Save(); }
        };
        _keys = new[] { _keyMain, _keyUnmute };

        // ----- main page -----
        _pageMain.Controls.Add(Lbl("MicMute", "Segoe UI Semibold", 17f, Ui.Text, X, 18, Ui.Bg));
        _sub = Lbl("", "Segoe UI", 9f, Ui.Muted, X, 52, Ui.Bg);
        _pageMain.Controls.Add(_sub);
        _gear = new RoundButton
        {
            Location = new Point(X + W - 38, 14), Size = new Size(38, 38), Text = "⚙",
            Font = new Font("Segoe UI Symbol", 13f), Fill = Ui.Card, Radius = 10
        };
        _pageMain.Controls.Add(_gear);

        _btn = new RoundButton { Location = new Point(X, 88), Size = new Size(W, 76), Font = new Font("Segoe UI Semibold", 14f), Radius = 18 };
        _pageMain.Controls.Add(_btn);

        _activeSwitch = SwitchCard(_pageMain, 180, "Control enabled", "Shortcut and button can mute the mic", _s.Active);

        _pageMain.Controls.Add(Lbl("MICROPHONE", "Segoe UI Semibold", 8f, Ui.Muted, X, 256, Ui.Bg));
        _drop = new DropButton { Location = new Point(X, 276), Size = new Size(W, 40) };
        _pageMain.Controls.Add(_drop);

        _pageMain.Controls.Add(Lbl("SHORTCUT", "Segoe UI Semibold", 8f, Ui.Muted, X, 332, Ui.Bg));
        HkField(_keyMain, _pageMain, X, 352, W);

        _stop = new RoundButton
        {
            Location = new Point(X, 452), Size = new Size(W, 44), Text = "Stop background service",
            Font = new Font("Segoe UI Semibold", 10f), Outline = true, OutlineColor = Ui.Red, Radius = 12
        };
        _pageMain.Controls.Add(_stop);

        // ----- settings page -----
        _back = new RoundButton
        {
            Location = new Point(X, 14), Size = new Size(38, 38), Text = "←",
            Font = new Font("Segoe UI Symbol", 13f), Fill = Ui.Card, Radius = 10
        };
        _pageSet.Controls.Add(_back);
        _pageSet.Controls.Add(Lbl("Settings", "Segoe UI Semibold", 17f, Ui.Text, X + 50, 18, Ui.Bg));
        _autoSwitch = SwitchCard(_pageSet, 84, "Start with Windows", "Runs quietly in the system tray", _s.AutoStart);
        _osdSwitch = SwitchCard(_pageSet, 148, "On-screen indicator", "Shows the mic icon on screen", _s.OsdEnabled);
        _osdPlace = new RoundButton
        {
            Location = new Point(X, 212), Size = new Size(224, 40), Text = "Adjust position & size",
            Font = new Font("Segoe UI Semibold", 9.5f), Fill = Ui.Card, Radius = 12
        };
        _osdReset = new RoundButton
        {
            Location = new Point(X + 240, 212), Size = new Size(112, 40), Text = "Reset",
            Font = new Font("Segoe UI Semibold", 9.5f), Fill = Ui.Card, Radius = 12
        };
        _pageSet.Controls.Add(_osdPlace);
        _pageSet.Controls.Add(_osdReset);
        _soundSwitch = SwitchCard(_pageSet, 264, "Sounds", "Beeps when muting and unmuting", _s.SoundEnabled);
        _unmuteSwitch = SwitchCard(_pageSet, 328, "Separate unmute shortcut", "A key that only unmutes", _s.UnmuteEnabled);
        _pageSet.Controls.Add(Lbl("UNMUTE SHORTCUT", "Segoe UI Semibold", 8f, Ui.Muted, X, 396, Ui.Bg));
        HkField(_keyUnmute, _pageSet, X, 414, W);

        _ = Handle; // create handle so the shortcuts work while the window is hidden

        // ----- tray -----
        ToolStripMenuItem Mi(string t, EventHandler h) => new(t, null, h) { ForeColor = Ui.Text, BackColor = Ui.Card, Padding = new Padding(0, 5, 0, 5) };
        var open = Mi("Open", (_, _) => ShowWindow());
        _miToggle = Mi("Mute microphone", (_, _) => Toggle());
        _miActive = Mi("Disable control", (_, _) => SetActive(!_s.Active));
        var stop = Mi("Stop background service", (_, _) => StopService());
        var menu = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false },
            ShowImageMargin = false, BackColor = Ui.Card, ForeColor = Ui.Text, Font = new Font("Segoe UI", 9.5f)
        };
        menu.Items.AddRange(new ToolStripItem[] { open, _miToggle, _miActive, new ToolStripSeparator(), stop });
        _tray.ContextMenuStrip = menu;
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
        _tray.Icon = _iconOff;
        _tray.Visible = true;

        _osd.PosX = _s.OsdX; _osd.PosY = _s.OsdY; _osd.IconSize = _s.OsdSize;
        _osd.Changed += (loc, size) => { _s.OsdX = loc.X; _s.OsdY = loc.Y; _s.OsdSize = size; _s.Save(); };
        _osdPlace.Click += (_, _) => ToggleOsdEdit();
        _osdReset.Click += (_, _) =>
        {
            _osd.ResetPlacement();
            _s.OsdX = -1; _s.OsdY = -1; _s.OsdSize = 0; _s.Save();
        };

        // ----- events -----
        FillDevices();
        _drop.Opening += (_, _) => FillDevices();
        _drop.SelectionChanged += (_, _) =>
        {
            if (_loading) return;
            _s.DeviceId = _drop.Selected?.Id;
            _s.Save();
            ResolveDevice();
        };
        _btn.Click += (_, _) => Toggle();
        _stop.Click += (_, _) => StopService();
        _gear.Click += (_, _) => ShowPage(true);
        _back.Click += (_, _) => ShowPage(false);
        _activeSwitch.Toggled += (_, _) => { if (!_loading) SetActive(_activeSwitch.On); };
        _autoSwitch.Toggled += (_, _) => { if (_loading) return; _s.AutoStart = _autoSwitch.On; _s.Save(); ApplyAutoStart(); };
        _osdSwitch.Toggled += (_, _) =>
        {
            if (_loading) return;
            _s.OsdEnabled = _osdSwitch.On; _s.Save();
            if (_s.OsdEnabled) _osd.Flash(_lastMuted ?? false);
        };
        _soundSwitch.Toggled += (_, _) =>
        {
            if (_loading) return;
            _s.SoundEnabled = _soundSwitch.On; _s.Save();
            if (_s.SoundEnabled) _sndUnmute.Play();
        };
        _unmuteSwitch.Toggled += (_, _) =>
        {
            if (_loading) return;
            _s.UnmuteEnabled = _unmuteSwitch.On; _s.Save();
            foreach (var k in _keys) { k.TapHeld = false; k.TapArmed = false; }
        };

        ResolveDevice();
        _hookProc = HookCb;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) _keyMain.Msg.Text = "Could not start the keyboard shortcut listener.";
        ApplyAutoStart();
        _loading = false;

        _timer.Tick += (_, _) => { if (_dev == null || _dev.State != DeviceState.Active) ResolveDevice(); };
        _timer.Start();
    }

    void ToggleOsdEdit()
    {
        if (_osd.Editing) _osd.EndEdit();
        else _osd.BeginEdit(_lastMuted ?? false);
        _osdPlace.Text = _osd.Editing ? "Done" : "Adjust position & size";
        _osdPlace.Fill = _osd.Editing ? Ui.Accent : Ui.Card;
    }

    void ShowPage(bool settings)
    {
        if (_osd.Editing) ToggleOsdEdit();
        _pageMain.Visible = !settings;
        _pageSet.Visible = settings;
        ActiveControl = null;
    }

    // ---------- device handling ----------
    void FillDevices()
    {
        _drop.Items.Clear();
        var auto = new Item(null, "Auto-detect (Tonor TD520S)");
        _drop.Items.Add(auto);
        try
        {
            foreach (var d in _enum.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                _drop.Items.Add(new Item(d.ID, d.FriendlyName));
        }
        catch { }
        _drop.SetSelected(_drop.Items.FirstOrDefault(i => i.Id == _s.DeviceId) ?? auto, false);
    }

    void ResolveDevice()
    {
        if (_dev != null) { try { _dev.AudioEndpointVolume.OnVolumeNotification -= OnVol; } catch { } }
        _dev = null;
        _devName = "";
        _lastMuted = null; // no sound/indicator for the initial state of a (re)connected mic
        try
        {
            var active = _enum.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).ToList();
            MMDevice? d = _s.DeviceId != null
                ? active.FirstOrDefault(x => x.ID == _s.DeviceId)
                : active.FirstOrDefault(x => x.FriendlyName.Contains("tonor", StringComparison.OrdinalIgnoreCase)
                                          || x.FriendlyName.Contains("520", StringComparison.OrdinalIgnoreCase));
            _dev = d;
            if (_dev != null)
            {
                _devName = _dev.FriendlyName;
                _dev.AudioEndpointVolume.OnVolumeNotification += OnVol;
            }
        }
        catch { }
        UpdateUi();
    }

    void OnVol(AudioVolumeNotificationData data) { if (IsHandleCreated) BeginInvoke(UpdateUi); }

    bool EnsureDev() { if (_dev == null) ResolveDevice(); return _dev != null; }

    void Toggle()
    {
        if (!_s.Active || !EnsureDev()) return;
        try { _dev!.AudioEndpointVolume.Mute = !_dev.AudioEndpointVolume.Mute; }
        catch { ResolveDevice(); }
        UpdateUi();
    }

    void UnmuteOnly()
    {
        if (!_s.Active || !EnsureDev()) return;
        try { if (_dev!.AudioEndpointVolume.Mute) _dev.AudioEndpointVolume.Mute = false; }
        catch { ResolveDevice(); }
        UpdateUi();
    }

    void SetActive(bool v)
    {
        _s.Active = v;
        _s.Save();
        _swallowed.Clear();
        foreach (var k in _keys) { k.TapHeld = false; k.TapArmed = false; }
        UpdateUi();
    }

    void Feedback(bool muted)
    {
        if (_s.SoundEnabled) { try { (muted ? _sndMute : _sndUnmute).Play(); } catch { } }
        if (_s.OsdEnabled) { try { _osd.Flash(muted); } catch { } }
    }

    void SetBtn(string text, Color fill, bool enabled) { _btn.Text = text; _btn.Fill = fill; _btn.Enabled = enabled; }

    void UpdateUi()
    {
        bool found = _dev != null, muted = false;
        if (found) { try { muted = _dev!.AudioEndpointVolume.Mute; } catch { found = false; } }

        if (found)
        {
            if (_lastMuted != null && _lastMuted != muted && _s.Active) Feedback(muted);
            _lastMuted = muted;
        }
        else _lastMuted = null;

        bool prev = _loading; _loading = true;
        _activeSwitch.On = _s.Active;
        _loading = prev;

        _sub.Text = found ? _devName : "No microphone found";

        if (!found)
        {
            SetBtn("Microphone not found", Ui.Disabled, false);
            _tray.Icon = _iconOff; _tray.Text = "MicMute – microphone not found";
        }
        else if (!_s.Active)
        {
            SetBtn("Control disabled", Ui.Disabled, false);
            _tray.Icon = _iconOff; _tray.Text = "MicMute – control disabled";
        }
        else if (muted)
        {
            SetBtn("MUTED  ·  click to unmute", Ui.Red, true);
            _tray.Icon = _iconMuted; _tray.Text = "Mic muted";
        }
        else
        {
            SetBtn("LIVE  ·  click to mute", Ui.Green, true);
            _tray.Icon = _iconOn; _tray.Text = "Mic live";
        }

        _miToggle.Enabled = found && _s.Active;
        _miToggle.Text = muted ? "Unmute microphone" : "Mute microphone";
        _miActive.Text = _s.Active ? "Disable control" : "Enable control";
    }

    // ---------- shortcuts (low-level keyboard hook: works with ANY key, also Left/Right Shift, Ctrl, Alt) ----------
    static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    static uint HeldMods()
    {
        uint m = 0;
        if (Down(0xA2) || Down(0xA3)) m |= 1; // Ctrl
        if (Down(0xA4) || Down(0xA5)) m |= 2; // Alt
        if (Down(0xA0) || Down(0xA1)) m |= 4; // Shift
        if (Down(0x5B) || Down(0x5C)) m |= 8; // Win
        return m;
    }

    static uint ModBit(int vk) => vk switch
    {
        0xA2 or 0xA3 or 0x11 => 1u,
        0xA4 or 0xA5 or 0x12 => 2u,
        0xA0 or 0xA1 or 0x10 => 4u,
        0x5B or 0x5C => 8u,
        _ => 0u
    };

    static bool IsMod(int vk) => ModBit(vk) != 0;

    // modifiers held besides the key itself (AltGr = Right Alt sends a fake Left Ctrl, so ignore that one)
    static uint OthersHeld(int vk) => HeldMods() & ~ModBit(vk) & ~(vk == 0xA5 ? 1u : 0u);

    IntPtr HookCb(int n, IntPtr w, IntPtr l)
    {
        if (n >= 0)
        {
            try
            {
                int msg = (int)w;
                bool down = msg == 0x100 || msg == 0x104;
                bool up = msg == 0x101 || msg == 0x105;
                if (down || up)
                {
                    int vk = (int)Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(l).vkCode;
                    if (HandleKey(vk, down)) return (IntPtr)1;
                }
            }
            catch { }
        }
        return CallNextHookEx(_hook, n, w, l);
    }

    void Post(Action a) { if (IsHandleCreated) BeginInvoke(a); }

    // returns true to swallow the key event
    bool HandleKey(int vk, bool down)
    {
        if (!down)
        {
            bool sup = _swallowed.Remove(vk);
            if (_capturing)
            {
                if (IsMod(vk) && vk == _candVk)
                {
                    bool arm = _candArmed;
                    _candVk = 0; _candArmed = false;
                    if (arm) Commit(0, vk);
                }
            }
            else if (_s.Active)
            {
                foreach (var h in _keys)
                {
                    if (!h.IsOn() || !IsMod(h.Vk) || vk != h.Vk) continue;
                    h.TapHeld = false;
                    if (h.TapArmed) { h.TapArmed = false; Post(h.Do); }
                }
            }
            return sup;
        }

        if (_capturing)
        {
            if (IsMod(vk))
            {
                if (_candVk == 0) { _candVk = vk; _candArmed = OthersHeld(vk) == 0; }
                else if (vk != _candVk) _candArmed = false;
                return false;
            }
            if (vk == 0x1B) // Esc cancels
            {
                _capturing = false; _candVk = 0;
                _swallowed.Add(vk);
                Post(() => ActiveControl = null);
                return true;
            }
            uint mods = HeldMods();
            _candVk = 0; _candArmed = false;
            _swallowed.Add(vk);
            Commit(mods, vk);
            return true;
        }

        if (!_s.Active) return _swallowed.Contains(vk);
        if (_swallowed.Contains(vk)) return true; // auto-repeat of a swallowed key

        foreach (var h in _keys)
        {
            if (!h.IsOn()) continue;
            if (IsMod(h.Vk))
            {
                if (vk == h.Vk) { if (!h.TapHeld) { h.TapHeld = true; h.TapArmed = OthersHeld(vk) == 0; } }
                else h.TapArmed = false; // another key was pressed: not a clean tap
            }
            else if (vk == h.Vk && HeldMods() == h.Mods)
            {
                _swallowed.Add(vk);
                Post(h.Do);
                return true;
            }
        }
        return false;
    }

    void Commit(uint mods, int vk)
    {
        var t = _capTarget;
        if (t == null) { _capturing = false; return; }
        if ((vk == 0x5B || vk == 0x5C) && mods == 0)
        {
            _candVk = 0; _candArmed = false;
            Post(() => t.Msg.Text = "The Windows key alone would open Start – combine it with another key.");
            return;
        }
        foreach (var o in _keys)
        {
            if (o != t && o.Mods == mods && o.Vk == vk)
            {
                _candVk = 0; _candArmed = false;
                Post(() => t.Msg.Text = "That key is already used by the other shortcut.");
                return;
            }
        }
        _capturing = false; _candVk = 0; _candArmed = false;
        t.Mods = mods; t.Vk = vk;
        t.Store(mods, vk);
        foreach (var o in _keys) { o.TapHeld = false; o.TapArmed = false; }
        Post(() => { t.Msg.Text = ""; ActiveControl = null; });
    }

    static string VkName(int vk) => vk switch
    {
        0xA0 => "Left Shift", 0xA1 => "Right Shift",
        0xA2 => "Left Ctrl", 0xA3 => "Right Ctrl",
        0xA4 => "Left Alt", 0xA5 => "Right Alt",
        0x5B => "Left Win", 0x5C => "Right Win",
        _ => ((Keys)vk).ToString()
    };

    static string BindText(uint m, int vk) =>
        ((m & 1) != 0 ? "Ctrl + " : "") + ((m & 2) != 0 ? "Alt + " : "") +
        ((m & 4) != 0 ? "Shift + " : "") + ((m & 8) != 0 ? "Win + " : "") + VkName(vk);

    // ---------- window / lifecycle ----------
    public void ShowWindow()
    {
        _hidden = false;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    void StopService() { _exiting = true; Close(); }

    protected override void SetVisibleCore(bool value) => base.SetVisibleCore(value && !_hidden);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4);                          // dark title bar
        int bg = Ui.Bg.B << 16 | Ui.Bg.G << 8 | Ui.Bg.R;
        DwmSetWindowAttribute(Handle, 35, ref bg, 4);                                      // caption color
        int bd = Ui.Border.B << 16 | Ui.Border.G << 8 | Ui.Border.R;
        DwmSetWindowAttribute(Handle, 34, ref bd, 4);                                      // border color
        int tx = Ui.Text.B << 16 | Ui.Text.G << 8 | Ui.Text.R;
        DwmSetWindowAttribute(Handle, 36, ref tx, 4);                                      // caption text
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
        if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        _timer.Stop();
        _tray.Visible = false;
        try { _osd.Close(); _osd.Dispose(); } catch { }
        base.OnFormClosing(e);
    }

    void ApplyAutoStart()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
            if (k == null) return;
            if (_s.AutoStart) k.SetValue(AppName, $"\"{Application.ExecutablePath}\" --tray");
            else k.DeleteValue(AppName, false);
        }
        catch { }
    }

    // ---------- icons & sounds ----------
    static Icon LoadAppIcon(Icon fallback)
    {
        try
        {
            using var st = typeof(MainForm).Assembly.GetManifestResourceStream("app.ico");
            return st != null ? new Icon(st) : fallback;
        }
        catch { return fallback; }
    }

    static SoundPlayer MakeSound(int f1, int f2)
    {
        const int rate = 44100;
        int seg = rate * 90 / 1000; // 90 ms per tone
        int n = seg * 2;
        var ms = new MemoryStream();
        var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + n * 2); bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        bw.Write(16); bw.Write((short)1); bw.Write((short)1); bw.Write(rate); bw.Write(rate * 2);
        bw.Write((short)2); bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data")); bw.Write(n * 2);
        for (int i = 0; i < n; i++)
        {
            double f = i < seg ? f1 : f2;
            int pos = i % seg;
            double env = Math.Min(1.0, Math.Min(pos, seg - pos) / (rate * 0.008)); // 8 ms fade in/out
            bw.Write((short)(Math.Sin(2 * Math.PI * f * i / rate) * env * 9000));
        }
        bw.Flush();
        ms.Position = 0;
        return new SoundPlayer(ms);
    }

    static Icon MakeIcon(IconState state)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            var col = state == IconState.Live ? Ui.Green : state == IconState.Muted ? Ui.Red : Color.FromArgb(140, 140, 150);
            Ui.DrawMic(g, 32, col, state == IconState.Muted);
        }
        IntPtr h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }
}
