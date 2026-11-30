using Godot;

public partial class TrainingRoomRuntime
{
    public void RefreshLocalizedRoomUI()
    {
        RefreshLocalizedBubble(_bubbleGirl, _bubbleGirlLbl, false);
        RefreshLocalizedBubble(_bubblePlayer, _bubblePlayerLbl, true);
        RefreshLocalizedTutorialDone();
    }

    void RefreshLocalizedBubble(Control bubble, Label label, bool player)
    {
        if (!IsInstanceValid(bubble) || !IsInstanceValid(label) || !label.HasMeta("i18n_source")) return;
        string source = (string)label.GetMeta("i18n_source");
        string translated = I18n.TLine(source);
        label.Text = translated.Replace("\uFE0F", "").Replace("♥", "❤").Replace("♡", "❤").Replace("💗", "❤").Replace("❤", "❤\uFE0F");
        FitLocalizedBubble(bubble, label, player);
        bubble.ResetSize();
    }

    void FitLocalizedBubble(Control bubble, Label label, bool player)
    {
        float k = BubbleK(player);
        int fontSize = label.GetThemeFontSize("font_size");
        float width = label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, fontSize).X;
        float maxW = 500f * k;
        if (width > maxW)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.CustomMinimumSize = new Vector2(maxW, 0);
        }
        else
        {
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.CustomMinimumSize = Vector2.Zero;
        }
    }

    void RefreshLocalizedTutorialDone()
    {
        if (!IsInstanceValid(_tutMsg) || !_tutMsg.HasMeta("i18n_tutorial_done")) return;
        string source = (string)_tutMsg.GetMeta("i18n_tutorial_base");
        _tutMsg.Text = I18n.T(source) + I18n.T("\n\n✔ 做得很好！準備好了就按「下一步」。");
    }
}
