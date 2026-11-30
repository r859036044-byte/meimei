using Godot;
using System.Collections.Generic;

/// <summary>
/// BGM 斷點續播：BGM 被 "stop" 停掉、或被換成別首時，記下播到哪裡；
/// 之後再播同一首，就從斷掉的地方接著播，不從頭開始。
/// </summary>
public static class BgmResume
{
    static readonly Dictionary<string, float> _pos = new();

    public static void Save(string name, AudioStreamPlayer player)
    {
        if (string.IsNullOrEmpty(name) || player == null || !GodotObject.IsInstanceValid(player) || !player.Playing) return;
        _pos[name.Trim()] = player.GetPlaybackPosition();
    }

    /// <summary>取出並清掉這首的斷點（沒有紀錄回傳 0）。</summary>
    public static float Take(string name, AudioStream stream)
    {
        if (string.IsNullOrEmpty(name) || !_pos.TryGetValue(name.Trim(), out float p)) return 0f;
        _pos.Remove(name.Trim());
        return 0f;   // 目前設定：BGM 一律從頭播放（要改回斷點續播，刪掉這一行）
        float len = stream != null ? (float)stream.GetLength() : 0f;
        if (len > 0f && p >= len - 1f) return 0f;
        return Mathf.Max(0f, p);
    }
}
