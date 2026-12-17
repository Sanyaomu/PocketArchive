using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using Microsoft.Win32;
using System.Security.Cryptography;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyProduct("PocketArchive")]
namespace WXX
{
    internal static class Setup
    {
        public const string GameHash = "B328576BADF48C4247D2C841DBCE2C69F768D5E85491D21F72FC36C2D2D3BB01";
        public const string Releases = "https://github.com/Sanyaomu/PocketArchive#readme";
        public static bool English = !CultureInfo.CurrentUICulture.Name.StartsWith("zh");
        public static string Hotkey = "K";
        public static string T(string zh, string en)
        {
            return English ? en : zh;
        }

        public static readonly string Local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PocketArchive");
        public static readonly string Saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "Terraria");
        public static readonly string Backups = Path.Combine(Local, "Backups");
        public static readonly string Settings = Path.Combine(Local, "preferences.txt");
        public static string Hash(string path)
        {
            using (var f = File.OpenRead(path))
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        }

        static string Value(string key, string property)
        {
            try
            {
                return Registry.GetValue(key, property, null) as string;
            }
            catch
            {
                return null;
            }
        }

        public static IEnumerable<string> Libraries(string root)
        {
            if (string.IsNullOrWhiteSpace(root))
                yield break;
            yield return root;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(Path.Combine(root, "steamapps", "libraryfolders.vdf"));
            }
            catch
            {
                yield break;
            }

            foreach (string line in lines)
            {
                var m = Regex.Match(line, "^\\s*\"(?:path|[0-9]+)\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (m.Success)
                    yield return m.Groups[1].Value.Replace(@"\\", @"\");
            }
        }

        public static bool Valid(string p)
        {
            return !string.IsNullOrEmpty(p) && Regex.IsMatch(p, @"^[A-Za-z]:[\\/]") && File.Exists(p) && string.Equals(Path.GetFileName(p), "Terraria.exe", StringComparison.OrdinalIgnoreCase) && Directory.Exists(Path.Combine(Path.GetDirectoryName(p), "Content"));
        }

        public static string Locate(string home, string saved)
        {
            var targets = new List<string>
            {
                saved,
                Path.Combine(home, "Terraria.exe")
            };
            var roots = new[]
            {
                Value(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
                Value(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam")
            };
            foreach (string root in roots.Where(x => x != null && Regex.IsMatch(x, @"^[A-Za-z]:[\\/]")))
                foreach (string lib in Libraries(root))
                    if (Regex.IsMatch(lib, @"^[A-Za-z]:[\\/]"))
                        targets.Add(Path.Combine(lib, "steamapps", "common", "Terraria", "Terraria.exe"));
            string first = null;
            foreach (string p in targets.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Valid(p))
                        continue;
                    if (first == null)
                        first = Path.GetFullPath(p);
                    if (Hash(p) == GameHash)
                        return Path.GetFullPath(p);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return first ?? "";
        }

        static IEnumerable<string> Files(string dir)
        {
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(T("备份遇到目录链接，请检查存档位置。", "Check linked save directories before backup."));
            foreach (string f in Directory.GetFiles(dir))
                yield return f;
            foreach (string d in Directory.GetDirectories(dir))
                foreach (string f in Files(d))
                    yield return f;
        }

        public static string Snapshot(string root, string destination, bool manual)
        {
            Directory.CreateDirectory(destination);
            string final = Path.Combine(destination, manual ? "Snapshot-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".zip" : "FirstRun.zip");
            if (!manual && File.Exists(final))
                return final;
            var files = new List<string>();
            foreach (string folder in new[]
            {
                "Players",
                "Worlds",
                "PocketArchive"
            }

            )
            {
                string dir = Path.Combine(root, folder);
                if (Directory.Exists(dir))
                    files.AddRange(Files(dir));
            }

            if (files.Count == 0)
                return "";
            var tmp = final + "." + Guid.NewGuid().ToString("N") + ".partial";
            var hashes = new Dictionary<string, string>();
            using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
            {
                foreach (string p in files)
                {
                    string name = p.Substring(root.Length + 1).Replace('\\', '/');
                    hashes.Add(name, Hash(p));
                    zip.CreateEntryFromFile(p, name, CompressionLevel.Fastest);
                }
            }

            using (var zip = ZipFile.OpenRead(tmp))
            using (var sha = SHA256.Create())
            {
                if (zip.Entries.Count != files.Count)
                    throw new IOException("Backup incomplete.");
                foreach (var entry in zip.Entries)
                    using (var f = entry.Open())
                    {
                        if (hashes[entry.FullName] != BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""))
                            throw new IOException("Backup verification failed.");
                    }
            }

            File.Move(tmp, final);
            return final;
        }
    }

    internal sealed class Dashboard : Form
    {
        public string Game;
        ComboBox keys = new ComboBox(), lang = new ComboBox();
        Label heading, details, keyLabel, backup, status;
        TextBox path = new TextBox();
        Button browse, start, folder, save, update;
        CheckBox automatic = new CheckBox();
        Color ink = Color.FromArgb(25, 38, 65), green = Color.FromArgb(17, 118, 105);
        string T(string cn, string en)
        {
            return Setup.T(cn, en);
        }

        T Add<T>(T c, int x, int y, int w, int h)
            where T : Control
        {
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
            return c;
        }

        Button Action(int x, int y, int w, EventHandler handler)
        {
            var b = Add(new Button(), x, y, w, 36);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.White;
            b.FlatAppearance.BorderColor = Color.FromArgb(192, 210, 220);
            b.Click += handler;
            b.Cursor = Cursors.Hand;
            return b;
        }

        public Dashboard(string home)
        {
            Text = "PocketArchive   /   1.0.0";
            Font = new Font("Microsoft YaHei UI", 10);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(638, 442);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(242, 248, 249);
            ForeColor = ink;
            using (var stream = typeof(Dashboard).Assembly.GetManifestResourceStream("archive.png"))
            using (var source = new Bitmap(stream))
            {
                Add(new PictureBox { Image = new Bitmap(source, 50, 40) }, 25, 25, 50, 40);
            }

            heading = Add(new Label { Font = new Font(Font.FontFamily, 17, FontStyle.Bold) }, 86, 21, 358, 44);
            Add(lang, 475, 26, 136, 34);
            lang.DropDownStyle = ComboBoxStyle.DropDownList;
            lang.Items.AddRange(new object[] { "简体中文", "English" });
            details = Add(new Label(), 26, 80, 590, 26);
            Add(path, 27, 110, 455, 32);
            path.ReadOnly = true;
            path.BackColor = Color.White;
            browse = Action(492, 106, 119, Pick);
            keyLabel = Add(new Label(), 27, 162, 130, 30);
            Add(keys, 158, 158, 89, 32);
            keys.DropDownStyle = ComboBoxStyle.DropDownList;
            for (char k = 'A'; k <= 'Z'; k++)
                keys.Items.Add(k.ToString());
            for (int k = 1; k <= 12; k++)
                keys.Items.Add("F" + k);
            Add(automatic, 290, 154, 323, 36);
            backup = Add(new Label(), 27, 204, 588, 48);
            save = Action(27, 255, 179, Manual);
            folder = Action(214, 255, 190, delegate
            {
                try
                {
                    Directory.CreateDirectory(Setup.Backups);
                    Process.Start("explorer.exe", "\"" + Setup.Backups + "\"");
                }
                catch (Exception e)
                {
                    Report(e);
                }
            });
            update = Action(412, 255, 199, delegate
            {
                Process.Start(Setup.Releases);
            });
            status = Add(new Label { ForeColor = green }, 27, 304, 585, 46);
            start = Action(27, 358, 584, Launch);
            start.Height = 54;
            start.BackColor = green;
            start.ForeColor = Color.White;
            start.Font = new Font(Font.FontFamily, 12, FontStyle.Bold);
            AcceptButton = start;
            string[] prefs = new string[0];
            try
            {
                if (File.Exists(Setup.Settings))
                    prefs = File.ReadAllLines(Setup.Settings);
            }
            catch (IOException)
            {
            }

            keys.SelectedItem = (prefs.Length > 1 && keys.Items.Contains(prefs[1])) ? prefs[1] : "K";
            automatic.Checked = prefs.Length > 3 && prefs[3] == "yes";
            path.Text = Setup.Locate(home, prefs.Length > 0 ? prefs[0] : "");
            lang.SelectedIndexChanged += delegate
            {
                Setup.English = lang.SelectedIndex == 1;
                Labels();
            };
            lang.SelectedIndex = prefs.Length > 2 ? (prefs[2] == "en" ? 1 : 0) : (Setup.English ? 1 : 0);
            if (automatic.Checked)
                CheckVersion();
        }

        void Labels()
        {
            heading.Text = T("万象匣   PocketArchive", "PocketArchive");
            details.Text = T("Steam 版 Terraria  1.4.6.2     /     Windows · 本地单人", "Steam Terraria 1.4.6.2   /   Windows · local single-player");
            keyLabel.Text = T("仓库快捷键", "Archive key");
            browse.Text = T("选择游戏…", "Browse…");
            save.Text = T("立即备份", "Back up now");
            folder.Text = T("打开备份目录", "Open backups");
            update.Text = T("查看新版本 ↗", "Latest build ↗");
            automatic.Text = T("启动时检查更新（GitHub）", "Check updates on launch (GitHub)");
            backup.Text = T("首次启动会备份已有本地角色、世界和仓库。存取会写入角色存档。\n请先打开 Steam，退出已运行的泰拉瑞亚。", "First launch backs up existing local saves. Transfers save your player.\nOpen Steam and close Terraria before starting.");
            status.Text = Setup.Valid(path.Text) ? T("已找到游戏。进世界后用上方快捷键打开仓库。", "Game found. Use the selected key after entering a world.") : T("请点击「选择游戏」找到原版 Terraria.exe。", "Choose the original Terraria.exe using Browse.");
            start.Text = T("启动游戏", "Start game");
        }

        async void CheckVersion()
        {
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "PocketArchive/1.0.0";
                    string latest = await client.DownloadStringTaskAsync(new Uri("https://raw.githubusercontent.com/Sanyaomu/PocketArchive/main/VERSION"));
                    Version v;
                    if (!IsDisposed && Version.TryParse(latest.Trim(), out v) && v > new Version(1, 0, 0))
                        status.Text = T("发现新版本，请点「查看新版本」  ", "New release available   ") + v;
                }
            }
            catch (Exception)
            {
                if (!IsDisposed)
                    status.Text = T("检查更新失败，可继续本地启动。", "Update check failed. Local play is available.");
            }
        }

        void Pick(object s, EventArgs e)
        {
            using (var picker = new OpenFileDialog
            {
                Filter = "Terraria.exe|Terraria.exe",
                CheckFileExists = true,
                RestoreDirectory = true
            }

            )
            {
                if (picker.ShowDialog(this) == DialogResult.OK)
                {
                    path.Text = picker.FileName;
                    Labels();
                }
            }
        }

        void Report(Exception e)
        {
            MessageBox.Show(this, e.GetBaseException().Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        static void IdleGame()
        {
            if (Process.GetProcessesByName("Terraria").Length > 0)
                throw new IOException(Setup.T("请先退出泰拉瑞亚。", "Exit Terraria first."));
        }

        void Manual(object sender, EventArgs args)
        {
            try
            {
                IdleGame();
                UseWaitCursor = true;
                status.Text = Setup.Snapshot(Setup.Saves, Setup.Backups, true) == "" ? T("还没有本地存档。", "No local saves yet.") : T("备份已校验。点击「打开备份目录」查看。", "Verified. Click Open backups to view the ZIP.");
            }
            catch (Exception e)
            {
                Report(e);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        void Launch(object sender, EventArgs args)
        {
            try
            {
                IdleGame();
                if (!Setup.Valid(path.Text))
                    throw new IOException(T("请选择原版游戏目录中的 Terraria.exe。", "Choose Terraria.exe in your Steam installation."));
                if (Setup.Hash(path.Text) != Setup.GameHash)
                    throw new IOException(T("游戏与支持的 1.4.6.2 构建不一致，已停止。请查看新版本。", "Unsupported build. Check the project page."));
                if (Process.GetProcessesByName("steam").Length == 0)
                    throw new IOException(T("请先打开 Steam。", "Please start Steam first."));
                UseWaitCursor = true;
                status.Text = T("正在备份并校验，请稍候…", "Backing up and verifying…");
                Refresh();
                Setup.Snapshot(Setup.Saves, Setup.Backups, false);
                Setup.Hotkey = keys.Text;
                Directory.CreateDirectory(Setup.Local);
                File.WriteAllLines(Setup.Settings, new[] { path.Text, keys.Text, Setup.English ? "en" : "zh", automatic.Checked ? "yes" : "no" });
                Game = path.Text;
                DialogResult = DialogResult.OK;
            }
            catch (Exception e)
            {
                Labels();
                Report(e);
            }
            finally
            {
                UseWaitCursor = false;
            }
        }
    }
}
