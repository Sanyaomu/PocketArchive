using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace WXX
{
    public static class Launcher
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                string self = Assembly.GetExecutingAssembly().Location;
                string home = Path.GetDirectoryName(self);
                Application.EnableVisualStyles();
                bool own;
                using (var mutex = new Mutex(true, @"Local\WXX_Terraria_1462", out own))
                {
                    if (!own || Process.GetProcessesByName("Terraria").Length > 0)
                        throw new Exception("请先退出泰拉瑞亚及其他万象匣。 / Exit Terraria and other PocketArchive windows.");
                    string game;
#if TEST
                    game = Setup.Locate(home, null);
                    if (!Setup.Valid(game))
                        game = File.ReadAllText(Path.Combine(home, "probe-game.txt")).Trim();
                    Setup.English = File.Exists(Path.Combine(home, "Sandbox", "english"));
#else
                    using (var form = new Dashboard(home))
                    {
                        if (form.ShowDialog() != DialogResult.OK) return;
                        game = form.Game;
                    }
#endif
                    if (!Setup.Valid(game) || Setup.Hash(game) != Setup.GameHash)
                        throw new Exception("Unsupported Terraria build / 不兼容的游戏版本");
                    string dir = Path.GetDirectoryName(game);
                    Directory.SetCurrentDirectory(dir);
                    var domain = AppDomain.CreateDomain("VanillaArchive", null, new AppDomainSetup { ApplicationBase = dir });
                    var hook = (Bootstrap)domain.CreateInstanceFromAndUnwrap(self, typeof(Bootstrap).FullName);
                    hook.Attach(home, Setup.Hotkey, Setup.English);
                    string[] args = new string[0];
#if TEST
                    args = new string[]
                    {
                        "-savedirectory",
                        Path.Combine(home, "Sandbox")
                    };
#endif
                    domain.ExecuteAssembly(game, args);
                }
            }
            catch (Exception ex)
            {
#if TEST
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "probe.txt"), ex + "\r\n");
#else
            MessageBox.Show(ex.GetBaseException().Message,"万象匣启动器");
#endif
            }
        }
    }

    public class Bootstrap : MarshalByRefObject
    {
        public static string Base;
        public override object InitializeLifetimeService()
        {
            return null;
        }

        public static void Log(string msg)
        {
            try
            {
#if TEST
                File.AppendAllText(Path.Combine(Base, "probe.txt"), DateTime.Now.ToString("T") + " " + msg + "\r\n");
#else
           var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"My Games","Terraria","PocketArchive");
           Directory.CreateDirectory(dir);
           File.AppendAllText(Path.Combine(dir,"运行记录.txt"),DateTime.Now.ToString("s")+" "+msg+"\r\n");
#endif
            }
            catch
            {
            }
        }

        public void Attach(string home, string key, bool english)
        {
            Setup.Hotkey = key;
            Setup.English = english;
            Base = home;
            Log("Starting 1.4.6.2");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    for (int i = 0; i < 600; i++)
                    {
                        Thread.Sleep(100);
                        if (!string.IsNullOrEmpty(Terraria.Program.SavePath))
                        {
                            Thread.Sleep(1200);
                            Connect();
                            return;
                        }
                    }

                    Log("Game load timeout");
                }
                catch (Exception e)
                {
                    Log(e.ToString());
                }
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Connect()
        {
            Terraria.Main.OnPreDraw += Interface.Before;
            Log("Interface attached");
        }
    }
}
