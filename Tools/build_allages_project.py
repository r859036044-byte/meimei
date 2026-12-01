#!/usr/bin/env python3
"""全年齡版打包：複製專案 → 排除 R18 Spine、開發外掛、備份與未使用 CG → 把全年齡用不到的圖換成替身
→ 剔除對話 JSON 裡的 Mode B 節點 → 在「複本」裡把 ModeBEnabled 鎖死為 false。
原專案完全不動。用法（在專案根目錄）：
    python Tools/build_allages_project.py [輸出資料夾]
預設輸出到專案旁邊的 <專案名>_allages_build。
"""
import os, shutil, sys, fnmatch, json, re

SRC = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DST = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else SRC.rstrip("\\/") + "_allages_build"
STUBS = os.path.join(SRC, "_AllAgesStubs")

SKIP_TOP = {".git", ".godot", "_AllAgesStubs", "Backups", "ArtDrafts", "Marketing", "_參考圖", "_exports"}
SKIP_TOP_GLOB = ["_backup*", "backup_*"]
SKIP_SPINE_GLOB = ["linai", "linai_newhair", "linai_backup*", "linai_newhair_backup*", "linai_allages_backup*", "trueend_backup*"]
SKIP_TR_VOICE = {"climax", "insert", "moan", "moan_breath", "pain", "thrust", "touch_body", "touch_breast", "touch_mouth", "touch_pussy", "wet"}
SKIP_FILES_GLOB = [
    "Resources/CG/linai shower*",
    "Resources/CG/random_title_image/random title image (1)*",
    "Resources/CG/random_title_image/random title image (3)*",
    "Resources/CG/random_title_image/random title image (4)*",
    "Resources/CG/random_title_image/random title image (5)*",
    "Resources/CG/random_title_image/random title image (6)*",
    "Resources/CG/random_title_image/random title image (7)*",
    "Resources/CG/random_title_image/random title image (8)*",
    "Resources/CG/random_title_image/random title image (9)*",
    "Resources/Character/Linai3(12+)*",
    "Resources/Character/Linai4(12+)*",
    "Resources/Character/linai_v3*",
    "Resources/Character/linai_v4*",
    "Resources/Character/linai_b*",
    "Resources/Sprites/asset_p0*",
    "Resources/Sprites/_0000s_*",
    "Resources/Sprites/0000s*",
    "Resources/Sprites/奶頭1*",
    "Resources/Sprites/奶頭2*",
    "Resources/Sprites/精液*",
    "Resources/Sprites/肛門*",
    "Resources/Sprites/高潮水*",
    "Resources/Sprites/胸1*",
    "Resources/Sprites/胸2*",
    "Resources/Sprites/手銬*",
    "Resources/Sprites/內褲*",
    "Resources/Sprites/男人肚子*",
    "Resources/Sprites/_尾巴2*",
    "Resources/Sprites/ears*",
    "Resources/Sprites/Shanon_Idle*",
    "Resources/Sprites/Slime_Idle*",
    "Resources/Sprites/skeleton*",
    "Resources/Sprites/_辮子*",
    "Resources/Sprites/biaoti*",
    "Resources/Sprites/youbiao*",
    "Resources/Spine/妹妹立繪*",
    "Resources/Spine/DO_NOT_OVERWRITE.txt",
    "Resources/Backgrounds/調教房*",
    "Resources/Backgrounds/tiaojiaofang2*",
    "Resources/Audio/Voice/TR/ambient/deep_climax_breath*",
    "Resources/Audio/Voice/TR/ambient/loli_aegi*",
    "Resources/Audio/Voice/TR/normal/breast_touch*",
    "Resources/Audio/Voice/TR/normal/moan_breath*",
    "Resources/Audio/Voice/TR/talk/kimochii*",
    "Resources/Audio/Voice/TR/talk_brat/brat_kimochi*",
    "Resources/Audio/Voice/TR/talk_sweet/sweet_ecchi*",
    "Resources/Audio/Voice/TR/talk_sweet/sweet_kimochi*",
    "Resources/Audio/Voice/TR/talk_sweet/sweet_sukisuki*",
    "Resources/Audio/Voice/TR/touch/breast_*",
    "Resources/Audio/Voice/TR/touch/nipple_*",
    "Resources/Audio/Voice/TR/touch/pussy_*",
    "Resources/Audio/Voice/TR/touch/thrust_*",
    "AI_NOTICE.txt",
    "_RENAME_MAPPING.md",
]
KEEP_DIALOGUES = {
    "Prologue/prologue.json",
    "Prologue/PrologueLast.json",
    "Day2/Day2_Start2.json",
    "Day3/Day3_Start.json",
    "Endings/Day2_Start(bad end).json",
}


def skip(rel):
    rel_posix = rel.replace("\\", "/")
    parts = rel_posix.split("/")
    if parts[0] in SKIP_TOP or any(fnmatch.fnmatch(parts[0], g) for g in SKIP_TOP_GLOB):
        return True
    if any(p in ("_backup", "新建文件夹", "新建文件夾") or p.startswith("新增資料夾") or p.startswith("from-PixAI-") for p in parts):
        return True
    if len(parts) >= 2 and parts[0] == "addons" and parts[1] == "godot_mcp":
        return True
    if any(fnmatch.fnmatch(rel_posix, g) for g in SKIP_FILES_GLOB):
        return True
    if len(parts) >= 3 and parts[0] == "Resources" and parts[1] == "Spine" and any(fnmatch.fnmatch(parts[2], g) for g in SKIP_SPINE_GLOB):
        return True
    if len(parts) >= 5 and parts[:4] == ["Resources", "Audio", "Voice", "TR"] and parts[4] in SKIP_TR_VOICE:
        return True
    if rel_posix.startswith("Resources/Audio/Voice/") and any(k in parts[-1].lower() for k in ("child_", "yamete", "yurushite")):
        return True
    if rel_posix.startswith("Resources/Data/Dialogues/") and rel_posix.endswith(".json"):
        sub = rel_posix[len("Resources/Data/Dialogues/"):]
        if sub not in KEEP_DIALOGUES:
            return True
    return False


def strip_modeb_from_dialogue_json(path):
    """從全年齡複本的對話 JSON 中物理移除 modeBOnly 行與 branchStart='modeB' 區塊。"""
    with open(path, "r", encoding="utf-8") as fh:
        data = json.load(fh)
    lines = data.get("lines")
    if not isinstance(lines, list):
        return 0
    cleaned = []
    skip_depth = 0
    removed = 0
    for item in lines:
        if not isinstance(item, dict):
            if skip_depth == 0:
                cleaned.append(item)
            continue
        bs = item.get("branchStart")
        be = item.get("branchEnd")
        if bs == "modeB" or bs == "r18":
            skip_depth += 1
            removed += 1
            if be:
                skip_depth = max(0, skip_depth - 1)
            continue
        if skip_depth > 0:
            if bs:
                skip_depth += 1
            if be:
                skip_depth = max(0, skip_depth - 1)
            removed += 1
            continue
        if item.get("modeBOnly") or item.get("r18Only"):
            removed += 1
            continue
        # 保留 allAges 內容但移除分支標籤本身
        if bs == "allAges":
            item = dict(item)
            item.pop("branchStart", None)
        if be:
            item = dict(item)
            item.pop("branchEnd", None)
        cleaned.append(item)
    data["lines"] = cleaned
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=2)
    return removed


if os.path.exists(DST):
    shutil.rmtree(DST)

n = 0
for root, dirs, files in os.walk(SRC):
    rel_root = os.path.relpath(root, SRC)
    if rel_root != "." and skip(rel_root):
        dirs[:] = []
        continue
    dirs[:] = [d for d in dirs if not skip(os.path.normpath(os.path.join(rel_root, d)))]
    for f in files:
        rel = os.path.normpath(os.path.join(rel_root, f))
        if skip(rel):
            continue
        out = os.path.join(DST, rel)
        os.makedirs(os.path.dirname(out), exist_ok=True)
        shutil.copy2(os.path.join(root, f), out)
        n += 1

s = 0
for root, _, files in os.walk(STUBS):
    for f in files:
        if f == ".gdignore":
            continue
        rel = os.path.relpath(os.path.join(root, f), STUBS)
        out = os.path.join(DST, rel)
        if not os.path.exists(out):
            print("略過（目的地沒有這個檔）：", rel)
            continue
        shutil.copy2(os.path.join(root, f), out)
        s += 1

# 1. 清理 project.godot 裡的 godot_mcp 外掛啟用項、MCPGameBridge autoload 與 [godot_mcp] 區段
proj_godot = os.path.join(DST, "project.godot")
if os.path.exists(proj_godot):
    txt = open(proj_godot, "r", encoding="utf-8").read()
    txt = txt.replace('"res://addons/godot_mcp/plugin.cfg", ', "")
    txt = txt.replace(', "res://addons/godot_mcp/plugin.cfg"', "")
    txt = txt.replace('"res://addons/godot_mcp/plugin.cfg"', "")
    txt = re.sub(r'^MCPGameBridge=.*\r?\n?', '', txt, flags=re.MULTILINE)
    txt = re.sub(r'^\[godot_mcp\]\r?\n(?:(?!\[).*\r?\n?)*', '', txt, flags=re.MULTILINE)
    open(proj_godot, "w", encoding="utf-8", newline="\n").write(txt)

# 2. 從保留的對話 JSON 中物理移除 Mode B 節點
total_removed = 0
for sub in sorted(KEEP_DIALOGUES):
    jp = os.path.join(DST, "Resources", "Data", "Dialogues", sub.replace("/", os.sep))
    if os.path.exists(jp):
        r = strip_modeb_from_dialogue_json(jp)
        total_removed += r
        if r:
            print(f"已剔除 {r} 個 Mode B 對話節點：{sub}")

# 3. 在複本裡鎖死 ModeBEnabled：永遠 false（原專案不動）
pdm = os.path.join(DST, "Scripts", "Systems", "PlayerDataManager.cs")
PATCHES = [
    ("ModeBEnabled { get; set; } = DemoMode.Enabled;", "ModeBEnabled { get; set; } = false;"),
    ('ModeBEnabled = (bool)_cfg.GetValue("game", "mode_b", DemoMode.Enabled);', "ModeBEnabled = false;"),
    ("ModeBEnabled = enabled;", "ModeBEnabled = false; enabled = false;"),
]
if os.path.exists(pdm):
    with open(pdm, "rb") as fh:
        data = fh.read().decode("utf-8")
    for old, new in PATCHES:
        if old in data:
            data = data.replace(old, new)
        else:
            print("提示：PlayerDataManager.cs 未匹配到：", old)
    with open(pdm, "wb") as fh:
        fh.write(data.encode("utf-8"))

print(f"完成：複製 {n} 檔，替換 {s} 張替身圖，剔除 {total_removed} 個對話節點 → {DST}")
