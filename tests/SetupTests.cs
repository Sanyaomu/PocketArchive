using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;

namespace WXX
{
    class SetupTests
    {
        static void Assert(bool ok, string message)
        {
            if (!ok)
                throw new Exception(message);
            Console.WriteLine("PASS " + message);
        }

        [STAThread]
        static void Main()
        {
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cases", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "steamapps"));
            string other = Path.Combine(root, "Steam 库");
            File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"), "\"path\"  \"" + other.Replace(@"\", @"\\") + "\"\n\"1\" \"F:\\\\Games\"");
            Assert(Setup.Libraries(root).SequenceEqual(new[] { root, other, @"F:\Games" }), "Steam libraries / legacy and UTF-8");
            string game = Path.Combine(other, "Terraria.exe");
            Directory.CreateDirectory(Path.Combine(other, "Content"));
            File.WriteAllText(game, "dummy");
            Assert(Setup.Valid(game) && Setup.Hash(game) != Setup.GameHash, "mismatched build");
            Assert(!Setup.Valid(Path.Combine(other, "Other.exe")), "reject unrelated file");
            var installed = Setup.Locate(root, null);
            Console.WriteLine(Setup.Valid(installed) && Setup.Hash(installed) == Setup.GameHash ? "PASS local Steam discovery" : "SKIP local Steam discovery (registry or build unavailable)");
            string output = Path.Combine(root, "Backups");
            Assert(Setup.Snapshot(root, output, false) == "", "no saves");
            foreach (string n in new[]
            {
                "Players",
                "Worlds",
                "PocketArchive"
            }

            )
            {
                Directory.CreateDirectory(Path.Combine(root, n, "测试"));
                File.WriteAllText(Path.Combine(root, n, "测试", "fixture.bin"), n);
            }

            string path = Setup.Snapshot(root, output, false);
            var hash = Setup.Hash(path);
            File.WriteAllText(Path.Combine(root, "Worlds", "extra.txt"), "second");
            Assert(Setup.Snapshot(root, output, false) == path && Setup.Hash(path) == hash, "first backup preserved");
            using (var z = ZipFile.OpenRead(path))
                Assert(z.Entries.Count == 3 && z.GetEntry("Players/测试/fixture.bin") != null, "backup all three folders");
            using (var z = ZipFile.OpenRead(Setup.Snapshot(root, output, true)))
                Assert(z.Entries.Count == 4, "manual backup");
            Application.EnableVisualStyles();
            using (var dash = new Dashboard(root))
            {
                var languages = dash.Controls.OfType<ComboBox>().Single(c => c.Items.Count == 2);
                var keys = dash.Controls.OfType<ComboBox>().Single(c => c.Items.Count > 2);
                Assert(keys.Items.Contains("K") && keys.Items.Contains("F12"), "hotkey choices");
                languages.SelectedIndex = 1;
                Assert(dash.Controls.OfType<Button>().Any(b => b.Text == "Start game"), "English controls");
                languages.SelectedIndex = 0;
                Assert(dash.Controls.OfType<Button>().Any(b => b.Text == "启动游戏"), "Chinese controls");
                dash.Controls.OfType<TextBox>().Single().Text = @"E:\SteamLibrary\steamapps\common\Terraria\Terraria.exe";
                dash.ShowInTaskbar = false;
                dash.StartPosition = FormStartPosition.Manual;
                dash.Location = new Point(-30000, -30000);
                dash.Show();
                dash.PerformLayout();
                using (var b = new Bitmap(dash.Width, dash.Height))
                {
                    dash.DrawToBitmap(b, new Rectangle(0, 0, dash.Width, dash.Height));
                    b.Save(Path.Combine(root, "preview.png"));
                }
            }

            Console.WriteLine(root);
        }
    }
}
