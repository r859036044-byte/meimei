using Godot;

/// <summary>
/// 浴室泡澡的程式環境效果（不用圖片）：霧氣＋水面波紋＋蓋在背景上（沒有人影；整個畫面是煙霧繚繞的第一人稱視野）。
/// 劇本用法："steam": "1" 開始（淡入）、"steam": "0" 淡出；換背景時會自動清掉。
/// </summary>
public partial class BathSteamFx : Control
{
    const string WaterShader = @"
shader_type canvas_item;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7))) * 43758.5453); }
void fragment(){
    vec2 uv = UV;
    float t = TIME;
    float surf = 0.72 + 0.004*sin(uv.x*24.0 + t*1.3) + 0.003*sin(uv.x*51.0 - t*1.9);
    vec4 c = vec4(0.0);   // 水面以上完全透明（不再有人影；視野的霧氣由另一層負責）
    if (uv.y > surf) {
        float depth = (uv.y - surf) / (1.0 - surf);
        vec3 wc = mix(vec3(0.62,0.80,0.88), vec3(0.30,0.50,0.62), depth);
        float rip = sin(uv.y*110.0 + sin(uv.x*14.0 + t)*2.5 - t*1.4);
        wc += 0.07*smoothstep(0.6, 1.0, rip);
        float wa = 0.34 + 0.34*depth;
        c = vec4(mix(c.rgb, wc, wa), clamp(c.a*(1.0-wa*0.6) + wa, 0.0, 1.0));
    }
    float line = smoothstep(0.006, 0.0, abs(uv.y - surf));
    c.rgb = mix(c.rgb, vec3(1.0), line*0.55);
    c.a = max(c.a, line*0.55);
    COLOR = c;
}";

    const string SteamShader = @"
shader_type canvas_item;
uniform float density = 0.78;
float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7))) * 43758.5453); }
float noise(vec2 p){
    vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f);
    return mix(mix(hash(i), hash(i+vec2(1,0)), f.x), mix(hash(i+vec2(0,1)), hash(i+vec2(1,1)), f.x), f.y);
}
float fbm(vec2 p){ float v=0.0, a=0.5; for(int i=0;i<5;i++){ v += a*noise(p); p = p*2.03 + vec2(1.7,9.2); a *= 0.5; } return v; }
void fragment(){
    vec2 uv = UV; float t = TIME;
    vec2 p = vec2(uv.x*5.3, uv.y*3.0);
    vec2 q = p + vec2(sin(t*0.12)*0.4, t*0.20);          // 霧慢慢往上飄
    float n = fbm(q + fbm(q*0.8 + vec2(t*0.05, 0.0))*1.2);
    float m = smoothstep(0.32, 0.85, n);
    float edge = smoothstep(0.15, 0.75, distance(uv, vec2(0.5)));   // 四周起霧（鏡頭被水氣蒙住）
    float a = m*density*(0.55 + 0.45*(1.0 - uv.y)) + edge*0.38 + 0.16;   // 四周霧更濃＝濕熱浴室裡的第一人稱視野
    COLOR = vec4(0.95, 0.97, 0.99, clamp(a, 0.0, 0.88));
}";

    public BathSteamFx()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Modulate = new Color(1, 1, 1, 0);
        // 水面層已移除：只留煙霧繚繞的白霧濾鏡，下面不要有水的感覺（WaterShader 保留在檔案內但不再使用）
        AddChild(MakeLayer(SteamShader));
    }

    static ColorRect MakeLayer(string code)
    {
        var sh = new Shader { Code = code };
        var r = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Color = Colors.White, Material = new ShaderMaterial { Shader = sh } };
        r.SetAnchorsPreset(LayoutPreset.FullRect);
        return r;
    }

    public void FadeIn(float sec = 1.6f)
    {
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 1.0f, sec);
    }

    public void FadeOutAndFree(float sec = 1.0f)
    {
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 0.0f, sec);
        tw.TweenCallback(Callable.From(QueueFree));
    }
}
