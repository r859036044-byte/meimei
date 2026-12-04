using Godot;

/// <summary>TrainingRoomRuntime — 開發測試用（從外部用 godot_exec 呼叫，重現「M 腿＋內褲撥開＋插入」的姿勢）。玩家不會用到。</summary>
public partial class TrainingRoomRuntime
{
    [Export] public float DebugHoldSpeedFrac = 0f;   // 開發測試：>0 時固定抽插速度（佔最高速的比例）

    /// <summary>打開 M 腿（沒開才開）。</summary>
    public void DebugMLegOpen()
    {
        if (!_mLegOpen && !_mLegTransitioning) TaskLogger.Run(ToggleMLegModeAsync(), "TrainingRoom.DebugMLegOpen");
    }

    /// <summary>勃起、內褲撥到最大。之後用 OnJijiHotspotDown() 依序呼叫（叫出 → 靠近 → 插入）。</summary>
    public void DebugPrepInsert()
    {
        _erectOn = true;
        _pantyGone = false;
        _mpT = MPantyAsideMaxPx; _mpA = _mpT;
    }

    public string DebugState() => $"mleg={_mLegOpen} trans={_mLegTransitioning} phase={_jijiPhase} stage={_jijiStage} aside={_mpA:F0}/{MPantyAsideMaxPx:F0} anim={_jijiAnimating}";
}
