using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.IO;
using Terraria.UI;

namespace WXX
{
    public static class Interface
    {
        static FieldInfo layers = typeof(Main).GetField("_gameInterfaceLayers", BindingFlags.Instance | BindingFlags.NonPublic);
        static GameInterfaceLayer vanilla, slot;
        static PlayerFileData owner;
        static Vault vault;
        static Texture2D icon, pixel;
        static bool visible, typing, priorKey, priorL, priorR, left, right;
        static int category, page, revision = -1;
        static List<Item> view;
        static string query = "", status = "";
        static uint until;
        static readonly string[] tabs =
        {
            Setup.T("全部", "All"),
            Setup.T("方块", "Blocks"),
            Setup.T("武器", "Weapons"),
            Setup.T("饰品", "Gear"),
            Setup.T("盔甲", "Armor"),
            Setup.T("工具", "Tools"),
            Setup.T("材料", "Materials"),
            Setup.T("药食", "Food"),
            Setup.T("弹药", "Ammo"),
            Setup.T("家具", "Decor"),
            Setup.T("其他", "Other")
        };
        static readonly Color mint = new Color(137, 252, 222), gold = new Color(255, 211, 124), white = new Color(240, 245, 255);
        static bool Allowed()
        {
            return !Main.gameMenu && Main.netMode == 0 && !Main.ingameOptionsWindow && !Main.inFancyUI && !Main.mapFullscreen && !Main.drawingPlayerChat && !Main.editSign && !Main.editChest && Main.npcShop == 0 && !Main.CreativeMenu.Enabled && Main.LocalPlayer != null && !Main.LocalPlayer.dead && !Main.LocalPlayer.ghost && Main.LocalPlayer.chest == -1 && Main.LocalPlayer.talkNPC < 0;
        }

        static void Focus(bool b)
        {
            if (typing == b)
                return;
            typing = b;
            Main.blockInput = b;
            if (b)
                Main.clrInput();
        }

        static void Close()
        {
            Focus(false);
            visible = false;
            view = null;
            status = query = "";
            category = page = 0;
            revision = -1;
        }

        static void SetLayer(bool on)
        {
            var list = (List<GameInterfaceLayer>)layers.GetValue(Main.instance);
            if (list == null)
                return;
            if (slot == null)
                slot = new LegacyGameInterfaceLayer("Pocket Archive", SafeDraw, InterfaceScaleType.UI);
            if (!on)
            {
                int i = list.IndexOf(slot);
                if (i >= 0 && vanilla != null)
                    list[i] = vanilla;
                return;
            }

            int index = list.FindIndex(t => t.Name == "Vanilla: Inventory");
            if (index >= 0)
            {
                vanilla = list[index];
                list[index] = slot;
            }
        }

        static void Notify(string msg)
        {
            if (!Main.gameMenu)
                Main.NewText(msg, gold);
        }

        static void Open()
        {
            if (!Main.mouseItem.IsAir || Main.LocalPlayer.HasLockedInventory())
            {
                Notify(Setup.T("请先把鼠标上的物品放回背包。", "Put the held item away first."));
                return;
            }

            if (vault == null)
                vault = new Vault(Main.ActivePlayerFileData);
            if (vault.Locked)
            {
                Notify(Setup.T("上次存取中断，已停止操作。请保留备份。", "Transfer interrupted. Keep backups."));
                return;
            }

            if (!Main.playerInventory)
                Player.OpenInventory(true);
            visible = true;
            priorL = Main.mouseLeft;
            priorR = Main.mouseRight;
        }

        public static void Before(GameTime gt)
        {
            try
            {
#if TEST
                bool k = Probe.Tick();
#else
            bool k=Main.instance.IsActive&&Keyboard.GetState().IsKeyDown((Keys)Enum.Parse(typeof(Keys),Setup.Hotkey));
#endif
                bool toggle = k && !priorKey && !typing && !Main.blockInput;
                priorKey = k;
                if (Main.gameMenu || Main.netMode != 0 || Main.ActivePlayerFileData == null)
                {
                    if (visible)
                        Close();
                    if (owner != null)
                    {
                        SetLayer(false);
                        owner = null;
                        vault = null;
                    }

                    return;
                }

                if (owner != Main.ActivePlayerFileData)
                {
                    Close();
                    vault = null;
                    owner = Main.ActivePlayerFileData;
                    if (!owner.IsCloudSave)
                        Notify(Setup.T("万象匣已就绪    按 " + Setup.Hotkey + " 存取物品", "PocketArchive ready    Press " + Setup.Hotkey));
                }

                if (visible && (!Allowed() || !Main.playerInventory))
                {
                    Close();
                    SetLayer(false);
                    return;
                }

                if (toggle && Allowed())
                {
                    if (visible)
                        Close();
                    else
                        Open();
                }

                if (visible)
                    Main.LocalPlayer.mouseInterface = true;
                SetLayer(visible);
            }
            catch (Exception ex)
            {
                Close();
                SetLayer(false);
                Bootstrap.Log(ex.ToString());
                Notify(Setup.T("万象匣   ", "Archive   ") + ex.Message);
            }
        }

#if TEST
        public static Vault TestStore
        {
            get
            {
                return vault;
            }
        }

        public static int TestPage
        {
            get
            {
                return page;
            }
        }

        public static bool TestVisible
        {
            get
            {
                return visible;
            }
        }

#endif
        static bool SafeDraw()
        {
            if (!visible)
                return true;
            try
            {
                Draw();
            }
            catch (Exception ex)
            {
                Close();
                Bootstrap.Log(ex.ToString());
                Notify(Setup.T("万象匣   ", "Archive   ") + ex.Message);
            }

            return true;
        }

        static bool Hit(Rectangle r)
        {
            return r.Contains(Main.mouseX, Main.mouseY);
        }

        static void Box(Rectangle r, Color c)
        {
            if (pixel == null || pixel.IsDisposed)
            {
                pixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                pixel.SetData(new[] { Color.White });
            }

            Main.spriteBatch.Draw(pixel, r, c);
        }

        static void Label(string s, int x, int y, float scale, Color c, float anchor = 0f)
        {
            Utils.DrawBorderString(Main.spriteBatch, s, new Vector2(x, y + 4), c, scale, anchor, .5f, -1);
        }

        static bool Button(int x, int y, int w, int h, string text, bool selected = false)
        {
            var r = new Rectangle(x, y, w, h);
            bool over = Hit(r);
            Box(r, over ? new Color(55, 101, 127) : selected ? new Color(21, 107, 108) : new Color(43, 58, 90));
            if (selected)
                Box(new Rectangle(x, y + h - 2, w, 2), mint);
            Label(text, r.Center.X, r.Center.Y, Setup.English && text.Length > 6 && w < 90 ? .66f : .82f, over || selected ? mint : white, .5f);
            return over && left;
        }

        static void Message(string msg)
        {
            status = msg;
            until = Main.GameUpdateCount + 145;
        }

        static void Batch(bool same)
        {
            int n = vault.Deposit(-1, same, false);
            Message(n > 0 ? Setup.T("已收纳 ", "Stored ") + n + Setup.T(" 格物品", " slots") : Setup.T("没有可收纳的物品", "Nothing to store"));
        }

        static void Cell(int x, int y, int step, Item item, int bagSlot)
        {
            bool pack = bagSlot >= 0;
            Rectangle r = new Rectangle(x, y, step - 4, step - 4);
            bool hot = Hit(r), empty = item == null || item.IsAir;
            Box(r, hot ? new Color(48, 105, 131) : empty ? new Color(28, 40, 65) : new Color(48, 63, 99));
            if (pack && bagSlot < 10)
                Box(new Rectangle(x, y, r.Width, 2), gold);
            if (empty)
                return;
            if (item.favorited)
                Box(new Rectangle(x, y + 3, 3, r.Height - 6), gold);
            ItemSlot.DrawItemIcon(item, ItemSlot.Context.ChestItem, Main.spriteBatch, new Vector2(r.Center.X, r.Center.Y - 2), .9f, step - 13, Color.White, 1f, false);
            if (item.stack > 1)
                Label(item.stack.ToString(), r.Right - 2, r.Bottom - 10, step < 40 ? .61f : .72f, white, 1);
            if (hot)
            {
                ItemSlot.MouseHover(item, ItemSlot.Context.ChestItem);
                if (left || right)
                {
                    if (pack)
                    {
                        if (item.favorited)
                        {
                            Message(Setup.T("已收藏，请先在原背包取消收藏", "Unfavorite first"));
                            return;
                        }

                        int moved = vault.Deposit(bagSlot, false, right);
                        Message(moved > 0 ? Setup.T("已存入  ", "Stored  ") + item.Name : Setup.T("当前无法存入，请检查物品或稍后重试", "Cannot store now"));
                    }
                    else
                    {
                        int n = vault.Take(item, right);
                        Message(n > 0 ? Setup.T("已取出  ", "Took  ") + item.Name + " × " + n : Setup.T("背包空间不足或当前无法取出", "No room or busy"));
                    }
                }
            }
        }

        static void Draw()
        {
            bool active = Main.instance.IsActive;
#if TEST
            active = true;
#endif
            left = Main.mouseLeft && !priorL && active;
            right = Main.mouseRight && !priorR && active;
            priorL = Main.mouseLeft;
            priorR = Main.mouseRight;
            Main.LocalPlayer.mouseInterface = true;
            int step = Math.Min(48, Math.Min((Main.screenWidth - 60) / 20, (Main.screenHeight - 192) / 5));
            step = Math.Max(32, step);
            int side = 10 * step, W = 2 * side + 46, H = 5 * step + 172;
            int x = (Main.screenWidth - W) / 2, y = (Main.screenHeight - H) / 2, a = x + 15, b = a + side + 20;
            var search = new Rectangle(b, y + 12, side - 120, 33);
#if TEST
            Probe.Mouse(a, b, y + 119, y + 125 + step * 5, step, ref left, ref right);
#endif
            if (left || right)
                Focus(left && Hit(search));
            if (typing)
            {
                PlayerInput.WritingText = true;
                Main.instance.HandleIME();
                string s = Main.GetInputText(query, false);
                if (s != query && s.Length <= 35)
                {
                    query = s;
                    page = 0;
                    revision = -1;
                }

                Main.instance.SetIMEPanelAnchor(new Vector2(search.Left, search.Bottom + 3), 0f);
                if (Main.inputTextEnter || Main.inputTextEscape || !active)
                    Focus(false);
            }

            Box(new Rectangle(x - 3, y - 3, W + 6, H + 6), new Color(10, 16, 32, 240));
            Box(new Rectangle(x, y, W, H), new Color(19, 28, 52, 253));
            Box(new Rectangle(x, y, W, 3), mint);
            if (icon == null || icon.IsDisposed)
                using (var stream = typeof(Interface).Assembly.GetManifestResourceStream("archive.png"))
                    icon = Texture2D.FromStream(Main.instance.GraphicsDevice, stream);
            Main.spriteBatch.Draw(icon, new Rectangle(a, y + 12, 40, 32), Color.White);
            Label(Setup.T("万象匣", "Archive"), a + 50, y + 28, 1.08f, gold);
            Label(Setup.T("个人仓库  /  ", "Storage  /  ") + vault.Items.Count + Setup.T(" 格", " slots"), a + (Setup.English ? 158 : 144), y + 29, .8f, mint);
            Box(search, new Color(33, 47, 77));
            string q = query;
            while (q.Length > 1 && q.Sum(ch => ch > 127 ? 18 : 12) > search.Width - 24)
                q = q.Substring(1);
            Label(typing ? q + "|" : q == "" ? Setup.T("搜索物品名或 ID", "Name or ID") : q, b + 9, y + 28, .8f, typing ? mint : white);
            if (Button(b + side - 114, y + 12, 60, 33, Setup.T("清除", "Clear")))
            {
                query = "";
                page = 0;
                revision = -1;
            }

            if (Button(b + side - 48, y + 12, 44, 33, "X"))
            {
                Close();
                return;
            }

            int tabW = (W - 26) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
                if (Button(a + i * tabW, y + 54, tabW - 4, 30, tabs[i], i == category))
                {
                    category = i;
                    page = 0;
                    revision = -1;
                }

            if (view == null || revision != vault.Version)
            {
                view = vault.Filter(category, query);
                revision = vault.Version;
            }

            int pages = Math.Max(1, (view.Count + 49) / 50);
            if (Main.mouseX > b && PlayerInput.ScrollWheelDeltaForUI != 0)
                page -= Math.Sign(PlayerInput.ScrollWheelDeltaForUI);
            page = Math.Max(0, Math.Min(page, pages - 1));
            Label(Setup.T("背包   点击存入", "Bag   Click to store"), a, y + 102, .86f, gold);
            Label(Setup.T("仓库   点击取出", "Vault   Click to take"), b, y + 102, .86f, mint);
            Label(Setup.T("第 ", "Page ") + (page + 1) + " / " + pages + Setup.T(" 页", ""), b + side - 6, y + 102, .8f, white, 1);
            int grid = y + 119;
            for (int i = 0; i < 50; i++)
            {
                int dx = i % 10 * step, dy = i / 10 * step;
                Cell(a + dx, grid + dy, step, Main.LocalPlayer.inventory[i], i);
                int j = page * 50 + i;
                Cell(b + dx, grid + dy, step, j < view.Count ? view[j] : null, -1);
            }

            if (view.Count == 0)
                Label(vault.Items.Count == 0 ? Setup.T("点击左侧物品存入", "Click an item on the left") : Setup.T("未找到匹配物品", "No matches"), b + side / 2, grid + step * 2 + step / 2, .85f, white, .5f);
            int row = grid + 5 * step + 6;
            if (Button(a, row, side / 3 - 3, 33, Setup.T("存入同类", "Quick stack")))
                Batch(true);
            if (Button(a + side / 3 + 2, row, 2 * side / 3 - 6, 33, Setup.T("收纳背包（保留快捷栏）", "Store bag (keep hotbar)")))
                Batch(false);
            if (Button(b, row, 39, 33, "<"))
                page = Math.Max(0, page - 1);
            if (Button(b + side - 43, row, 39, 33, ">"))
                page = Math.Min(pages - 1, page + 1);
            string hint = Main.GameUpdateCount < until && status != "" ? status : Setup.T("左键整组   右键单件   " + Setup.Hotkey + " 关闭", "L stack  R one  " + Setup.Hotkey);
            if (hint.Length > 20)
                hint = hint.Substring(0, 19) + "…";
            Label(hint, b + side / 2, row + 16, side < 390 ? .69f : .79f, gold, .5f);
        }
    }
}
