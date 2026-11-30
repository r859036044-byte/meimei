using Godot;

/// <summary>Keep original source text for voice/history; refresh the visible line when settings change language.</summary>
public partial class NovelReader
{
    string _sourceTextForLanguage = "";
    string _sourceSpeakerForLanguage = "";
    bool _hasLocalizedLine;

    public override void _EnterTree()
        => SettingsManager.OnLanguageChanged += RefreshCurrentLanguage;

    public override void _ExitTree()
        => SettingsManager.OnLanguageChanged -= RefreshCurrentLanguage;

    void DisableContentAutoTranslation()
    {
        if (IsInstanceValid(_content))
            _content.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
    }

    void RememberSourceLine(string speaker, string text)
    {
        _sourceSpeakerForLanguage = speaker ?? "";
        _sourceTextForLanguage = text ?? "";
        _hasLocalizedLine = true;
    }

    void RefreshCurrentLanguage()
    {
        RefreshButtons();
        if (GetParent() is TrainingRoomRuntime room) room.RefreshLocalizedRoomUI();
        if (!_hasLocalizedLine || !IsInstanceValid(_content)) return;
        // A paused typewriter must stop writing characters in the old locale.
        _reveal?.Invoke();
        string translated = I18n.TLine(_sourceTextForLanguage);
        if (_content is RichTextLabel rich)
        {
            rich.Text = translated;
            rich.VisibleCharacters = -1;
        }
        else if (_content is Label label)
        {
            label.Text = translated;
            label.VisibleCharacters = -1;
        }
        _length = translated.Length;
        if (IsInstanceValid(_speakerName)) _speakerName.Text = _sourceSpeakerForLanguage;
        ApplySpeakerStyle(_sourceSpeakerForLanguage);
    }
}
