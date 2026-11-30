using Godot;

/// <summary>
/// 餐桌前景層（蓋在立繪「前面」，所以莉奈會站在桌子後面）。
/// 根節點＝只有桌面那塊的前景圖（kitchen_table_front.png，從 bg_Kitchen_empty 去背出來，位置和背景完全重疊）；
/// 子節點 Food＝桌上的菜。這一層會跟著鏡頭縮放／平移（LivingRoomRuntime.CameraTargets 有加進去），所以放大時桌面、菜都對得上背景。
/// 劇本："food": "1" 前景桌＋菜浮現；"0" 莉奈拍桌→菜彈起、翻落消失（桌面留著，直到換背景）；"2" 只淡掉菜；"3" 整層（桌面前景＋菜）淡出、立繪脫離餐桌。換背景時自動清掉。
/// </summary>
public partial class KitchenFoodFx : TextureRect
{
    TextureRect _food;
    /// <summary>1＝bg_Kitchen（菜已經畫在背景裡，用含菜的桌面前景）；2＝bg_Kitchen_empty（空桌，菜另外疊）。</summary>
    public int Kind { get; private set; }

    /// <summary>
    /// 依目前背景自動管理桌面前景：bg_Kitchen／bg_Kitchen_empty 會把桌面蓋在立繪前面（莉奈就坐在桌子對面），換成別的背景就淡掉。
    /// above＝立繪層（桌面插在它的正上方）。回傳目前的桌面層（沒有則 null）。LivingRoom 與序章（MainMenuRuntime）共用。
    /// </summary>
    public static KitchenFoodFx Sync(Control panel, Control above, string bgName, System.Action applyCamera)
    {
        string n = (bgName ?? "").Split(',')[0].Trim();
        int kind = n == "bg_Kitchen" ? 1 : n == "bg_Kitchen_empty" ? 2 : 0;
        var ex = panel.GetNodeOrNull<KitchenFoodFx>("KitchenFoodFx");
        if (ex != null && ex.Kind == kind) return ex;
        if (ex != null) { ex.Name = "KitchenFoodFx_old"; ex.FadeOutAndFree(0.35f); }
        if (kind == 0 || above == null || !GodotObject.IsInstanceValid(above)) return null;
        var ff = new KitchenFoodFx(kind);
        panel.AddChild(ff);
        panel.MoveChild(ff, above.GetIndex() + 1);
        ff.Modulate = new Color(1, 1, 1, 0);
        ff.CreateTween().TweenProperty(ff, "modulate:a", 1.0f, 0.5f);
        applyCamera?.Invoke();
        return ff;
    }

    /// <summary>劇本播完：把桌面前景直接清掉。</summary>
    public static void Clear(Control panel)
    {
        var ex = panel?.GetNodeOrNull<KitchenFoodFx>("KitchenFoodFx");
        if (ex != null) { ex.Name = "KitchenFoodFx_old"; ex.QueueFree(); }
    }

    public KitchenFoodFx(int kind = 2)
    {
        Kind = kind;
        Name = "KitchenFoodFx";
        Texture = ResourceLoader.Load<Texture2D>(kind == 1
            ? "res://Resources/Backgrounds/kitchen_table_front_full.png"
            : "res://Resources/Backgrounds/kitchen_table_front.png");
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);

        // 空桌版（bg_Kitchen_empty）：桌面前景不再蓋住立繪（以前會把莉奈的後髮／身體在桌緣切齊）；
        // 只剩菜在立繪前面，頭髮就落在菜的後面、不會被裁切。想恢復桌緣裁切就把 CropAtTableEdge 改成 true。
        const bool CropAtTableEdge = true;
        if (kind == 2 && !CropAtTableEdge) SelfModulate = new Color(1, 1, 1, 0);

        _food = new TextureRect
        {
            Name = "Food",
            Texture = ResourceLoader.Load<Texture2D>("res://Resources/Backgrounds/kitchen_food.png"),
            ExpandMode = ExpandModeEnum.IgnoreSize,
            StretchMode = StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, 0),
        };
        _food.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_food);
    }

    public override void _Ready() { _food.PivotOffset = Size * new Vector2(0.5f, 0.78f); }

    // 每幀確認：桌面＋菜一定在立繪層（莉奈）的正上方。別的流程把立繪層搬到上面時，菜才不會被莉奈的頭髮／身體蓋住
    public override void _Process(double delta)
    {
        var par = GetParent();
        if (par == null) return;
        Node above = par.GetNodeOrNull("PortraitFloatRoot") ?? par.GetNodeOrNull("CharRoot");
        if (above == null || !GodotObject.IsInstanceValid(above)) return;
        int want = above.GetIndex() + 1;
        if (GetIndex() < want) par.MoveChild(this, above.GetIndex());   // 自己在下面：移走後立繪層會往前補一格，所以放在它原本的位置就剛好在上方
    }

    public void Appear(float sec = 0.9f)
    {
        var tw = CreateTween().SetParallel(true);
        _food.Position = new Vector2(0, 14);
        tw.TweenProperty(_food, "modulate:a", 1.0f, sec);
        tw.TweenProperty(_food, "position:y", 0.0f, sec).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    /// <summary>只淡掉桌上的菜（桌面前景留著）。</summary>
    public void FadeFood(float sec = 0.8f)
    {
        if (_food != null && GodotObject.IsInstanceValid(_food)) CreateTween().TweenProperty(_food, "modulate:a", 0.0f, sec);
    }

    public void FadeOutAndFree(float sec = 0.8f)
    {
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 0.0f, sec);
        tw.TweenCallback(Callable.From(QueueFree));
    }

    /// <summary>拍桌：整桌菜被震得輕輕彈起、微歪，落下時抖一下，接著淡掉。幅度刻意很小，菜不會飛出桌面範圍；桌面前景留著（站在後面的莉奈不會突然跑到桌子前面）。</summary>
    public void SlamAndFree()
    {
        _food.PivotOffset = Size * new Vector2(0.5f, 0.78f);
        float h = Size.Y > 0 ? Size.Y : 1080f;
        var tw = CreateTween();
        tw.TweenProperty(_food, "position:y", -h * 0.012f, 0.07f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenProperty(_food, "rotation", Mathf.DegToRad(-0.4f), 0.07f);
        tw.TweenProperty(_food, "position:y", 0.0f, 0.09f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(_food, "rotation", Mathf.DegToRad(0.3f), 0.09f);
        tw.TweenProperty(_food, "position:x", -h * 0.003f, 0.04f);
        tw.TweenProperty(_food, "position:x", h * 0.003f, 0.05f);
        tw.TweenProperty(_food, "position:x", 0.0f, 0.04f);
        tw.TweenInterval(0.05f);
        tw.TweenProperty(_food, "modulate:a", 0.0f, 0.3f).SetTrans(Tween.TransitionType.Sine);
        tw.Parallel().TweenProperty(_food, "scale", new Vector2(0.97f, 0.97f), 0.3f);
        tw.Parallel().TweenProperty(_food, "position:y", h * 0.012f, 0.3f);
        tw.TweenCallback(Callable.From(_food.QueueFree));
    }
}
