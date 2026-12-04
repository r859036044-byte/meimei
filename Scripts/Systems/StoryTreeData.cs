using System.Collections.Generic;

/// <summary>
/// 故事樹結構資料（自動從劇情工房匯出）
/// </summary>
public static class StoryTreeData
{
    public enum NodeType { Story, Choice, Ending, Challenge, Route, Incomplete }

    public readonly struct StoryEdge
    {
        public readonly string Label;
        public readonly string To;
        public readonly bool Shared;
        public StoryEdge(string label, string to, bool shared = false)
            => (Label, To, Shared) = (label, to, shared);
    }

    public sealed class StoryNode
    {
        public string Id;
        public string Label;
        public NodeType Type;
        public string Time;
        public string File;       // null = 無對話檔
        public int EndingNum;     // 0 = 非結局, -1 = 無編號結局
        public string EndingLabel; // e.g. "結局11b"
        public string Preview;
    }

    public const string TreeRoot = "N008";

    // ═══════════════════════════════════════════════════════════
    //  依全年齡開關切換的「目前」資料（圖鑒／樹狀圖一律用這三個）
    //  全年齡開啟 → AA*；關閉（R18）→ 原本的 Nodes / Edges / TreeRoot，完全不動
    // ═══════════════════════════════════════════════════════════
    public static Dictionary<string, StoryNode> CurNodes => GalleryDataManager.AllAgesMode ? AANodes : Nodes;
    public static Dictionary<string, List<StoryEdge>> CurEdges => GalleryDataManager.AllAgesMode ? AAEdges : Edges;
    public static string CurRoot => GalleryDataManager.AllAgesMode ? AATreeRoot : TreeRoot;

    // ═══════════════════════════════════════════════════════════
    //  全年齡版（5 個結局）
    //  圖鑒顯示的結局名稱就寫在下面 AAEndings 裡（和劇本 JSON 的標題分開）；
    //  Day3_Start.json 結局標題行的 "endNo" 對應這裡的編號
    // ═══════════════════════════════════════════════════════════
    public readonly struct AAEnding
    {
        public readonly string Name, Desc, Day1Var, Day2Var;
        public readonly int Pick; // 第3天深夜選擇框要選第幾個（-1 = 沒有選擇）
        public AAEnding(string name, string desc, string d1, string d2, int pick)
            => (Name, Desc, Day1Var, Day2Var, Pick) = (name, desc, d1, d2, pick);
    }

    // ═══════════════════════════════════════════════════════════
    //  全年齡結局 1~5：只看心情 Mood／雌小鬼值 Brat（0~100），不再看蓋不蓋被子
    //  做法：每個結局有一個「理想點」(心情, 雌小鬼值)，玩家的數值離哪個理想點最近就是哪個結局，所以不會有沒結局的空隙。
    //  （結局 6 雌小鬼值滿 100、結局 7 心情歸 0 優先，不在這裡判斷。）
    //  之前「蓋被子路徑＋門檻」的版本備份在專案根目錄 backup_before_ending_stats/ 和 git 提交 838bf00。
    // ═══════════════════════════════════════════════════════════
    public static readonly (int ending, float mood, float brat)[] AAEndingTargets =
    {
        (1, 90f, 10f),   // 我喜歡我的妹妹是雌小鬼（真結局）：心情很高、雌小鬼很低
        (3, 55f, 70f),   // 課後輔導：心情中等、雌小鬼偏高
        (5, 15f, 50f),   // 斷線的風箏（已融合「無聲的拒絕」）：心情很低、雌小鬼中等。結局 4 不再觸發，這個區域改成走結局 7（離家出走）
        (2,  7f, 90f),   // 雜魚敗犬：心情超低、雌小鬼超高（結局 2「衝動的代價」已拿掉，第 3 晚深夜不再有選擇，一律走結局 1）
    };

    /// <summary>已經從遊戲拿掉、不會再觸發的結局（劇本內容還留著，只是不能觸發、圖鑒也不顯示）：
    /// 2＝衝動的代價（併入結局 1 雜魚敗犬）、4＝無聲的拒絕（融合進結局 7 斷線的風箏）。想恢復就把它從這裡拿掉並還原觸發條件。</summary>
    public static bool AAEndingRemoved(int n) => n == 6 || n == 7;   // 2026-11-23 重新編號：舊 2（衝動的代價）→6、舊 4（無聲的拒絕）→7

    /// <summary>算出的結局編號 → 要不要走「離家出走」結局 7（斷線的風箏，Ending4 場景播 Day2_Start(bad end)）。</summary>
    public static bool AAEndingIsBadEnd(int ending) => ending == 5;

    /// <summary>依心情、雌小鬼值決定結局（結局 7＝心情 0、結局 6＝雌小鬼 100，由別處優先判定，不在這裡）：
    ///   結局 1：心情 &lt; 30
    ///   結局 5：心情 &gt; 80 且 雌小鬼 ≤ 30
    ///   結局 3：其餘（心情 ≥ 30；心情 &gt; 80 但雌小鬼 &gt; 30 也算在這）</summary>
    public static int PickAAEndingByStats(float mood, float brat)
    {
        if (mood < 30f) return 2;                       // 雜魚敗犬
        if (mood > 80f && brat <= 30f) return 1;        // 真結局：我喜歡我的妹妹是雌小鬼
        return 3;                                       // 課後輔導
    }

    /// <summary>結局編號對應的劇本路徑（劇本裡 day1／day2 的 blanket／noBlanket 分段只是「分段標籤」，現在由數值推出來）。</summary>
    public static (bool d1Cover, bool d2Cover) AAEndingPath(int ending) => ending switch
    {
        1 => (true, true),
        7 => (true, false),
        3 => (false, true),
        _ => (false, false),
    };

    public const string AAEndingBadEndVar = "__aa_badend7";   // 結局7 重播用的標記（不是真的劇情變數）
    public static readonly AAEnding[] AAEndings =
    {
        default, // [0] 不使用
        // 2026-11-23 重新編號：真結局放 1 號，其餘照原本順序往下排、中間不留空；已拿掉的兩個結局放最後（6、7，圖鑒不顯示）
        new("我喜歡我的妹妹是雌小鬼", "心情高於 80 且雌小鬼值 30 以下",      "day1_blanket",   "day2_blanket",   -1), // 結局1（真結局，舊 5）
        new("雜魚敗犬",     "心情低於 30",   "day1_noBlanket", "day2_noBlanket", 0), // 結局2（舊 1）
        new("課後輔導~❤",   "心情 30～80（心情高於 80 但雌小鬼值高於 30 也算）",        "day1_noBlanket", "day2_blanket",   -1), // 結局3
        new("雌小鬼大小姐",     "雌小鬼值滿 100（心情沒歸 0）",  "mesugaki100",    "mesugaki100",    -1), // 結局4（舊 6）：重播時把 mesugaki100 設成 1，播 Day3_Start 開頭那段
        new("斷線的風箏",       "心情歸 0 → 莉奈離家出走",        AAEndingBadEndVar, AAEndingBadEndVar, -1), // 結局5（舊 7）：播 Day2_Start(bad end)（重播時特別處理，見 LivingRoomRuntime.ReplayAAEndingAsync）
        new("衝動的代價",       "第1晚不做 → 第2晚不做 → 教訓妹妹", "day1_noBlanket", "day2_noBlanket", 1), // 結局6（舊 2，已拿掉）
        new("無聲的拒絕",       "第1晚蓋被子 → 第2晚不做",        "day1_blanket",   "day2_noBlanket", -1), // 結局7（舊 4，已拿掉）
    };

    public static readonly (string id, string label, string night)[] AABranchDefs =
    {
        // 全年齡的路線其實是看心情／雌小鬼值決定（不是真的蓋被子），名稱先用中性的「路線A／B」＋判定條件，要改名改這裡的第二欄
        ("aa_n1_idle",  "路線B（心情不夠高或雌小鬼值偏高）", "第１晚"),
        ("aa_n1_cover", "路線A（心情高且雌小鬼值低）",       "第１晚"),
        ("aa_n2_idle",  "路線B",                             "第２晚"),
        ("aa_n2_cover", "路線A",                             "第２晚"),
    };

    // ═══════════════════════════════════════════════════════════
    //  結局顯示順序（2026-12-01）：圖鑒、故事樹顯示的「結局N」編號與排序
    //  只影響「顯示」——內部編號（存檔、Ending 場景、劇本 endNo）完全不變，所以舊存檔不受影響。
    //  兩個模式用同一套分類順序：真結局 → 好結局 → 普通結局 → 壞結局（每組內照原本編號順序）。
    //  想調整順序或分類：只改下面兩個陣列（數字＝內部結局編號）。
    // ═══════════════════════════════════════════════════════════
    public enum EndKind { True, Good, Normal, Bad, Unsorted }
    public static string EndKindName(EndKind k) => k switch
    {
        EndKind.True => "真結局", EndKind.Good => "好結局", EndKind.Normal => "普通結局", EndKind.Bad => "壞結局", _ => "未分類",
    };

    // R18（18 個）：真結局 = 內部 18（有兩天都插入高潮的那條）
    // 分類依據：N 系列劇本（11～18）結尾自帶的 True／Normal／Bad End 標記；舊版劇本（1～10）依檔名判斷，
    // 看不出來的（1 劇本待填、3 小遊戲結局、9 檔名是 true end 但名稱不符）先放「未分類」，等你自己標記後再搬。
    public static readonly (EndKind kind, int[] ids)[] R18EndingGroups =
    {
        (EndKind.True,     new[] { 18 }),
        (EndKind.Good,     new[] { 11, 14, 10, 7, 8 }),   // 11、14＝劇本標 True End；10＝good end（沙發）；7、8＝special end
        (EndKind.Normal,   new[] { 5, 6, 13, 17 }),       // 5、6＝normal end；13、17＝Normal End
        (EndKind.Bad,      new[] { 2, 4, 12, 15, 16 }),   // 2、4＝bad end；12、15、16＝Bad End
        (EndKind.Unsorted, new[] { 1, 3, 9 }),
    };

    // 全年齡（5 個有效；內部 6、7 已拿掉不顯示）：真結局 = 內部 1
    public static readonly (EndKind kind, int[] ids)[] AAEndingGroups =
    {
        (EndKind.True,   new[] { 1 }),
        (EndKind.Good,   new[] { 3, 4 }),   // 課後輔導、雌小鬼大小姐
        (EndKind.Normal, new[] { 2 }),      // 雜魚敗犬
        (EndKind.Bad,    new[] { 5 }),      // 斷線的風箏
    };

    public static (EndKind kind, int[] ids)[] EndingGroups(bool allAges) => allAges ? AAEndingGroups : R18EndingGroups;

    /// <summary>內部結局編號 → 顯示編號（1 起算；找不到回傳原編號）</summary>
    public static int EndingDisplayNo(bool allAges, int id)
    {
        int no = 0;
        foreach (var (_, ids) in EndingGroups(allAges))
            foreach (var i in ids) { no++; if (i == id) return no; }
        return id;
    }

    /// <summary>故事樹節點標籤開頭的「結局N」換成顯示編號（只換有結局編號的節點）</summary>
    public static string EndingDisplayLabel(string label, int endingNum, bool allAges)
    {
        if (endingNum <= 0 || string.IsNullOrEmpty(label)) return label;
        return System.Text.RegularExpressions.Regex.Replace(label, @"^結局\d+",
            "結局" + EndingDisplayNo(allAges, endingNum), System.Text.RegularExpressions.RegexOptions.None);
    }

    public const string AATreeRoot = "A00";

    public static readonly Dictionary<string, StoryNode> AANodes = new()
    {
        ["A00"] = new() { Id="A00", Label="序章 第1天",          Type=NodeType.Story,  Time="D1",   File="Prologue/prologue",   Preview="" },
        ["A01"] = new() { Id="A01", Label="第1天 夜晚：選擇",    Type=NodeType.Choice, Time="D1晚上", File="Prologue/prologue",   Preview="" },
        ["A02"] = new() { Id="A02", Label="第2天（第1晚不做）",  Type=NodeType.Story,  Time="D2",   File="Day2/Day2_Start2",    Preview="" },
        ["A03"] = new() { Id="A03", Label="第2天（第1晚蓋被）",  Type=NodeType.Story,  Time="D2",   File="Day2/Day2_Start2",    Preview="" },
        ["A04"] = new() { Id="A04", Label="第2天 夜晚：選擇",    Type=NodeType.Choice, Time="D2晚上", File="Day2/Day2_Start2",    Preview="" },
        ["A05"] = new() { Id="A05", Label="第2天 夜晚：選擇",    Type=NodeType.Choice, Time="D2晚上", File="Day2/Day2_Start2",    Preview="" },
        ["A06"] = new() { Id="A06", Label="第3天（兩晚都不做）", Type=NodeType.Story,  Time="D3",   File="Day3/Day3_Start",     Preview="" },
        ["A07"] = new() { Id="A07", Label="第3天（第2晚蓋被）",  Type=NodeType.Story,  Time="D3",   File="Day3/Day3_Start",     Preview="" },
        ["A08"] = new() { Id="A08", Label="第3天（第2晚不做）",  Type=NodeType.Story,  Time="D3",   File="Day3/Day3_Start",     Preview="" },
        ["A09"] = new() { Id="A09", Label="第3天（兩晚都蓋被）", Type=NodeType.Story,  Time="D3",   File="Day3/Day3_Start",     Preview="" },
        ["A10"] = new() { Id="A10", Label="第3天 深夜：選擇",    Type=NodeType.Choice, Time="D3深夜", File="Day3/Day3_Start",     Preview="" },
        ["AE1"] = new() { Id="AE1", Label="結局2 雜魚敗犬",   Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=2, EndingLabel="結局2", Preview="" },
        ["AE2"] = new() { Id="AE2", Label="結局6 衝動的代價",     Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=6, EndingLabel="結局6", Preview="" },
        ["AE3"] = new() { Id="AE3", Label="結局3 課後輔導~❤", Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=3, EndingLabel="結局3", Preview="" },
        ["AE4"] = new() { Id="AE4", Label="結局7 無聲的拒絕",     Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=7, EndingLabel="結局7", Preview="" },
        ["AE5"] = new() { Id="AE5", Label="結局1 我喜歡我的妹妹是雌小鬼", Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=1, EndingLabel="結局1", Preview="" },
        ["AE6"] = new() { Id="AE6", Label="結局4 雌小鬼大小姐", Type=NodeType.Ending, Time="D3", File="Day3/Day3_Start", EndingNum=4, EndingLabel="結局4", Preview="" },
        ["AE7"] = new() { Id="AE7", Label="結局5 斷線的風箏",   Type=NodeType.Ending, Time="D2", File="Endings/Day2_Start(bad end)", EndingNum=5, EndingLabel="結局5", Preview="" },
    };

    public static readonly Dictionary<string, List<StoryEdge>> AAEdges = new()
    {
        ["A00"] = new() { new("繼續", "A01"), new("雌小鬼值滿100", "AE6"), new("心情歸0", "AE7") },
        ["A01"] = new() { new("什麼都不做", "A02"), new("蓋被子", "A03") },
        ["A02"] = new() { new("繼續", "A04") },
        ["A03"] = new() { new("繼續", "A05") },
        ["A04"] = new() { new("什麼都不做", "A06"), new("蓋被子", "A07") },
        ["A05"] = new() { new("什麼都不做", "A08"), new("蓋被子", "A09") },
        ["A06"] = new() { new("繼續", "A10") },
        ["A10"] = new() { new("忍耐", "AE1"), new("教訓妹妹", "AE2") },
        ["A07"] = new() { new("結局", "AE3") },
        ["A08"] = new() { new("結局", "AE4") },
        ["A09"] = new() { new("結局", "AE5") },
    };

    /// <summary>全年齡劇情變數 → 要解鎖的分支 id 與樹狀圖節點</summary>
    public static (string branch, string[] nodes) AAUnlocksFor(string varName)
    {
        var pdm = PlayerDataManager.Instance;
        bool d1Cover = (pdm?.GetDialogueVar("day1_blanket") ?? 0) > 0;
        return varName switch
        {
            "day1_noBlanket" => ("aa_n1_idle",  new[] { "A00", "A01", "A02", "A04" }),
            "day1_blanket"   => ("aa_n1_cover", new[] { "A00", "A01", "A03", "A05" }),
            "day2_noBlanket" => ("aa_n2_idle",  d1Cover ? new[] { "A08" } : new[] { "A06", "A10" }),
            "day2_blanket"   => ("aa_n2_cover", d1Cover ? new[] { "A09" } : new[] { "A07" }),
            _ => (null, null),
        };
    }

    public static readonly Dictionary<string, StoryNode> Nodes = new()
    {
        ["N001"] = new() { Id="N001", Label="第一天夜晚：選擇", Type=NodeType.Choice, Time="D1晚上", File="Prologue/Day1LinaiFirst（12）", EndingNum=0, EndingLabel=null, Preview="嗯？莉奈的房門怎麼沒關緊？\n莉奈……？妳睡著了嗎？\n（房間裡沒有任何回應）" },
        ["N002"] = new() { Id="N002", Label="路線A", Type=NodeType.Route, Time="D1晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N003"] = new() { Id="N003", Label="第2天 早上（摸 · 高潮）", Type=NodeType.Story, Time="D2早上", File="Day2/N003", EndingNum=0, EndingLabel=null, Preview="早、早啊，莉奈。昨天睡得還好嗎？\n哼，還算可以啦。睡得挺香的❤" },
        ["N004"] = new() { Id="N004", Label="第2天 早上（摸 · 沒高潮）", Type=NodeType.Story, Time="D2早上", File="Day2/N004", EndingNum=0, EndingLabel=null, Preview="（沒高潮分支的早上）" },
        ["N006"] = new() { Id="N006", Label="什麼都不做後（NothingRoute）", Type=NodeType.Story, Time="D2早上", File="Day2/N006", EndingNum=0, EndingLabel=null, Preview="（什麼都不做，進入NothingRoute）" },
        ["N007"] = new() { Id="N007", Label="什麼都不做後", Type=NodeType.Story, Time="D3早上", File="Day3/N007", EndingNum=0, EndingLabel=null, Preview="（第3天早上，Nothing路線）" },
        ["N008"] = new() { Id="N008", Label="第1天 早上（序章）", Type=NodeType.Story, Time="D1早上", File="Prologue/prologue", EndingNum=0, EndingLabel=null, Preview="序章：莉奈搬來同居的第一天" },
        ["N009"] = new() { Id="N009", Label="第2天 傍晚", Type=NodeType.Story, Time="D2傍晚", File="Day2/N009", EndingNum=0, EndingLabel=null, Preview="（第2天傍晚）" },
        ["N010"] = new() { Id="N010", Label="第2天 晚上：選擇", Type=NodeType.Choice, Time="D2晚上", File="Day2/N010", EndingNum=0, EndingLabel=null, Preview="（第2天晚上，三路分歧）" },
        ["N011"] = new() { Id="N011", Label="第3天 傍晚", Type=NodeType.Story, Time="D3傍晚", File="Day3/N011", EndingNum=0, EndingLabel=null, Preview="（第3天傍晚）" },
        ["N017"] = new() { Id="N017", Label="結局4 雜魚結局", Type=NodeType.Ending, Time="後續", File=null, EndingNum=4, EndingLabel="結局4", Preview="（尚未填寫）" },
        ["N018"] = new() { Id="N018", Label="教訓妹妹", Type=NodeType.Story, Time="D3晚上", File="Day3/N018", EndingNum=0, EndingLabel=null, Preview="（教訓妹妹的劇情）" },
        ["N019"] = new() { Id="N019", Label="第3天 晚上：選擇", Type=NodeType.Choice, Time="D3晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N020"] = new() { Id="N020", Label="挑戰結果（勝敗判定）", Type=NodeType.Challenge, Time="D4早上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N021"] = new() { Id="N021", Label="結局3 雌小鬼的專屬暗號", Type=NodeType.Ending, Time=" — ", File=null, EndingNum=3, EndingLabel="結局3", Preview="（尚未填寫）" },
        ["N022"] = new() { Id="N022", Label="結局2 衝動的代價", Type=NodeType.Ending, Time=" — ", File=null, EndingNum=2, EndingLabel="結局2", Preview="（尚未填寫）" },
        ["N023"] = new() { Id="N023", Label="插入（路由，Nothing線）", Type=NodeType.Route, Time="D2晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N024"] = new() { Id="N024", Label="結局1 斷線的風箏", Type=NodeType.Ending, Time="後續", File=null, EndingNum=1, EndingLabel="結局1", Preview="（尚未填寫）" },
        ["N025"] = new() { Id="N025", Label="插入（路由）", Type=NodeType.Route, Time="D1晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N026"] = new() { Id="N026", Label="情況一高潮後", Type=NodeType.Story, Time="D2早上", File="Day2/N026", EndingNum=0, EndingLabel=null, Preview="（插入高潮後，Day2）" },
        ["N027"] = new() { Id="N027", Label="情況二沒高潮（路由）", Type=NodeType.Route, Time="D2早上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N028"] = new() { Id="N028", Label="情況一高潮（匯入N053）", Type=NodeType.Route, Time="D3早上", File=null, EndingNum=0, EndingLabel=null, Preview="（匯流至第3天早上：插入高潮後）" },
        ["N029"] = new() { Id="N029", Label="情況二沒高潮（路由）", Type=NodeType.Route, Time="D3早上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N030"] = new() { Id="N030", Label="傍晚（B線）", Type=NodeType.Story, Time="D2傍晚", File="Day2/N030", EndingNum=0, EndingLabel=null, Preview="（B線傍晚劇情）" },
        ["N031"] = new() { Id="N031", Label="第2天晚上：選擇（B線）", Type=NodeType.Choice, Time="D2晚上", File="Day2/N031", EndingNum=0, EndingLabel=null, Preview="（B線第2天晚上選擇）" },
        ["N032"] = new() { Id="N032", Label="摸摸後（無高潮線）", Type=NodeType.Story, Time="D3早上", File="Day3/N032", EndingNum=0, EndingLabel=null, Preview="（第三天早上，持續摸摸線）" },
        ["N033"] = new() { Id="N033", Label="插入（路由，B線）", Type=NodeType.Route, Time="D3早上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N034"] = new() { Id="N034", Label="傍晚（無高潮線）", Type=NodeType.Story, Time="D3傍晚", File="Day3/N034", EndingNum=0, EndingLabel=null, Preview="（傍晚劇情）" },
        ["N035"] = new() { Id="N035", Label="摸摸（路由，B線）", Type=NodeType.Route, Time="D3傍晚", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N036"] = new() { Id="N036", Label="晚上（無高潮線）", Type=NodeType.Story, Time="D3晚上", File="Day3/N036", EndingNum=0, EndingLabel=null, Preview="（晚上劇情）" },
        ["N037"] = new() { Id="N037", Label="結局5 無聲的拒絕", Type=NodeType.Ending, Time="D3", File=null, EndingNum=5, EndingLabel="結局5", Preview="（尚未填寫）" },
        ["N038"] = new() { Id="N038", Label="第2天 傍晚（插入高潮線）", Type=NodeType.Story, Time="D2傍晚", File="Day2/N038", EndingNum=0, EndingLabel=null, Preview="【場景：公寓樓下 —— 黃昏】買草莓蛋糕遇見金髮男" },
        ["N039"] = new() { Id="N039", Label="情況一高潮", Type=NodeType.Story, Time="D3晚上", File="Day3/N039", EndingNum=0, EndingLabel=null, Preview="（高潮後翌日）" },
        ["N040"] = new() { Id="N040", Label="情況二沒高潮", Type=NodeType.Story, Time="D3晚上", File="Day3/N040", EndingNum=0, EndingLabel=null, Preview="（情況二沒高潮後）" },
        ["N041"] = new() { Id="N041", Label="插入（路由）", Type=NodeType.Route, Time="後續", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N042"] = new() { Id="N042", Label="摸摸（路由）", Type=NodeType.Route, Time="後續", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N043"] = new() { Id="N043", Label="什麼都沒做後", Type=NodeType.Story, Time="後續", File="Day3/N043", EndingNum=0, EndingLabel=null, Preview="（什麼都沒做後）" },
        ["N044"] = new() { Id="N044", Label="進入後：再次選擇", Type=NodeType.Choice, Time="後續", File="Day3/N044", EndingNum=0, EndingLabel=null, Preview="（進入房間後的選擇）" },
        ["N045"] = new() { Id="N045", Label="結局6 恰如其分的距離", Type=NodeType.Ending, Time="後續", File=null, EndingNum=6, EndingLabel="結局6", Preview="（尚未填寫）" },
        ["N046"] = new() { Id="N046", Label="不進入後", Type=NodeType.Story, Time="後續", File="Day3/N046", EndingNum=0, EndingLabel=null, Preview="（選擇不進入後的劇情）" },
        ["N047"] = new() { Id="N047", Label="高潮後", Type=NodeType.Route, Time="後續", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N048"] = new() { Id="N048", Label="沒高潮後", Type=NodeType.Route, Time="後續", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N049"] = new() { Id="N049", Label="高潮後", Type=NodeType.Story, Time="後續", File="Day3/N049", EndingNum=0, EndingLabel=null, Preview="（摸摸高潮後）" },
        ["N050"] = new() { Id="N050", Label="被抓包的逃兵", Type=NodeType.Story, Time="後續", File="Day3/N050", EndingNum=0, EndingLabel=null, Preview="站住！雜魚哥哥！\n莉奈！\n誰被一個變態連續三天晚上在身上亂摸，還能睡得著啊！" },
        ["N051"] = new() { Id="N051", Label="結局7 無盡的榨取", Type=NodeType.Ending, Time="後續", File=null, EndingNum=7, EndingLabel="結局7", Preview="（尚未填寫）" },
        ["N052"] = new() { Id="N052", Label="結局8 雌小鬼的專屬早餐", Type=NodeType.Ending, Time="後續", File=null, EndingNum=8, EndingLabel="結局8", Preview="（尚未填寫）" },
        ["N053"] = new() { Id="N053", Label="B線 · 情況一高潮", Type=NodeType.Story, Time="D3早上", File="Day3/N053", EndingNum=0, EndingLabel=null, Preview="（B線高潮後）" },
        ["N054"] = new() { Id="N054", Label="B線 · 情況二沒高潮（路由）", Type=NodeType.Route, Time="D3早上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N055"] = new() { Id="N055", Label="B線 · 傍晚", Type=NodeType.Story, Time="D3傍晚", File="Day3/N055", EndingNum=0, EndingLabel=null, Preview="（B線傍晚）" },
        ["N056"] = new() { Id="N056", Label="結局11 淪為妹妹的專屬玩具", Type=NodeType.Ending, Time="D3", File="Endings/N056", EndingNum=11, EndingLabel="結局11a", Preview="【第三日夜晚 · 莉奈房間】" },
        ["N057"] = new() { Id="N057", Label="傍晚（路線B沒高潮）", Type=NodeType.Story, Time="後續", File="Day3/N057", EndingNum=0, EndingLabel=null, Preview="（傍晚劇情）" },
        ["N058"] = new() { Id="N058", Label="結局9 最熟悉的陌生人", Type=NodeType.Ending, Time="後續", File=null, EndingNum=9, EndingLabel="結局9", Preview="（尚未填寫）" },
        ["N059"] = new() { Id="N059", Label="傍晚（進入選擇）", Type=NodeType.Choice, Time="後續", File="Day3/N059", EndingNum=0, EndingLabel=null, Preview="傍晚劇情，選擇是否進入莉奈房間" },
        ["N060"] = new() { Id="N060", Label="結局10 雌小鬼妹妹的專屬早餐2", Type=NodeType.Ending, Time="後續", File=null, EndingNum=10, EndingLabel="結局10", Preview="（尚未填寫）" },
        ["N061"] = new() { Id="N061", Label="第2天 深夜（插入高潮線）", Type=NodeType.Story, Time="D2晚上", File="Day2/N061", EndingNum=0, EndingLabel=null, Preview="【第二天深夜：莉奈房間外】" },
        ["N062"] = new() { Id="N062", Label="第3天 清晨（插入高潮線）", Type=NodeType.Story, Time="D3早上", File="Day3/N062", EndingNum=0, EndingLabel=null, Preview="【第三日清晨時刻】" },
        ["N063"] = new() { Id="N063", Label="第3天 夜晚（莉奈房間）", Type=NodeType.Story, Time="D3晚上", File="Day3/N063", EndingNum=0, EndingLabel=null, Preview="【第三日夜晚 —— 莉奈房間】" },
        ["N064"] = new() { Id="N064", Label="第3天 夜晚（浴室擦背）", Type=NodeType.Story, Time="D3晚上", File="Endings/N064", EndingNum=0, EndingLabel=null, Preview="第三日夜晚 · 浴室。雜魚哥哥，幫我擦背❤" },
        ["N065"] = new() { Id="N065", Label="傍晚劇情（蛋糕）", Type=NodeType.Story, Time="D2傍晚", File="Day2/N065", EndingNum=0, EndingLabel=null, Preview="手裡提著排隊買來的限量版草莓千層蛋糕……" },
        ["N066"] = new() { Id="N066", Label="晚上：第2次夜晚選擇", Type=NodeType.Choice, Time="D2晚上", File="Day2/N066", EndingNum=0, EndingLabel=null, Preview="準備回到自己的房間……沒鎖。這臭小鬼，今天居然又沒關門" },
        ["N067"] = new() { Id="N067", Label="摸摸（路由）", Type=NodeType.Route, Time="D2晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N069"] = new() { Id="N069", Label="什麼都沒做（路由）", Type=NodeType.Route, Time="D2晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N070"] = new() { Id="N070", Label="高潮後・老鼠隱喻", Type=NodeType.Story, Time="D3早上", File="Day2/N070", EndingNum=0, EndingLabel=null, Preview="莉奈，早安。\n早安呀，哥哥～❤" },
        ["N071"] = new() { Id="N071", Label="沒高潮（路由）", Type=NodeType.Route, Time="D2晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N072"] = new() { Id="N072", Label="第3天 傍晚選擇", Type=NodeType.Choice, Time="D3傍晚", File="Day2/N072", EndingNum=0, EndingLabel=null, Preview="（傍晚再次選擇）" },
        ["N073"] = new() { Id="N073", Label="結局11 錯失的時機", Type=NodeType.Ending, Time="D3晚上", File="Endings/N073", EndingNum=0, EndingLabel="結局11b", Preview="莉奈：……喂。我的腰都痠了。" },
        ["N074"] = new() { Id="N074", Label="插入後", Type=NodeType.Story, Time="D3晚上", File="Day2/N074", EndingNum=0, EndingLabel=null, Preview="（插入後）" },
        ["N075"] = new() { Id="N075", Label="插入（路由）", Type=NodeType.Route, Time="D2晚上", File=null, EndingNum=0, EndingLabel=null, Preview="（此處不需要台詞）" },
        ["N076"] = new() { Id="N076", Label="結局13 沉淪的課後輔導", Type=NodeType.Ending, Time="D3晚上", File="Endings/N076", EndingNum=13, EndingLabel="結局13", Preview="莉奈：唔……嗯……好奇怪的感覺……" },
        ["N077"] = new() { Id="N077", Label="結局12 粗暴的代價", Type=NodeType.Ending, Time="D3晚上", File="Endings/N077", EndingNum=12, EndingLabel="結局12", Preview="莉奈：好痛！太深了……快拔出去！你這白痴，快拔出去啊！" },
        ["N080"] = new() { Id="N080", Label="插入 · 高潮後", Type=NodeType.Story, Time="D3早上", File="Day2/N080", EndingNum=0, EndingLabel=null, Preview="（插入高潮後早上）" },
        ["N081"] = new() { Id="N081", Label="插入 · 沒高潮後", Type=NodeType.Story, Time="D3早上", File="Day2/N081", EndingNum=0, EndingLabel=null, Preview="（插入沒高潮後）" },
        ["N082"] = new() { Id="N082", Label="晚上：浴室邀請", Type=NodeType.Choice, Time="D3晚上", File="Day2/N082", EndingNum=0, EndingLabel=null, Preview="今天體育課流了好多汗，背後自己洗不到。雜魚哥哥，進來幫我洗澡❤" },
        ["N083"] = new() { Id="N083", Label="浴室高潮後", Type=NodeType.Choice, Time="D3晚上", File="Day2/N083", EndingNum=0, EndingLabel=null, Preview="我顫抖著手拿起海綿……\n哈啊……嗯……❤" },
        ["N084"] = new() { Id="N084", Label="結局15 笨拙的代價", Type=NodeType.Ending, Time="D3晚上", File="Endings/N084", EndingNum=15, EndingLabel="結局15", Preview="【男主獨白】笨拙的代價" },
        ["N085"] = new() { Id="N085", Label="結局14 浴室裡的沉淪", Type=NodeType.Ending, Time="D3晚上", File="Endings/N085", EndingNum=14, EndingLabel="結局14", Preview="【男主獨白】浴室裡的沉淪" },
        ["N086"] = new() { Id="N086", Label="結局16 笨拙的做愛", Type=NodeType.Ending, Time="D3晚上", File="Endings/N086", EndingNum=16, EndingLabel="結局16", Preview="莉奈：好痛！（笨拙的做愛）" },
        ["N087"] = new() { Id="N087", Label="傍晚：主從分歧", Type=NodeType.Choice, Time="D3傍晚", File="Day2/N087", EndingNum=0, EndingLabel=null, Preview="（傍晚，兩個結局分歧）" },
        ["N088"] = new() { Id="N088", Label="結局18 沉迷於主從遊戲的兄妹", Type=NodeType.Ending, Time="D3晚上", File="Endings/N088", EndingNum=18, EndingLabel="結局18", Preview="這次在莉奈的挑釁下，男主從背後深深插入。" },
        ["N089"] = new() { Id="N089", Label="結局17 被榨取的雜魚玩具", Type=NodeType.Ending, Time="D3晚上", File="Endings/N089", EndingNum=17, EndingLabel="結局17", Preview="莉奈：……喂。" },
        ["N090"] = new() { Id="N090", Label="浴室交合（插入高潮線）", Type=NodeType.Story, Time="D3晚上", File="Endings/N090", EndingNum=0, EndingLabel=null, Preview="那妹妹也要幫助哥❤。把這兩天晚上欠我的，現在全部補給我！❤" },
        ["N091"] = new() { Id="N091", Label="白狼娘變裝路線", Type=NodeType.Choice, Time="後續", File="Endings/N091", EndingNum=0, EndingLabel=null, Preview="【選項 2：白狼娘變裝路線】" },
        ["N092"] = new() { Id="N092", Label="深夜小公園（白毛狼散步）", Type=NodeType.Ending, Time="後續", File="Endings/N092", EndingNum=-1, EndingLabel="延伸結局A", Preview="【深夜 —— 附近的小公園】白毛狼裝散步" },
        ["N093"] = new() { Id="N093", Label="深夜小公園（懷孕白毛狼）", Type=NodeType.Ending, Time="後續", File="Endings/N093", EndingNum=-1, EndingLabel="延伸結局B", Preview="【深夜 —— 附近的小公園】懷孕白毛狼散步" },
    };

    public static readonly Dictionary<string, List<StoryEdge>> Edges = new()
    {
        ["N001"] = new() { new("摸摸", "N002", false), new("什麼都不做", "N006", false), new("插入", "N025", false) },
        ["N002"] = new() { new("高潮", "N003", false), new("沒高潮", "N004", false) },
        ["N003"] = new() { new("傍晚劇情", "N065", false) },
        ["N004"] = new() { new("傍晚劇情", "N030", false) },
        ["N006"] = new() { new("繼續", "N009", false) },
        ["N007"] = new() { new("繼續", "N011", false) },
        ["N008"] = new() { new("繼續", "N001", false) },
        ["N009"] = new() { new("繼續", "N010", false) },
        ["N010"] = new() { new("什麼都不做", "N007", false), new("插入", "N023", false), new("摸摸", "N032", true) },
        ["N011"] = new() { new("繼續", "N019", false) },
        ["N018"] = new() { new("進入挑戰", "N020", false) },
        ["N019"] = new() { new("算了，早點睡吧", "N017", false), new("教訓妹妹", "N018", false) },
        ["N020"] = new() { new("勝利", "N021", false), new("失敗", "N022", false) },
        ["N023"] = new() { new("情況一高潮", "N028", false), new("情況二沒高潮", "N029", false) },
        ["N025"] = new() { new("情況二沒高潮", "N027", false), new("情況1高潮", "N026", false) },
        ["N026"] = new() { new("第二天晚上劇情", "N038", false) },
        ["N027"] = new() { new("進入結局", "N024", true) },
        ["N028"] = new() { new("匯入D3早上", "N053", true) },
        ["N029"] = new() { new("進入結局", "N024", true) },
        ["N030"] = new() { new("第2天晚上劇情", "N031", false) },
        ["N031"] = new() { new("插入", "N033", false), new("摸摸", "N035", false), new("什麼都沒做", "N032", true) },
        ["N032"] = new() { new("傍晚劇情", "N034", false) },
        ["N033"] = new() { new("情況一高潮", "N053", false), new("情況二沒高潮", "N054", false) },
        ["N034"] = new() { new("晚上劇情", "N036", false) },
        ["N035"] = new() { new("情況一高潮", "N039", true), new("情況二沒高潮", "N040", false) },
        ["N036"] = new() { new("結局", "N037", false) },
        ["N038"] = new() { new("傍晚劇情", "N061", false) },
        ["N039"] = new() { new("傍晚劇情", "N059", false) },
        ["N040"] = new() { new("傍晚劇情", "N057", false) },
        ["N041"] = new() { new("高潮", "N047", false), new("沒高潮", "N048", false) },
        ["N042"] = new() { new("高潮", "N049", false), new("沒高潮", "N050", false) },
        ["N043"] = new() { new("結局", "N045", true) },
        ["N044"] = new() { new("插入", "N041", false), new("摸摸", "N042", false), new("什麼都沒做", "N043", false) },
        ["N046"] = new() { new("結局", "N045", false) },
        ["N047"] = new() { new("結局", "N060", false) },
        ["N048"] = new() { new("進入結局", "N024", false) },
        ["N049"] = new() { new("結局", "N052", false) },
        ["N050"] = new() { new("結局", "N051", false) },
        ["N053"] = new() { new("傍晚劇情", "N055", false) },
        ["N054"] = new() { new("進入結局", "N024", true) },
        ["N055"] = new() { new("結局", "N056", false) },
        ["N057"] = new() { new("結局", "N058", false) },
        ["N059"] = new() { new("不進入", "N046", false), new("進入", "N044", false) },
        ["N061"] = new() { new("晚上劇情", "N062", false) },
        ["N062"] = new() { new("結局", "N063", false) },
        ["N063"] = new() { new("結局", "N064", false) },
        ["N064"] = new() { new("繼續", "N090", false) },
        ["N090"] = new() { new("繼續", "N091", false) },
        ["N091"] = new() { new("白毛狼散步", "N092", false), new("懷孕白毛狼", "N093", false) },
        ["N065"] = new() { new("晚上劇情", "N066", false) },
        ["N066"] = new() { new("摸摸", "N067", false), new("什麼都沒做", "N069", false), new("插入", "N075", false) },
        ["N067"] = new() { new("高潮", "N070", false), new("沒高潮", "N071", false) },
        ["N069"] = new() { new("什麼都不做", "N032", false) },
        ["N070"] = new() { new("晚上劇情", "N082", false) },
        ["N071"] = new() { new("繼續", "N039", false) },
        ["N072"] = new() { new("什麼都沒做", "N073", false), new("插入", "N074", false) },
        ["N074"] = new() { new("高潮", "N076", false), new("沒高潮", "N077", false) },
        ["N075"] = new() { new("高潮", "N080", false), new("沒高潮", "N081", false) },
        ["N080"] = new() { new("傍晚劇情", "N087", false) },
        ["N081"] = new() { new("繼續", "N072", false) },
        ["N082"] = new() { new("高潮", "N083", false), new("沒高潮", "N084", false) },
        ["N083"] = new() { new("高潮", "N085", false), new("沒高潮", "N086", false) },
        ["N087"] = new() { new("結局A", "N088", false), new("結局B", "N089", false) },
    };
}
