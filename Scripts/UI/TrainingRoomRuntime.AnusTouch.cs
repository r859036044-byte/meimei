using Godot;

/// <summary>
/// 肛門的「手摸」互動：選了左下角的手（左手／右手）後，雞雞還沒出現時點肛門 → 出現一隻手在肛門口蹭，再點一次（或右鍵點肛門）取消。
/// 沒選手（箭頭）時點肛門仍然是原本的「插入」流程；選 👅 時是舔（Tongue.cs）。
/// 效果：肛門濕潤度上升（PlayAnus.cs）、尻部舒服度上升。台詞目前都是占位字，之後再想。
/// </summary>
public partial class TrainingRoomRuntime
{
    [ExportGroup("肛門手摸")]
    [Export] public float AnusTouchMoveY = 5f;      // 手蹭的上下幅度（畫布 px）
    [Export] public float AnusTouchMoveX = 2.5f;    // 手蹭的左右幅度（畫布 px）
    [Export] public float AnusTouchHandDownPx = 8f; // 手再往下多少 px（場景 px）
    [Export] public float AnusTouchComfortRate = 1.5f;   // 摸肛門：尻部舒服度每秒增加
    [Export] public float AnusWetGainHand = 4f;     // 摸肛門：肛門濕潤度每秒增加
    [Export] public string[] MaleAnusTouchLines = { "（摸肛門1）", "（摸肛門2）", "（摸肛門3）" };     // 占位，之後再想：手摸肛門開始時男主說
    [Export] public string[] AnusTouchGirlLines = { "（肛門被摸1）", "（肛門被摸2）", "（肛門被摸3）" };   // 占位，之後再想：手摸肛門開始時莉奈說
    [Export] public string[] AnusLickGirlLines  = { "（肛門被舔1）", "（肛門被舔2）", "（肛門被舔3）" };   // 占位，之後再想：舌頭舔肛門開始時莉奈說

    bool _aTouchRunning, _aSlotLeft;
    TextureRect _aTouchHand;

    void ToggleATouch()
    {
        if (_aTouchRunning) CancelATouch(); else StartATouch();
    }

    void StartATouch()
    {
        if (_aTouchRunning || !_mLegOpen || _jijiPhase != 0) return;
        var tex = ResourceHelper.LoadTexAny("Sprites/游標");
        if (tex == null) return;
        if (_lickOn && _lickTarget == "A") StopLick();
        if (_bTouchRunning) CancelBTouch();
        _aSlotLeft = _handMode == HandMode.Right;   // 跟摸 B 一樣：左下角「左手」鈕＝右手那隻
        if (_touchHandLayer == null)
        {
            _touchHandLayer = new Control { Name = "TouchHandLayer", MouseFilter = Control.MouseFilterEnum.Ignore };
            _touchHandLayer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _canvas.AddChild(_touchHandLayer);
        }
        float sz = BTouchCursorSize;
        var hand = new TextureRect
        {
            Name = "TouchHand_A", Texture = tex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new Vector2(sz, sz * tex.GetHeight() / Mathf.Max(1f, tex.GetWidth())),
            FlipH = _aSlotLeft,
        };
        Vector2 ratio = _aSlotLeft ? new Vector2(1f - RoomCursorTipRatio.X, RoomCursorTipRatio.Y) : RoomCursorTipRatio;
        hand.PivotOffset = hand.Size * ratio;
        _touchHandLayer.AddChild(hand);
        _aTouchHand = hand;
        _aTouchRunning = true;
        PlayerDataManagerTouch();
        SayMaleEv(MaleAnusTouchLines);
        BratSay(AnusTouchGirlLines, allowReply: false);
        TaskLogger.Run(AnimateATouch(hand, ratio), "TrainingRoom.AnimateATouch");
    }

    void CancelATouch()
    {
        _aTouchRunning = false;
        if (_aTouchHand != null && IsInstanceValid(_aTouchHand)) _aTouchHand.QueueFree();
        _aTouchHand = null;
    }

    async System.Threading.Tasks.Task AnimateATouch(TextureRect hand, Vector2 ratio)
    {
        float t = 0f;
        while (_aTouchRunning && IsInstanceValid(hand))
        {
            float dt = (float)GetProcessDeltaTime();
            if (dt <= 0f) dt = 1f / 60f;
            bool holding = Input.IsMouseButtonPressed(MouseButton.Left);
            float speedMult = holding ? (Mathf.Sin(t) > 0f ? HandAnimHoldUpMult : HandAnimHoldDownMult) : 1f;
            t += dt * HandAnimSpeed * speedMult * TouchLevelMult;
            if (!AnusCenterScreen(out Vector2 c)) c = hand.GlobalPosition + hand.Size * ratio;
            float s = CharScreenScale();
            Vector2 tip = c + new Vector2(Mathf.Sin(t * 0.5f) * AnusTouchMoveX * 0.5f * s, (Mathf.Sin(t) * AnusTouchMoveY) * s + AnusTouchHandDownPx);
            hand.GlobalPosition = tip - hand.Size * ratio + new Vector2(_aSlotLeft ? 2f : 0f, 0f);
            hand.RotationDegrees = Mathf.Sin(t) * 4f * (_aSlotLeft ? -1f : 1f);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
