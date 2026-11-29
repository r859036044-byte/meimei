using Godot;

/// <summary>
/// Steam 全年齡版開關（與 DemoMode 同樣用匯出 feature tag 啟用，不必改程式碼）。
/// 匯出預設「AllAges」的 Custom Features 填 allages 即啟用。啟用後：
///   1. R18ContentEnabled 永遠為 false（不讀 settings.cfg 的 r18、SetR18 也無效）。
///   2. 設定裡「全年齡／R18」勾選隱藏。
///   3. 密技／F9 開發者工具關閉（開發者工具有 R18 切換）。
/// 編輯器內執行（沒有此 tag）完全不受影響。
/// </summary>
public static class AllAgesBuild
{
    static bool? _cached;
    public static bool Enabled => _cached ??= OS.HasFeature("allages");
}
