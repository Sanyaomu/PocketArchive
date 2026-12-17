using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using Terraria;
using Terraria.ID;
using Terraria.IO;

namespace WXX
{
    public sealed class Vault
    {
        const int Magic = 0x32415857;
        readonly PlayerFileData file;
        readonly string path;
        public List<Item> Items = new List<Item>();
        public bool Locked;
        public int Version;
        public string FileName
        {
            get
            {
                return path;
            }
        }

        static object Sync
        {
            get
            {
                return typeof(Player).GetField("IOLock", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
            }
        }

        public static int Category(Item a)
        {
            if (a.pick > 0 || a.axe > 0 || a.hammer > 0 || a.fishingPole > 0 || a.type == ItemID.BugNet || a.type == ItemID.GoldenBugNet || a.type == ItemID.FireproofBugNet)
                return 5;
            if (a.accessory || a.mountType >= 0)
                return 3;
            if (a.headSlot >= 0 || a.bodySlot >= 0 || a.legSlot >= 0 || a.vanity)
                return 4;
            if (a.ammo > 0 && !a.notAmmo)
                return 8;
            if (a.createWall > 0)
                return 1;
            int tile = a.createTile;
            if (tile >= 0)
                return TileID.Sets.Platforms[tile] || !Main.tileFrameImportant[tile] || (Main.tileSolid[tile] && !Main.tileSolidTop[tile]) ? 1 : 9;
            if (a.damage > 0)
                return 2;
            if (a.healLife > 0 || a.healMana > 0 || a.potion || (a.buffType > 0 && a.consumable))
                return 7;
            return a.material ? 6 : 10;
        }

        public List<Item> Filter(int tab, string text)
        {
            text = text.Trim();
            return Items.Where(a => (tab == 0 || Category(a) == tab || (tab == 6 && a.material)) && (text.Length == 0 || a.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || a.type.ToString() == text)).OrderBy(Category).ThenBy(a => a.type).ThenBy(a => a.prefix).ThenByDescending(a => a.stack).ToList();
        }

        static byte[] Sum(byte[] data)
        {
            using (var hash = SHA256.Create())
                return hash.ComputeHash(data);
        }

        static byte[] Signature(Item[] slots)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                for (int i = 0; i < 50; i++)
                    slots[i].Serialize(bw, true);
                return Sum(ms.ToArray());
            }
        }

        static byte[] FileSum(string f)
        {
            return Sum(File.ReadAllBytes(f));
        }

        static void WriteSafe(string name, byte[] data)
        {
            string temp = name + ".writing";
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }

            if (File.Exists(name))
                File.Replace(temp, name, null);
            else
                File.Move(temp, name);
        }

        void Commit()
        {
            if (File.Exists(path))
                File.Replace(path + ".pending", path, path + ".bak");
            else
                File.Move(path + ".pending", path);
        }

        byte[] Encode(List<Item> data, byte[] prior, byte[] nextHash, Item[] next)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(Magic);
                bw.Write(prior);
                bw.Write(nextHash);
                bw.Write(Signature(next));
                bw.Write(data.Count);
                foreach (Item item in data)
                    item.Serialize(bw, false);
                bw.Flush();
                bw.Write(Sum(ms.ToArray()));
                return ms.ToArray();
            }
        }

        List<Item> Decode(string name, out byte[] prior, out byte[] nextHash, out byte[] after)
        {
            byte[] raw = File.ReadAllBytes(name);
            if (raw.Length < 136 || !Sum(raw.Take(raw.Length - 32).ToArray()).SequenceEqual(raw.Skip(raw.Length - 32)))
                throw new IOException(Setup.T("仓库校验失败，已停止读写，请保留备份。", "Checksum error. Keep backups."));
            using (var br = new BinaryReader(new MemoryStream(raw)))
            {
                if (br.ReadInt32() != Magic)
                    throw new IOException(Setup.T("不支持的仓库版本。", "Unsupported archive."));
                prior = br.ReadBytes(32);
                nextHash = br.ReadBytes(32);
                after = br.ReadBytes(32);
                int n = br.ReadInt32();
                if (136L + 9L * n != raw.Length)
                    throw new IOException(Setup.T("仓库长度异常。", "Invalid archive size."));
                var result = new List<Item>(n);
                for (int j = 0; j < n; j++)
                {
                    Item a = new Item();
                    a.DeserializeFrom(br, false);
                    if (a.IsAir || a.stack > a.maxStack || a.prefix != raw[104 + 9 * j + 8])
                        throw new IOException(Setup.T("无法恢复物品，已停止读写。", "Cannot restore items. Archive locked."));
                    result.Add(a);
                }

                return result;
            }
        }

        public Vault(PlayerFileData f)
        {
            file = f;
            if (f == null || f.IsCloudSave || f.ServerSideCharacter || !File.Exists(f.Path) || Main.netMode != 0)
                throw new IOException(Setup.T("仅支持本地单人角色，请先进入世界。", "Only local single-player characters are supported."));
            string root = Path.GetFullPath(Path.Combine(Main.SavePath, "Players"));
            if (!String.Equals(root, Path.GetDirectoryName(Path.GetFullPath(f.Path)), StringComparison.OrdinalIgnoreCase))
                throw new IOException(Setup.T("角色目录不一致，已停止。", "Unexpected player directory."));
            string dir = Path.Combine(Main.SavePath, "PocketArchive");
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, Path.GetFileName(f.Path) + ".wxx");
            lock (Sync)
            {
                byte[] prior, nextHash, after;
                if (File.Exists(path + ".pending"))
                {
                    var candidate = Decode(path + ".pending", out prior, out nextHash, out after);
                    if (FileSum(file.Path).SequenceEqual(prior))
                        File.Move(path + ".pending", path + ".uncommitted-" + DateTime.UtcNow.Ticks);
                    else if (FileSum(file.Path).SequenceEqual(nextHash) || Signature(f.Player.inventory).SequenceEqual(after))
                    {
                        Commit();
                        Items = candidate;
                        return;
                    }
                    else
                        throw new IOException(Setup.T("上次存档中断，仓库已锁定。请保留角色及仓库备份。", "Interrupted transfer. Keep player and archive backups."));
                }

                if (File.Exists(path))
                    Items = Decode(path, out prior, out nextHash, out after);
            }
        }

        // Save a detached path through the game's own writer. The live .plr remains intact until atomic replacement.
        internal static void WritePlayer(PlayerFileData source, string dest)
        {
            var copy = (PlayerFileData)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(source, null);
            typeof(FileData).GetField("_path", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(copy, dest);
            if (copy.IsCloudSave || copy.Path != dest || copy.Path == source.Path)
                throw new IOException(Setup.T("临时角色路径异常。", "Unexpected staging path."));
            typeof(Player).GetMethod("InternalSavePlayerFile", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, new object[] { copy });
            using (var fs = new FileStream(dest, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (fs.Length < 100 || fs.Length % 16 != 0)
                    throw new IOException(Setup.T("角色副本无效。", "Invalid player copy."));
                fs.Flush(true);
            }
        }

        static bool Protected(Item a)
        {
            return a == null || a.IsAir || a.favorited || a.type == ItemID.DD2EnergyCrystal || a.stack > a.maxStack;
        }

        static int AddTo(Item target, Item from, int count)
        {
            if (target.IsAir || target.favorited || target.stack >= target.maxStack || !Item.CanStack(target, from))
                return 0;
            int n = Math.Min(count, target.maxStack - target.stack);
            target.stack += n;
            from.stack -= n;
            return n;
        }

        // Work on detached objects. The original inventory is changed only once the journal is durable.
        delegate int Edit(Item[] slots, List<Item> all);
        int Transfer(Edit edit)
        {
            if (Locked || Main.netMode != 0 || file != Main.ActivePlayerFileData || file.Player != Main.LocalPlayer || file.IsCloudSave || file.ServerSideCharacter || file.Player.dead || file.Player.ghost || file.Player.chest != -1 || file.Player.itemAnimation > 0 || file.Player.itemTime > 0 || file.Player.HasLockedInventory() || !Main.mouseItem.IsAir)
                return 0;
            lock (Sync)
            {
                var bag = file.Player.inventory;
                var plan = bag.Take(50).Select(q => q.Clone()).ToArray();
                var all = Items.Select(q => q.Clone()).ToList();
                int n = edit(plan, all);
                if (n == 0)
                    return 0;
                var before = File.ReadAllBytes(file.Path);
                var original = bag.Take(50).ToArray();
                string pending = path + ".pending";
                if (File.Exists(pending))
                    throw new IOException(Setup.T("上次存取尚未完成。", "Previous transfer pending."));
                if (!File.Exists(path + ".first.plr"))
                    WriteSafe(path + ".first.plr", before);
                WriteSafe(path + ".previous.plr", before);
                string staged = path + ".staged.plr";
                bool installed = false;
                try
                {
                    for (int i = 0; i < 50; i++)
                    {
                        if (bag[i].type != plan[i].type || bag[i].stack != plan[i].stack || bag[i].prefix != plan[i].prefix)
                            bag[i] = plan[i];
                    }

                    WritePlayer(file, staged);
                    byte[] nextHash = FileSum(staged);
                    if (nextHash.SequenceEqual(Sum(before)) && !Signature(original).SequenceEqual(Signature(bag)))
                        throw new IOException(Setup.T("未检测到角色存档更新。", "Player save did not change."));
                    WriteSafe(pending, Encode(all, Sum(before), nextHash, plan));
                    if (!FileSum(file.Path).SequenceEqual(Sum(before)))
                        throw new IOException(Setup.T("角色文件被其他程序修改，已停止。", "Another program changed this player."));
                    File.Replace(staged, file.Path, null);
                    installed = true;
                    Commit();
                    Items = all;
                    Version++;
                }
                catch
                {
                    Locked = true;
                    if (!installed)
                        Array.Copy(original, bag, 50);
                    throw;
                }

                Recipe.UpdateRecipeList();
                return n;
            }
        }

        public int Deposit(int slot, bool same, bool one)
        {
            return Transfer(delegate (Item[] slots, List<Item> all)
            {
                int n = 0;
                var types = new HashSet<int>(all.Select(a => a.type));
                for (int j = slot < 0 ? 10 : slot; j < (slot < 0 ? 50 : slot + 1); j++)
                {
                    var a = slots[j];
                    if (Protected(a) || (same && !types.Contains(a.type)))
                        continue;
                    int left = one ? 1 : a.stack;
                    if (a.maxStack > 1)
                        for (int k = all.Count - 1; k >= 0 && left > 0; k--)
                            left -= AddTo(all[k], a, left);
                    if (left > 0)
                    {
                        var copy = a.Clone();
                        copy.stack = left;
                        all.Add(copy);
                        a.stack -= left;
                    }

                    if (a.stack <= 0)
                        slots[j] = new Item();
                    n++;
                }

                return n;
            });
        }

        public int Take(Item x, bool one)
        {
            int index = Items.IndexOf(x);
            if (index < 0)
                return 0;
            return Transfer(delegate (Item[] slots, List<Item> all)
            {
                Item a = all[index];
                int before = a.stack;
                if (a.uniqueStack && file.Player.inventory.Any(y => !y.IsAir && y.type == a.type))
                    return 0;
                int left = one ? 1 : before;
                for (int j = 0; j < 50 && left > 0; j++)
                    left -= AddTo(slots[j], a, left);
                for (int j = 0; j < 50 && left > 0; j++)
                {
                    int k = (j + 10) % 50;
                    if (slots[k].IsAir)
                    {
                        slots[k] = a.Clone();
                        slots[k].stack = left;
                        a.stack -= left;
                        left = 0;
                    }
                }

                if (a.stack <= 0)
                    all.RemoveAt(index);
                return before - a.stack;
            });
        }
    }
}
