using Godot;
using System;

/// <summary>
/// 全域設定管理（音量、語言、文字速度等）
/// 作為 Autoload 單例，貫穿整個遊戲
/// 使用 ConfigFile 取代 Unity 的 PlayerPrefs
/// </summary>
public partial class SettingsManager : Node
{
    // ═══════════════════════════════════════════════════════════
    //  單例
    // ═══════════════════════════════════════════════════════════
    public static SettingsManager Instance { get; private set; }

    // ═══════════════════════════════════════════════════════════
    //  設定值
    // ═══════════════════════════════════════════════════════════
    public float MasterVolume  { get; private set; } = 0.5f;
    public float MusicVolume   { get; private set; } = 0.5f;
    public float SFXVolume     { get; private set; } = 0.5f;
    public float VoiceVolume   { get; private set; } = 0.5f;
    public int   LanguageIndex { get; private set; } = 0;
    /// <summary>玩家是否已經在啟動時的語言選擇畫面選過語言（第一次啟動才會問；MainMenuRuntime.LanguagePick.cs）。</summary>
    public bool  LanguageChosen { get; private set; } = false;
    public bool  IsFullscreen  { get; private set; } = false;
    public int   TextSpeed     { get; private set; } = 1;
    /// <summary>調教房互動物件（手、舌頭）的不透明度 0.2~1。</summary>
    public float InteractAlpha { get; private set; } = 0.85f;
    /// <summary>開新遊戲後第一次進調教室，是否播放新手教學（預設開）。</summary>
    public bool  TutorialEnabled { get; private set; } = true;
    public void SetTutorialEnabled(bool on) => TutorialEnabled = on;
    public int ResolutionIndex { get; private set; } = 3;
    public static readonly Vector2I[] Resolutions = { new(960, 540), new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160) };
    public static readonly string[] ResolutionLabels = { "960 × 540", "1280 × 720", "1366 × 768", "1600 × 900", "1920 × 1080", "2560 × 1440", "3840 × 2160" };

    // ═══════════════════════════════════════════════════════════
    //  常數
    // ═══════════════════════════════════════════════════════════
    public static readonly string[] Languages  = { "繁體中文", "简体中文", "English", "日本語", "한국어" };
    public static readonly string[] Locales    = { "zh_TW", "zh_CN", "en", "ja", "ko" };
    public static readonly string[] TextSpeeds = { "慢", "普通", "快" };
    public static readonly float[]  TypeValues = { 0.06f, 0.03f, 0.01f };

    /// <summary>音量變更時觸發，供各場景即時更新音量</summary>
    public static event Action OnVolumeChanged;
    public static event Action OnLanguageChanged;

    // 設定檔路徑
    private const string ConfigPath    = "user://settings.cfg";
    private const string Section       = "audio";
    private const string SectionUI     = "ui";
    private const string SectionGame   = "game";

    // ═══════════════════════════════════════════════════════════
    //  生命週期
    // ═══════════════════════════════════════════════════════════
    public override void _Ready()
    {
        if (Instance != null && Instance != this)
        {
            QueueFree();
            return;
        }
        Instance = this;
        I18n.RegisterToGodot();
        Load();

        // 延遲一幀確保視窗設定生效，避免被引擎初始化覆蓋
        Callable.From(() =>
        {
            if (IsFullscreen)
                SetFullscreen(true);
            else
                ApplyResolution();
        }).CallDeferred();
    }

    // ═══════════════════════════════════════════════════════════
    //  音量設定
    // ═══════════════════════════════════════════════════════════

    /// <summary>設定主音量（控制 Master 音訊匯流排）</summary>
    public void SetMasterVolume(float v)
    {
        MasterVolume = Mathf.Clamp(v, 0f, 1f);
        ApplyMasterVolume();
        OnVolumeChanged?.Invoke();
    }

    /// <summary>設定音樂音量</summary>
    public void SetMusicVolume(float v)
    {
        MusicVolume = Mathf.Clamp(v, 0f, 1f);
        OnVolumeChanged?.Invoke();
    }

    /// <summary>設定音效音量</summary>
    public void SetSFXVolume(float v)
    {
        SFXVolume = Mathf.Clamp(v, 0f, 1f);
        OnVolumeChanged?.Invoke();
    }

    /// <summary>設定語音音量</summary>
    public void SetVoiceVolume(float v)
    {
        VoiceVolume = Mathf.Clamp(v, 0f, 1f);
        OnVolumeChanged?.Invoke();
    }

    /// <summary>記下「玩家已經選過語言」並存檔，之後啟動就不再問（除非 MainMenuRuntime.AskLanguageEveryLaunch 打開）。</summary>
    public void MarkLanguageChosen()
    {
        LanguageChosen = true;
        Save();
    }

    public void SetLanguage(int i)
    {
        LanguageIndex = Mathf.Clamp(i, 0, Languages.Length - 1);
        string loc = Locales[LanguageIndex];
        // Keep the original theme metrics; use NotoSansCJKtc-Regular.otf first for CJK glyphs so exported builds never fall back to PMingLiU.
        var otherCjk = GD.Load<Font>("res://Resources/Fonts/NotoSansCJKtc-Regular.otf");
        var jhengHei = new SystemFont { FontNames = new[] { "Microsoft JhengHei", "Microsoft JhengHei UI" } };
        if (otherCjk != null)
            jhengHei.Fallbacks = new Godot.Collections.Array<Font> { otherCjk };

        var defaultTheme = ThemeDB.GetDefaultTheme();
        if (defaultTheme != null) defaultTheme.DefaultFont = jhengHei;
        var projectTheme = ThemeDB.GetProjectTheme();
        if (projectTheme != null) projectTheme.DefaultFont = jhengHei;

        var themeFont = ThemeDB.FallbackFont;
        if (themeFont != null && themeFont != jhengHei && themeFont != otherCjk)
        {
            var fallbacks = new Godot.Collections.Array<Font> { jhengHei };
            if (otherCjk != null) fallbacks.Add(otherCjk);
            themeFont.Fallbacks = fallbacks;
        }
        TranslationServer.SetLocale(loc);
        I18n.CurrentLocale = loc;
        OnLanguageChanged?.Invoke();
    }
    public void SetResolution(int i)
    {
        ResolutionIndex = Mathf.Clamp(i, 0, Resolutions.Length - 1);
        if (!IsFullscreen)
        {
            ApplyResolution();
        }
    }

    /// <summary>套用解析度至視窗並置中</summary>
    public void ApplyResolution()
    {
        var targetSize = Resolutions[ResolutionIndex];

        // 1. 同步設置高階 Window 屬性（確保 Godot 編輯器內嵌遊戲檢視 SubWindow 響應尺寸變化）
        var win = GetWindow();
        if (win != null)
        {
            win.Mode = Window.ModeEnum.Windowed;
            win.Size = targetSize;
        }

        // 2. 設置底層作業系統視窗（適用於獨立視窗與發布後 .exe 遊戲）
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(targetSize);

        var area = DisplayServer.ScreenGetUsableRect();
        var posX = area.Position.X + Mathf.Max(0, (area.Size.X - targetSize.X) / 2);
        var posY = area.Position.Y + Mathf.Max(0, (area.Size.Y - targetSize.Y) / 2);
        DisplayServer.WindowSetPosition(new Vector2I(posX, posY));
    }

    public void SetTextSpeed(int i)   => TextSpeed = Mathf.Clamp(i, 0, TypeValues.Length - 1);
    public void SetInteractAlpha(float a) => InteractAlpha = Mathf.Clamp(a, 0.2f, 1f);

    /// <summary>設定全螢幕</summary>
    public void SetFullscreen(bool f)
    {
        IsFullscreen = f;
        var win = GetWindow();
        if (f)
        {
            if (win != null)
                win.Mode = Window.ModeEnum.Fullscreen;
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }
        else
        {
            if (win != null)
                win.Mode = Window.ModeEnum.Windowed;
            ApplyResolution();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  儲存 / 載入（使用 ConfigFile）
    // ═══════════════════════════════════════════════════════════

    /// <summary>儲存設定到檔案</summary>
    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "master",  MasterVolume);
        cfg.SetValue(Section, "music",   MusicVolume);
        cfg.SetValue(Section, "sfx",     SFXVolume);
        cfg.SetValue(Section, "voice",   VoiceVolume);
        cfg.SetValue(SectionUI,   "language",   LanguageIndex);
        cfg.SetValue(SectionUI,   "language_chosen", LanguageChosen);
        cfg.SetValue(SectionUI,   "fullscreen", IsFullscreen);
        cfg.SetValue(SectionUI,   "textspeed",  TextSpeed);
        cfg.SetValue(SectionUI,   "resolution", ResolutionIndex);
        cfg.SetValue(SectionUI,   "interact_alpha", InteractAlpha);
        cfg.SetValue(SectionUI,   "tutorial_enabled", TutorialEnabled);
        // 全年齡 / R18 設定
        bool r18 = PlayerDataManager.Instance?.R18ContentEnabled ?? DemoMode.Enabled;
        cfg.SetValue(SectionGame, "r18",        r18);
        cfg.Save(ConfigPath);
    }

    /// <summary>從檔案載入設定</summary>
    public void Load()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(ConfigPath) != Error.Ok)
        {
            // 檔案不存在，使用預設值
            SetLanguage(LanguageIndex);
            ApplyMasterVolume();
            SetFullscreen(IsFullscreen);
            return;
        }

        MasterVolume  = (float)cfg.GetValue(Section, "master",  0.5f);
        MusicVolume   = (float)cfg.GetValue(Section, "music",   0.5f);
        SFXVolume     = (float)cfg.GetValue(Section, "sfx",     0.5f);
        VoiceVolume   = (float)cfg.GetValue(Section, "voice",   0.5f);
        LanguageIndex = (int)cfg.GetValue(SectionUI, "language",   0);
        LanguageChosen = (bool)cfg.GetValue(SectionUI, "language_chosen", false);
        IsFullscreen  = (bool)cfg.GetValue(SectionUI, "fullscreen", false);
        TextSpeed     = (int)cfg.GetValue(SectionUI, "textspeed",  1);
        SetInteractAlpha((float)cfg.GetValue(SectionUI, "interact_alpha", 0.85f));
        TutorialEnabled = (bool)cfg.GetValue(SectionUI, "tutorial_enabled", true);

        SetResolution((int)cfg.GetValue(SectionUI, "resolution", 3));
        SetLanguage(LanguageIndex);
        SetTextSpeed(TextSpeed);
        // 全年齡 / R18 設定（預設 true = R18 開啟）
        bool savedR18 = (bool)cfg.GetValue(SectionGame, "r18", DemoMode.Enabled);
        if (PlayerDataManager.Instance != null)
            PlayerDataManager.Instance.SetR18(savedR18);
        // 套用音量
        ApplyMasterVolume();
        OnVolumeChanged?.Invoke();
        SetFullscreen(IsFullscreen);
    }

    /// <summary>將主音量套用到 Godot 音訊匯流排</summary>
    /// <summary>整體音量再降 10%（滑桿顯示不變，實際輸出 ×0.9）。</summary>
    public const float OverallGain = 0.9f;

    private void ApplyMasterVolume()
    {
        // 使用 Master 匯流排控制全域音量
        int busIdx = AudioServer.GetBusIndex("Master");
        if (busIdx >= 0)
        {
            // 音量 0 時靜音；否則轉換為分貝
            if (MasterVolume <= 0f)
                AudioServer.SetBusMute(busIdx, true);
            else
            {
                AudioServer.SetBusMute(busIdx, false);
                AudioServer.SetBusVolumeDb(busIdx, Mathf.LinearToDb(MasterVolume * OverallGain));
            }
        }
    }

    /// <summary>單一 SE 音效的個別音量倍率（RPG Maker 內建音效音量偏大，預設減半至 0.5f）。</summary>
    public static float GetSeVolumeScale(string seName)
    {
        if (string.IsNullOrWhiteSpace(seName)) return 1f;
        string key = System.IO.Path.GetFileNameWithoutExtension(seName.Trim());
        return key switch
        {
            "Phone"  => 0.5f,
            "Water1" => 0.5f,
            "Blow1"  => 0.5f,
            "Open1"  => 0.5f,
            // 父母吵架那段：把幾個音效的實際響度對齊（平均音量約 -22 dB）
            "maoudamashii_impact07" => 0.12f,
            "maoudamashii_impact09" => 0.30f,
            "maoudamashii_door02"   => 0.50f,
            _        => 1f,
        };
    }

    /// <summary>套用 SE 音量並播放（自動乘上 SFXVolume 與個別 SE 音量倍率）。</summary>
    public static void PlaySeWithScale(AudioStreamPlayer player, AudioStream clip, string seName)
    {
        if (player == null || !GodotObject.IsInstanceValid(player) || clip == null) return;
        float baseVol = Instance?.SFXVolume ?? 1f;
        float linear = Mathf.Clamp(baseVol * GetSeVolumeScale(seName), 0f, 1f);
        player.VolumeDb = linear <= 0.0001f ? -80f : Mathf.LinearToDb(linear);
        player.Stream = clip;
        player.Play();
    }
}
