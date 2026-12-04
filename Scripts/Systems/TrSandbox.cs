using Godot;
using System.Collections.Generic;
using System.Reflection;

/// <summary>小遊戲入口 →「調教室（重現情境）」：從主選單選好情境後進 TR 自由玩，結束後完全不影響劇情進度。
///  做法：進場前把 PlayerDataManager 所有欄位（含劇情變數）拍一張快照，離開 TR 時整張還原。</summary>
public static class TrSandbox
{
    public static bool Active;
    public static int Night = 1;      // 1/2/3
    public static int State = 0;      // 莉奈狀態：0 剛開始 1 害羞期待 2 雌小鬼囂張 3 心情低落
    public static int Pose = 0;       // 0 穿著（普通腿） 1 脫掉衣服 2 衣服內褲都脫掉 3 M 腿（內褲還在）
    public static int Male = 0;       // 0 普通 1 已硬
    public static int Ending = 0;     // 0 夜晚（平常） 1 真結局（白天：莉奈睜著眼、所有夜間效果關掉）
    public static bool TrueEnding => Active && Ending == 1;
    public static readonly string[] EndingNames = { "夜晚（平常）", "真結局（睜眼・無夜間效果）" };

    public static readonly string[] NightNames = { "第一晚", "第二晚", "第三晚" };
    public static readonly string[] StateNames = { "剛開始（普通）", "害羞又期待", "雌小鬼囂張", "心情低落" };
    public static readonly string[] PoseNames = { "穿著衣服（普通腿）", "衣服脫掉（普通腿）", "衣服、內褲都脫掉", "M 字腿（內褲還在）" };
    public static readonly string[] MaleNames = { "普通", "已經硬了" };

    // 各狀態的 (心情, 雌小鬼值, 濕度)
    public static (int mood, int brat, float wet) StateValues() => State switch
    {
        1 => (65, 15, 30f),
        2 => (45, 75, 0f),
        3 => (12, 40, 0f),
        _ => (50, 30, 0f),
    };

    const string SavePath = "user://tr_sandbox.cfg";

    /// <summary>讀上次選的情境（沒存過就用預設）。</summary>
    public static void LoadSaved()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(SavePath) != Error.Ok) return;
        Night = Mathf.Clamp((int)cfg.GetValue("s", "night", Night), 1, 3);
        State = Mathf.Clamp((int)cfg.GetValue("s", "state", State), 0, StateNames.Length - 1);
        Pose = Mathf.Clamp((int)cfg.GetValue("s", "pose", Pose), 0, PoseNames.Length - 1);
        Male = Mathf.Clamp((int)cfg.GetValue("s", "male", Male), 0, MaleNames.Length - 1);
        Ending = Mathf.Clamp((int)cfg.GetValue("s", "ending", Ending), 0, EndingNames.Length - 1);
    }

    /// <summary>把目前選的情境存起來，下次打開還是這組。</summary>
    public static void SaveCurrent()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("s", "night", Night); cfg.SetValue("s", "state", State); cfg.SetValue("s", "pose", Pose); cfg.SetValue("s", "male", Male); cfg.SetValue("s", "ending", Ending);
        cfg.Save(SavePath);
    }

    static Dictionary<FieldInfo, object> _snap;

    public static void Begin()
    {
        var pdm = PlayerDataManager.Instance;
        _snap = new Dictionary<FieldInfo, object>();
        if (pdm != null)
            foreach (var f in pdm.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (typeof(System.Delegate).IsAssignableFrom(f.FieldType) || typeof(GodotObject).IsAssignableFrom(f.FieldType)) continue;
                if (f.IsInitOnly && !(f.GetValue(pdm) is Dictionary<string, int>)) continue;
                var v = f.GetValue(pdm);
                _snap[f] = v is Dictionary<string, int> d ? new Dictionary<string, int>(d) : v;
            }
        Active = true;
        GD.Print($"[TrSandbox] 開始：{NightNames[Night - 1]}／{StateNames[State]}／{PoseNames[Pose]}／{MaleNames[Male]}");
    }

    public static void End()
    {
        if (!Active) return;
        Active = false;
        var pdm = PlayerDataManager.Instance;
        if (pdm != null && _snap != null)
            foreach (var kv in _snap)
            {
                try
                {
                    if (kv.Value is Dictionary<string, int> src && kv.Key.GetValue(pdm) is Dictionary<string, int> dst)
                    { dst.Clear(); foreach (var p in src) dst[p.Key] = p.Value; }
                    else if (!kv.Key.IsInitOnly) kv.Key.SetValue(pdm, kv.Value);
                }
                catch (System.Exception) { }
            }
        _snap = null;
        GD.Print("[TrSandbox] 結束：劇情數值已還原");
    }
}
