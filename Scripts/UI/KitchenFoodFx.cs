using Godot;

/// <summary>
/// 餐桌上的食物層（蓋在 bg_Kitchen_empty 上）。
/// 劇本："food": "1" 食物浮現；"food": "0" 莉奈拍桌→食物彈起、翻落消失；"food": "2" 安靜淡出。換背景時自動清掉。
/// </summary>
public partial class KitchenFoodFx : TextureRect
{
    public KitchenFoodFx()
    {
        Name = "KitchenFoodFx";
        Texture = ResourceLoader.Load<Texture2D>("res://Resources/Backgrounds/kitchen_food.png");
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.Scale;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Modulate = new Color(1, 1, 1, 0);
    }

    public override void _Ready() { PivotOffset = Size * new Vector2(0.5f, 0.78f); }

    public void Appear(float sec = 0.9f)
    {
        var tw = CreateTween().SetParallel(true);
        Position = new Vector2(0, 14);
        tw.TweenProperty(this, "modulate:a", 1.0f, sec);
        tw.TweenProperty(this, "position:y", 0.0f, sec).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    public void FadeOutAndFree(float sec = 0.8f)
    {
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 0.0f, sec);
        tw.TweenCallback(Callable.From(QueueFree));
    }

    /// <summary>拍桌：整桌菜被震得彈起、歪斜，落下時抖一下，接著淡掉。</summary>
    public void SlamAndFree()
    {
        PivotOffset = Size * new Vector2(0.5f, 0.78f);
        float h = Size.Y > 0 ? Size.Y : 1080f;
        var tw = CreateTween();
        // 被拍的瞬間：往上彈
        tw.TweenProperty(this, "position:y", -h * 0.035f, 0.08f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.Parallel().TweenProperty(this, "rotation", Mathf.DegToRad(-1.2f), 0.08f);
        // 落下、餘震
        tw.TweenProperty(this, "position:y", 0.0f, 0.10f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Parallel().TweenProperty(this, "rotation", Mathf.DegToRad(0.8f), 0.10f);
        tw.TweenProperty(this, "position:x", -h * 0.006f, 0.04f);
        tw.TweenProperty(this, "position:x", h * 0.006f, 0.05f);
        tw.TweenProperty(this, "position:x", 0.0f, 0.04f);
        tw.TweenInterval(0.25f);
        // 菜消失：下沉、縮小、淡出
        tw.TweenProperty(this, "modulate:a", 0.0f, 0.7f).SetTrans(Tween.TransitionType.Sine);
        tw.Parallel().TweenProperty(this, "scale", new Vector2(0.96f, 0.96f), 0.7f);
        tw.Parallel().TweenProperty(this, "position:y", h * 0.02f, 0.7f);
        tw.TweenCallback(Callable.From(QueueFree));
    }
}
