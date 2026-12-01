# 名稱對照表（僅供開發參考，匯出時自動排除）

> **注意**：本檔案已在 `export_presets.cfg` 的所有匯出預設（`Demo`、`AllAges`）的 `exclude_filter` 中排除（同時符合 `*.md` 與 `_RENAME_MAPPING.md`），不會被打包進輸出遊戲檔。

---

## 一、C# 程式碼開關、方法與變數

| 修改前 | 修改後 | 說明 |
| --- | --- | --- |
| `R18ContentEnabled` | `ModeBEnabled` | 主開關屬性（`PlayerDataManager`） |
| `SetR18` | `SetModeB` | 切換開關方法 |
| `OnR18Toggled` | `OnModeBToggled` | 開關切換事件 |
| `_onR18Toggled` | `_onModeBToggled` | 內部回呼欄位 |
| `ToggleR18` | `ToggleModeB` | 開發者面板切換方法 |
| `RefreshR18Display` | `RefreshModeBDisplay` | 刷新顯示狀態 |
| `_r18StatusLabel` | `_modeBStatusLabel` | 狀態文字標籤 |
| `_r18ToggleBtn` | `_modeBToggleBtn` | 切換按鈕 |
| `GoR18` | `GoModeB` | 分支開始方法（`BranchStart`） |
| `UnlockR18Branch` | `UnlockModeBBranch` | 解鎖分支方法 |
| `BuildR18Picker` | `BuildModeBPicker` | 分支選擇器 UI |
| `BratR18` | `BratModeB` | 對話清單欄位 |
| `R18Kinds` | `ModeBKinds` | 分支類型常數 |
| `R18HemStretchPx` | `ModeBHemStretchPx` | 衣角拉伸參數 |
| `gotoIfR18` | `gotoIfModeB` | 條件跳轉欄位 |
| `r18Only` | `modeBOnly` | 僅 Mode B 執行欄位 |
| `isR18` | `isModeB` | 區域變數 |
| `toR18` | `toModeB` | 區域變數 / 參數 |
| `savedR18` | `savedModeB` | 設定讀取暫存變數 |
| `hasR18` | `hasModeB` | 區域變數 |
| `WantR18` | `WantModeB` | 屬性 |
| `_loadedR18` | `_loadedModeB` | 載入狀態欄位 |
| `_r18Data` | `_modeBData` | 資料快取欄位 |

---

## 二、設定檔與對話 JSON Key

| 檔案 / 位置 | 修改前 | 修改後 |
| --- | --- | --- |
| `settings.cfg`（`SettingsManager.cs`） | `"r18"` | `"mode_b"` |
| 對話 JSON（`branchStart` 值） | `"r18"` | `"modeB"` |
| 對話 JSON（欄位名） | `"r18Only"` | `"modeBOnly"` |
| 對話 JSON（欄位名） | `"gotoIfR18"` | `"gotoIfModeB"` |

---

## 三、圖片檔案與 `.import` 路徑

| 修改前 | 修改後 |
| --- | --- |
| `Resources/Character/Linai3(18+).png` | `Resources/Character/linai_v3.png` |
| `Resources/Character/Linai4(18+).png` | `Resources/Character/linai_v4.png` |
| `Resources/Character/linai butt.png` | `Resources/Character/linai_b.png` |
| `Resources/MG/mg_jiji.png` | `Resources/MG/mg_a01.png` |
| `Resources/MG/mg_jiji_stroke.png` | `Resources/MG/mg_a01_s.png` |
| `Resources/Sprites/xiaoxuekai.png` | `Resources/Sprites/asset_k1.png` |
| `Resources/Sprites/xiaoxuekai2.png` | `Resources/Sprites/asset_k2.png` |
| `Resources/Sprites/xiaoxuekaidi.png` | `Resources/Sprites/asset_kd.png` |
| `Resources/Sprites/xiaoxuekaishang.png` | `Resources/Sprites/asset_ks.png` |
| `Resources/Sprites/小穴_M.png` | `Resources/Sprites/asset_km.png` |
| `Resources/Sprites/小穴.png` | `Resources/Sprites/asset_k0.png` |
| `Resources/Sprites/小穴水.png` | `Resources/Sprites/asset_kw.png` |
| `Resources/Sprites/雞雞.png` | `Resources/Sprites/asset_p1.png` |
| `Resources/Sprites/jiji.png` | `Resources/Sprites/asset_p0.png` |
| `Resources/Sprites/雞雞圖標.png` | `Resources/Sprites/asset_p_icon.png` |
| `Resources/Sprites/DL/xiaoxuekai.png` | `Resources/Sprites/DL/asset_k1.png` |
| `Resources/Sprites/DL/xiaoxuekai2.png` | `Resources/Sprites/DL/asset_k2.png` |
| `Resources/Sprites/DL/xiaoxuekaidi.png` | `Resources/Sprites/DL/asset_kd.png` |
| `Resources/Sprites/DL/xiaoxuekaishang.png` | `Resources/Sprites/DL/asset_ks.png` |
| `Resources/Sprites/DL/小穴_M.png` | `Resources/Sprites/DL/asset_km.png` |
| `Resources/Sprites/DL/雞雞.png` | `Resources/Sprites/DL/asset_p1.png` |
| `Resources/UI/H狀態欄.png` | `Resources/UI/status_bar_b.png` |
