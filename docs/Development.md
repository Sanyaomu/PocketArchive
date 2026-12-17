# 编译与验证

[返回使用教程](../README.md)

## 运行范围

Windows、Steam 原版 Terraria 1.4.6.2、32 位 XNA 4 与 .NET Framework 4.8 环境。测试覆盖一台 Windows 电脑，尚未在不同电脑上实机复测。支持的 Terraria.exe SHA-256 为

```text
B328576BADF48C4247D2C841DBCE2C69F768D5E85491D21F72FC36C2D2D3BB01
```

## 从源码构建

解压项目源码，在包含 Build.ps1 的目录打开 PowerShell。用 Steam 的“浏览本地文件”找到游戏目录，替换下面的示例路径。玩家可直接使用 download 文件夹中的 ZIP。

```powershell
.\Build.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Terraria"
```

构建脚本使用系统的 Framework C# 编译器，引用本机 XNA 程序集和 Terraria.exe，输出到 `bin\PocketArchive.exe`。仅给自行编译的启动器开启大地址支持。缺少运行库时请检查原版安装。正式编译不包含 tests 文件夹的代码。

| 文件 | 作用 |
| --- | --- |
| src/Launcher.cs | 校验版本、创建独立应用程序域、连接绘制事件 |
| src/Setup.cs | Steam 库查找、语言和快捷键、备份校验、可选版本提示 |
| src/Interface.cs | 仓库绘制、按键、搜索、交互 |
| src/Vault.cs | 分类、角色临时副本、仓库流水记录、替换和恢复 |
| tests/SetupTests.cs | 启动器本地测试和示例窗口 |
| tests/Probe.cs | 仅用于隔离目录的游戏内测试 |

玩家数据采用原版的角色写入方法。仓库独立存储，保存角色前会生成待提交记录。下一次打开时可据磁盘文件和背包摘要判定部分中断情况，状态不明确时停止操作。世界存档不在该事务内。切勿只恢复一份角色文件。

## 回归测试

1. 在项目根目录执行 `.\tests\Test.ps1`。测试创建临时样本、读取本机 Steam 位置、验证备份、语言与快捷键，并在 bin 生成启动器示例图。未安装兼容构建时本机识别项可能跳过。
2. 可选游戏内测试仅限开发者。执行 `.\Build.ps1 -GameDir "你的游戏目录" -Probe`。在全新 **bin\Sandbox** 目录的 Players 和 Worlds 下分别放置可丢弃的本地角色副本 Sample.plr 和兼容的世界副本 Sample.wld。使用独立窗口化配置，关闭云端默认保存。严禁指向实际存档目录，严禁目录链接。
3. 打开 Steam，关闭其他游戏实例，运行 bin\ArchiveProbe.exe。它会主动改变测试物品和模拟点击，完成后退出。检查 bin\probe.txt 最后是否为 DONE，另存日志后再做下一轮。
4. 对同一测试副本再次运行，检查进程重启与故障恢复。在 Sandbox 放置名为 newtest 的空文件后运行第三次，可同时放一个名为 english 的空文件检查英文模式。请勿发布 bin 目录。
5. 更换游戏版本需要重新核对原版读写接口、UI 图层、字段及序列化格式。禁止只改哈希值后直接发布。

## v1.0.0 验证范围

| 验证 | 通过的检查记录 |
| --- | --- |
| 启动器、不同库路径、备份与双语控件 | 11 |
| 世界副本、打开界面、批量存取、保护收藏和快捷栏、词缀、满背包、1,210 格重读和翻页 | 20 |
| 重启恢复、角色替换前后中断、故意损坏的仓库 | 12 |
| 新角色和已有角色仓库隔离 | 10 |

游戏内共 42 条通过记录，包含每轮的环境检查。使用真实游戏和自动模拟的界面输入，未进行全流程实体键鼠、多人或云端测试。启动器的在线更新提示依赖网络和仓库可用性。程序默认不主动联网检查更新，开启后访问项目 main 分支的 VERSION 文件。

## 发行

只在 download 中放入完成测试的玩家 ZIP，内含 PocketArchive.exe、START-HERE.txt 和 LICENSE。同步更新 VERSION、README 下载链接及 SHA-256。不要上传官方程序、运行库、用户配置、存档、日志和测试截图。源码和自制图标遵循 [MIT](../LICENSE)。
