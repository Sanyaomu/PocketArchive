#if TEST
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.IO;

namespace WXX
{
    public static class Probe
    {
        static int frame, stage, age;
        static string root, who;
        static int seen;
        static bool resumed, fresh;
        static string oldPath;
        static void TestRecovery()
        {
            var f = Main.ActivePlayerFileData;
            var v = Interface.TestStore;
            string p = v.FileName;
            Check(v.Items.Count == 1210 && f.Player.inventory[11].IsAir, "restart with matching player and 1210 stacks");
            var previous = File.ReadAllBytes(who);
            byte[] old = File.ReadAllBytes(p);
            Check(v.Deposit(10, true, true) == 1 && f.Player.inventory[10].stack == 9998, "deposit one into existing stack");
            byte[] committed = File.ReadAllBytes(p);
            byte[] next = File.ReadAllBytes(who);
            Check(File.ReadAllBytes(p + ".previous.plr").SequenceEqual(previous) && File.ReadAllBytes(p + ".bak").SequenceEqual(old), "matched backups");
            File.WriteAllBytes(p + ".pending", committed);
            File.WriteAllBytes(p, old);
            File.WriteAllBytes(who, previous);
            var prior = new Vault(f);
            Check(!File.Exists(p + ".pending") && File.ReadAllBytes(p).SequenceEqual(old) && prior.Items.Count == 1210, "interrupted before character replace");
            File.WriteAllBytes(who, next);
            File.WriteAllBytes(p + ".pending", committed);
            var after = new Vault(f);
            Check(!File.Exists(p + ".pending") && File.ReadAllBytes(p).SequenceEqual(committed) && after.Items.Count == 1210, "interrupted after character replace");
            byte[] damaged = (byte[])committed.Clone();
            damaged[111] ^= 1;
            File.WriteAllBytes(p, damaged);
            bool rejected = false;
            try
            {
                new Vault(f);
            }
            catch (IOException)
            {
                rejected = true;
            }
            finally
            {
                File.WriteAllBytes(p, committed);
            }

            Check(rejected, "corrupt archive refused");
            Check(Player.LoadPlayer(who, false).Player.inventory[10].stack == 9998, "player reload after recovery");
        }

        public static void Check(bool condition, string name)
        {
            if (!condition)
                throw new Exception(name);
            Bootstrap.Log("PASS " + name);
        }

        public static void End(Exception e)
        {
            stage = 99;
            Bootstrap.Log(e == null ? "DONE" : "FAILED " + e);
            Main.instance.Exit();
        }

        static Item Make(int id, int qty)
        {
            var i = new Item();
            i.SetDefaults(id);
            i.stack = qty;
            return i;
        }

        public static bool Tick()
        {
            try
            {
                if (stage >= 99)
                    return false;
                frame++;
                if (frame % 240 == 1)
                    Bootstrap.Log("phase=" + stage + " menu=" + Main.gameMenu + "/" + Main.menuMode + " frames=" + frame);
                if (stage == 0 && frame > 130 && Main.gameMenu && Main.menuMode == 0)
                {
                    root = Path.GetFullPath(Path.Combine(Bootstrap.Base, "Sandbox"));
                    Check(string.Equals(root, Path.GetFullPath(Main.SavePath), StringComparison.OrdinalIgnoreCase), "isolated directory");
                    who = Path.Combine(root, "Players", "Sample.plr");
                    oldPath = Path.Combine(root, "PocketArchive", "Sample.plr.wxx");
                    fresh = File.Exists(Path.Combine(root, "newtest"));
                    resumed = !fresh && File.Exists(oldPath);
                    if (fresh)
                    {
                        var p = new Player();
                        p.name = "WXXLocal";
                        p.inventory[0] = Make(ItemID.CopperPickaxe, 1);
                        p.inventory[12] = Make(ItemID.Wood, 92);
                        who = Path.Combine(root, "Players", "WXXLocal.plr");
                        var fd = new PlayerFileData(who + ".dummy", false);
                        fd.Metadata = FileMetadata.FromCurrentSettings(FileType.Player);
                        fd.Player = p;
                        Vault.WritePlayer(fd, who);
                    }

                    var f = Player.LoadPlayer(who, false);
                    f.SetAsActive();
                    Check(f.Player != null && f.Player.name.Length > 0 && Main.playerPathName == who, fresh ? "load newly created test character" : "load existing player copy");
                    var w = WorldFile.GetAllMetadata(Path.Combine(root, "Worlds", "Sample.wld"), false);
                    w.SetAsActive();
                    Check(Main.worldPathName == Path.Combine(root, "Worlds", "Sample.wld"), "world copy path");
                    Main.SettingPlayWhenUnfocused = true;
                    Main.OnPostDraw += delegate (GameTime t)
                    {
                        if (age != 54 || stage != 2)
                            return;
                        try
                        {
                            var d = Main.instance.GraphicsDevice;
                            int width = d.PresentationParameters.BackBufferWidth, height = d.PresentationParameters.BackBufferHeight;
                            var data = new Color[width * height];
                            d.GetBackBufferData<Color>(data);
                            using (var image = new Texture2D(d, width, height))
                            using (var output = File.Create(Path.Combine(Bootstrap.Base, "capture.png")))
                            {
                                image.SetData(data);
                                image.SaveAsPng(output, width, height);
                            }
                        }
                        catch (Exception e)
                        {
                            Bootstrap.Log(e.Message);
                        }
                    };
                    Main.menuMode = 10;
                    stage = 1;
                    WorldGen.playWorld();
                    return false;
                }

                if (Main.gameMenu || stage == 0)
                    return false;
                age++;
                if (stage == 1 && age >= 40)
                {
                    Check(Main.netMode == 0 && Main.playerPathName == who && Main.worldPathName.StartsWith(root), "real world session");
                    var pl = Main.LocalPlayer;
                    pl.SetTalkNPC(-1);
                    pl.chest = -1;
                    if (resumed || fresh)
                    {
                        stage = 6;
                        return true;
                    }

                    var bag = pl.inventory;
                    for (int j = 0; j < 50; j++)
                        bag[j] = new Item();
                    bag[0] = Make(ItemID.CopperPickaxe, 1);
                    bag[10] = Make(ItemID.Wood, 20);
                    bag[11] = Make(ItemID.IronBroadsword, 1);
                    bag[11].Prefix(PrefixID.Sharp);
                    bag[12] = Make(ItemID.LesserHealingPotion, 5);
                    bag[13] = Make(ItemID.DirtBlock, 9996);
                    bag[14] = Make(ItemID.HermesBoots, 1);
                    bag[15] = Make(ItemID.WorkBench, 1);
                    bag[16] = Make(ItemID.SandBlock, 7);
                    bag[16].favorited = true;
                    bag[17] = Make(ItemID.DirtBlock, 8);
                    bag[18] = Make(ItemID.GoldBar, 55);
                    bag[19] = Make(ItemID.IronHelmet, 1);
                    bag[20] = Make(ItemID.WoodenArrow, 79);
                    Main.mouseItem = new Item();
                    stage = 2;
                    return true;
                }

                if (stage == 6 && age >= 52)
                {
                    Check(Interface.TestVisible && seen > 0, "open independent warehouse");
                    if (fresh)
                    {
                        var v = Interface.TestStore;
                        Check(v.Items.Count == 0 && v.FileName != oldPath, "new character starts empty");
                        var old = File.ReadAllBytes(oldPath);
                        Check(v.Deposit(12, false, true) == 1 && v.Items[0].stack == 1 && Main.LocalPlayer.inventory[12].stack == 91, "new character right deposit");
                        Main.LocalPlayer.inventory[13] = Make(ItemID.StoneBlock, 20);
                        Check(v.Deposit(-1, true, false) == 1 && v.Items[0].stack == 92 && Main.LocalPlayer.inventory[13].stack == 20, "only existing types");
                        Check(v.Take(v.Items[0], false) == 92 && v.Items.Count == 0 && new Vault(Main.ActivePlayerFileData).Items.Count == 0, "empty archive saved");
                        Check(File.ReadAllBytes(oldPath).SequenceEqual(old), "existing character archive untouched");
                    }
                    else
                        TestRecovery();
                    End(null);
                    return false;
                }

                if (stage == 2 && age >= 60)
                {
                    Check(seen > 0, "inventory layer rendered");
                    Check(Interface.TestStore != null, "opened with K");
                    var vault = Interface.TestStore;
                    var bag = Main.LocalPlayer.inventory;
                    Check(bag[0].type == ItemID.CopperPickaxe && bag[16].stack == 7 && bag[16].favorited, "hotbar and favorite");
                    Check(vault.Items.Count == 10 && bag[10].IsAir, "batch action via UI");
                    Check(vault.Filter(1, "").Any(i => i.type == ItemID.Wood) && vault.Filter(6, "").Any(i => i.type == ItemID.Wood), "material alias");
                    Check(vault.Filter(2, new Item(ItemID.IronBroadsword).Name).Count == 1 && vault.Filter(3, "").Count == 1, "weapon search and accessory");
                    Check(vault.Items.Where(i => i.type == ItemID.DirtBlock).Sum(i => i.stack) == 10004 && vault.Items.All(i => i.stack <= i.maxStack), "stack overflow");
                    var re = new Vault(Main.ActivePlayerFileData);
                    Check(re.Items.Count == 10 && re.Items.Any(i => i.prefix == PrefixID.Sharp), "sidecar restored with prefixes");
                    var disk = Player.LoadPlayer(who, false);
                    Check(disk.Player.inventory[10].IsAir && disk.Player.inventory[0].type == ItemID.CopperPickaxe, "original game reads saved copy");
                    stage = 3;
                    return false;
                }

                if (stage == 3 && age >= 70)
                {
                    var v = Interface.TestStore;
                    var bag = Main.LocalPlayer.inventory;
                    Check(v.Items.Where(i => i.type == ItemID.Wood).Sum(i => i.stack) == 19 && bag.Any(i => i.type == ItemID.Wood && i.stack == 1), "right-click single");
                    var item = v.Items.First(i => i.type == ItemID.IronBroadsword);
                    for (int j = 0; j < 50; j++)
                        bag[j] = Make(ItemID.DirtBlock, 9999);
                    Check(v.Take(item, false) == 0 && v.Items.Contains(item), "full inventory safe");
                    bag[11] = new Item();
                    Check(v.Take(item, false) == 1 && bag[11].prefix == PrefixID.Sharp, "withdraw prefix");
                    for (int j = 0; j < 1200; j++)
                        v.Items.Add(Make(ItemID.IronBroadsword, 1));
                    Check(v.Deposit(11, false, false) == 1, "bulk persistence");
                    var re = new Vault(Main.ActivePlayerFileData);
                    Check(re.Items.Count == 1210 && re.Filter(2, "").Count == 1201, "1210 stacks reloaded");
                    stage = 4;
                    return false;
                }

                if (stage == 4 && age >= 80)
                {
                    Check(Interface.TestPage == 1, "next page");
                    stage = 5;
                    return true;
                }

                if (stage == 5 && age >= 83)
                {
                    Check(!Interface.TestVisible, "closed");
                    End(null);
                }
            }
            catch (Exception e)
            {
                End(e);
            }

            return false;
        }

        public static void Mouse(int a, int b, int grid, int row, int step, ref bool left, ref bool right)
        {
            seen++;
            left = right = false;
            if (fresh || resumed)
                return;
            if (age == 47)
            {
                Main.mouseX = a + step * 6;
                Main.mouseY = row + 10;
                left = true;
                Bootstrap.Log("clicked batch");
            }

            if (age == 61)
            {
                var wood = Interface.TestStore.Filter(0, "").FindIndex(i => i.type == ItemID.Wood);
                Main.mouseX = b + step * (wood % 10) + 12;
                Main.mouseY = grid + step * (wood / 10) + 12;
                right = true;
            }

            if (age == 73)
            {
                Main.mouseX = b + step * 10 - 10;
                Main.mouseY = row + 8;
                left = true;
            }
        }
    }
}
#endif

