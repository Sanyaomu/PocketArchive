# PocketArchive · Windows player guide

[Download v1.0.0](https://github.com/Sanyaomu/PocketArchive/raw/refs/heads/main/download/PocketArchive-v1.0.0-Windows.zip) · [中文](../README.md) · [Development](Development.md)

Unofficial storage for one verified Windows Steam build of Terraria 1.4.6.2. Only local single-player characters are supported. No tModLoader, server, cloud character or mobile support. No game files are distributed.

**Deposits move items out of your inventory and immediately save your character.** Keep your character, world and archive backups together. Before a game update, take out anything you may need. A different game binary will be rejected.

1. Download the Windows ZIP above. If you downloaded the entire source tree, look inside its download folder for the player ZIP. Extract that inner ZIP as well.
2. Open Steam. Make sure the original game runs, then exit Terraria and leave Steam open.
3. Run PocketArchive.exe. Choose **English** in the top right. The launcher looks in configured Steam libraries. To locate the game manually, right-click Terraria in your Steam library, select Manage → Browse local files and choose Terraria.exe in the launcher using Browse.
4. Click **Back up now** and then **Open backups**. A new computer with no local saves will have nothing to back up. On the first launch with local saves the launcher creates a verified FirstRun.zip if one does not already exist. Check for updates is optional and off by default. It reads the project VERSION file on GitHub next launch. It does not install code.
5. Choose a free key (default K), click **Start game**, pick Single Player, a local character and a world. Close other menus and put down any item on your cursor. Press your selected key.
6. Try a few pieces of wood first. Click your bag on the left to deposit, the archive on the right to withdraw. Left click moves a stack, right click moves one. Save and exit, launch through PocketArchive again and verify the wood is still there.
7. **Quick stack** handles types already in storage. **Store bag** moves the ordinary inventory. Both skip favorites, the ten hotbar slots and separate coin and ammo slots. Use the tabs, localized item names or exact numeric IDs and scroll the right panel. Each page holds 50 stacks. There is no preset page limit. Memory, disk and save time are finite. Withdraw ingredients before crafting.

### Moving or restoring saves

Under Documents → My Games → Terraria keep Players, Worlds and PocketArchive together. Storage follows the character filename between worlds. Avoid renaming or reusing an old filename. A plain Steam launch will not show deposited items. Run through PocketArchive again to retrieve them.

Exit Terraria before restoring. Copy the current three folders to a safe place. Unzip a single verified snapshot from `%LOCALAPPDATA%\PocketArchive\Backups` into a temporary folder. Rename the current three directories to unused names, then put the folders from that snapshot into the Terraria save folder. Avoid merging versions. A snapshot from before the archive existed may have no PocketArchive folder. Restoring a snapshot rolls back progress. Keep all originals until you have checked the result. Do not delete pending files if a transaction was interrupted.

If you encounter an error, [open an issue](https://github.com/Sanyaomu/PocketArchive/issues) with the versions and steps. Keep private saves and identifying paths out of reports.
