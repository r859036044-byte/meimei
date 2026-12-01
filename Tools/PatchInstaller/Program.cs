using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PatchInstaller;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

sealed class MainForm : Form
{
    readonly TextBox _pathBox;
    readonly Button _browseBtn;
    readonly Button _installBtn;
    readonly ProgressBar _progress;
    readonly Label _statusLabel;
    string? _resolvedGameDir;

    readonly string _patchRoot = AppContext.BaseDirectory;

    public MainForm()
    {
        Text = "莉奈 完整版補丁安裝程式";
        ClientSize = new Size(560, 260);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft JhengHei UI", 9.5f);

        var title = new Label
        {
            Text = "請選擇遊戲資料夾（選外層或內層資料夾皆可自動定位）",
            Location = new Point(20, 18),
            Size = new Size(520, 24),
            Font = new Font("Microsoft JhengHei UI", 10.5f, FontStyle.Bold)
        };

        var hint = new Label
        {
            Text = "提示：在 Steam 對遊戲按右鍵 → 管理 → 瀏覽本機檔案，即可看到遊戲資料夾位置。",
            Location = new Point(20, 46),
            Size = new Size(520, 22),
            ForeColor = Color.DimGray
        };

        _pathBox = new TextBox
        {
            Location = new Point(20, 78),
            Size = new Size(415, 28),
            ReadOnly = true,
            BackColor = Color.White
        };

        _browseBtn = new Button
        {
            Text = "瀏覽資料夾…",
            Location = new Point(445, 76),
            Size = new Size(95, 30)
        };
        _browseBtn.Click += (_, _) => BrowseFolder();

        _statusLabel = new Label
        {
            Text = "尚未選擇遊戲資料夾。",
            Location = new Point(20, 118),
            Size = new Size(520, 42),
            ForeColor = Color.DarkSlateGray
        };

        _progress = new ProgressBar
        {
            Location = new Point(20, 166),
            Size = new Size(520, 22),
            Style = ProgressBarStyle.Continuous
        };

        _installBtn = new Button
        {
            Text = "開始安裝補丁",
            Location = new Point(195, 204),
            Size = new Size(170, 38),
            Enabled = false,
            Font = new Font("Microsoft JhengHei UI", 10.5f, FontStyle.Bold)
        };
        _installBtn.Click += async (_, _) => await RunInstallAsync();

        Controls.AddRange(new Control[] { title, hint, _pathBox, _browseBtn, _statusLabel, _progress, _installBtn });

        TryAutoDetectSteam();
    }

    void TryAutoDetectSteam()
    {
        var candidates = new[]
        {
            @"C:\Program Files (x86)\Steam\steamapps\common",
            @"C:\Program Files\Steam\steamapps\common",
            @"D:\SteamLibrary\steamapps\common",
            @"E:\SteamLibrary\steamapps\common",
        };
        foreach (var root in candidates)
        {
            if (!Directory.Exists(root)) continue;
            var found = FindGameRoot(root);
            if (found != null)
            {
                SetSelectedDir(found, autoDetected: true);
                return;
            }
        }
    }

    void BrowseFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "請選擇遊戲資料夾（可選外層 Steam 資料夾或遊戲內層子資料夾）",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var found = FindGameRoot(dlg.SelectedPath);
        if (found == null)
        {
            _resolvedGameDir = null;
            _pathBox.Text = dlg.SelectedPath;
            _statusLabel.ForeColor = Color.Firebrick;
            _statusLabel.Text = "在選擇的資料夾及其上下層找不到 meimei.exe / meimei.pck，請重新選擇遊戲目錄。";
            _installBtn.Enabled = false;
            return;
        }
        SetSelectedDir(found, autoDetected: false);
    }

    void SetSelectedDir(string dir, bool autoDetected)
    {
        // Prevent patching the patch folder itself
        if (string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetFullPath(_patchRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            _resolvedGameDir = null;
            _statusLabel.ForeColor = Color.Firebrick;
            _statusLabel.Text = "不能選擇補丁資料夾本身，請選擇遊戲主程式資料夾！";
            _installBtn.Enabled = false;
            return;
        }
        _resolvedGameDir = dir;
        _pathBox.Text = dir;
        _statusLabel.ForeColor = Color.DarkGreen;
        _statusLabel.Text = (autoDetected ? "已自動偵測到遊戲目錄：" : "已定位到遊戲目錄：") + "\n" + dir;
        _installBtn.Enabled = true;
    }

    static bool IsGameRoot(string dir)
    {
        return File.Exists(Path.Combine(dir, "meimei.exe"))
            || (File.Exists(Path.Combine(dir, "meimei.pck")) && Directory.Exists(Path.Combine(dir, "data_meimei_windows_x86_64")));
    }

    string? FindGameRoot(string startDir)
    {
        if (string.IsNullOrWhiteSpace(startDir) || !Directory.Exists(startDir)) return null;
        string patchFull = Path.GetFullPath(_patchRoot).TrimEnd('\\');

        // 1. Check selected folder itself
        if (IsGameRoot(startDir) && !string.Equals(Path.GetFullPath(startDir).TrimEnd('\\'), patchFull, StringComparison.OrdinalIgnoreCase))
            return startDir;

        // 2. Walk UP up to 3 parent levels (user selected an inner folder like data_meimei_windows_x86_64)
        var cur = Directory.GetParent(startDir);
        for (int i = 0; i < 3 && cur != null; i++, cur = cur.Parent)
        {
            if (IsGameRoot(cur.FullName) && !string.Equals(Path.GetFullPath(cur.FullName).TrimEnd('\\'), patchFull, StringComparison.OrdinalIgnoreCase))
                return cur.FullName;
        }

        // 3. Walk DOWN up to 3 levels (user selected an outer folder like steamapps\common or Desktop)
        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((startDir, 0));
        while (queue.Count > 0)
        {
            var (dir, depth) = queue.Dequeue();
            if (depth >= 3) continue;
            IEnumerable<string> subs;
            try { subs = Directory.EnumerateDirectories(dir); }
            catch { continue; }

            foreach (var sub in subs)
            {
                if (string.Equals(Path.GetFullPath(sub).TrimEnd('\\'), patchFull, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (IsGameRoot(sub))
                    return sub;
                queue.Enqueue((sub, depth + 1));
            }
        }
        return null;
    }

    async Task RunInstallAsync()
    {
        if (_resolvedGameDir == null) return;

        // Check if meimei.exe is running
        if (Process.GetProcessesByName("meimei").Length > 0)
        {
            MessageBox.Show(this, "偵測到遊戲（meimei.exe）正在執行中，請先關閉遊戲再安裝補丁。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string srcPck = Path.Combine(_patchRoot, "meimei.pck");
        string srcDll = Path.Combine(_patchRoot, "data_meimei_windows_x86_64", "meimei.dll");
        if (!File.Exists(srcPck) || !File.Exists(srcDll))
        {
            MessageBox.Show(this, "找不到補丁檔案（meimei.pck 或 data_meimei_windows_x86_64\\meimei.dll）。\n請確認已完整解壓縮補丁包且未移動本程式位置。", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _browseBtn.Enabled = false;
        _installBtn.Enabled = false;
        _progress.Value = 0;
        _statusLabel.ForeColor = Color.DarkBlue;
        _statusLabel.Text = "正在安裝補丁，請稍候…";

        try
        {
            string dstPck = Path.Combine(_resolvedGameDir, "meimei.pck");
            string dstDllDir = Path.Combine(_resolvedGameDir, "data_meimei_windows_x86_64");
            string dstDll = Path.Combine(dstDllDir, "meimei.dll");
            Directory.CreateDirectory(dstDllDir);

            long totalBytes = new FileInfo(srcPck).Length + new FileInfo(srcDll).Length;
            long copiedBytes = 0;

            await Task.Run(() =>
            {
                CopyWithProgress(srcDll, dstDll, totalBytes, ref copiedBytes);
                CopyWithProgress(srcPck, dstPck, totalBytes, ref copiedBytes);
            });

            _progress.Value = 100;
            _statusLabel.ForeColor = Color.DarkGreen;
            _statusLabel.Text = "補丁安裝完成！現在可以啟動遊戲遊玩完整版。";
            MessageBox.Show(this, "補丁安裝完成！\n現在可以直接啟動遊戲遊玩完整版。", "安裝成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _statusLabel.ForeColor = Color.Firebrick;
            _statusLabel.Text = "安裝失敗：" + ex.Message;
            MessageBox.Show(this, "安裝失敗：" + ex.Message, "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _browseBtn.Enabled = true;
            _installBtn.Enabled = true;
        }
    }

    void CopyWithProgress(string src, string dst, long totalBytes, ref long copiedBytes)
    {
        const int bufSize = 1024 * 1024;
        var buf = new byte[bufSize];
        using var inFs = File.OpenRead(src);
        using var outFs = File.Create(dst);
        int read;
        while ((read = inFs.Read(buf, 0, buf.Length)) > 0)
        {
            outFs.Write(buf, 0, read);
            copiedBytes += read;
            int pct = (int)Math.Min(100, copiedBytes * 100 / Math.Max(1, totalBytes));
            BeginInvoke(() => _progress.Value = pct);
        }
    }
}
