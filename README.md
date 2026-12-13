# FH6 · 网易云电台启动器

在 Steam 版《极限竞速：地平线 6》中收听网易云音乐。首次双击 `NetEaseRadio.exe` 创建桌面快捷方式。以后先开网易云，再双击桌面的 **地平线6 网易云电台**。启动器会启动游戏或接入已运行的游戏，把网易云的声音送到虚拟音频线，正常退出游戏时恢复之前的输出。

## 模组来源

游戏内电台、音频采集、曲目信息和播放控制由 **g0ldyy 及贡献者**开发的 [FH6 Universal Radio](https://github.com/g0ldyy/fh6-universal-radio) 提供。原模组采用 [GPL-3.0](https://github.com/g0ldyy/fh6-universal-radio/blob/bfaf3df3eb80e1885f849f039faaa09051d919b8/LICENSE)，请从 [Nexus Mods 原发布页](https://www.nexusmods.com/forzahorizon6/mods/215) 获取。

本仓库提供独立的 Windows 启动器、源码和构建脚本。启动器只切换网易云的应用输出，不修改系统默认设备。Windows 音频接口定义参考 [EarTrumpet](https://github.com/File-New-Project/EarTrumpet)。原模组、驱动和音乐客户端需单独安装。

## 首次安装

适用于 Windows 11 x64、Steam 版 FH6 和支持系统媒体控制（SMTC）的网易云音乐桌面版。

1. 关闭游戏。从上面的 Nexus Mods 页面下载 `fh6-universal-radio.zip`，解压到 `ForzaHorizon6.exe` 所在目录。若已有其他模组的 `version.dll`，先备份并确认兼容性。已装好原模组可跳过。
2. 从 [VB-Audio 官网](https://vb-audio.com/Cable/) 下载标准版 VB-CABLE，解压后以管理员身份运行 64 位安装程序，按提示重启。确认 Windows 播放设备中出现 `CABLE Input (VB-Audio Virtual Cable)`。
3. 在本仓库点 **Code → Download ZIP**，解压到普通文件夹。启动器无需放入游戏目录。
4. 双击解压后的 `NetEaseRadio.exe`，程序会检查 Steam 的各个游戏库。核对路径，或点 **浏览…** 手动选择游戏安装目录里的 `ForzaHorizon6.exe`。点 **创建或更新桌面快捷方式**。此步骤不启动游戏，也无需先打开网易云。
5. 打开网易云音乐，在设置中开启 SMTC，输出设备选择跟随系统，播放一首歌。双击桌面的 **地平线6 网易云电台**。
6. 进入游戏音频设置，开启 **Streamer Mode（主播模式）**，关闭 **Radio DJ**，切换到模组新增的电台。
7. 游戏运行时在本机打开 [电台控制面板](http://localhost:8420)，在 Settings 启用 **External Audio**，切换到该音源并按下表选择设备。

| 控制面板选项 | 选择 | 用途 |
| --- | --- | --- |
| Capture device | CABLE Input (VB-Audio Virtual Cable) | 接收网易云声音 |
| Media session | 网易云音乐（cloudmusic.exe） | 显示歌名、歌手，控制上一首、下一首和播放暂停 |

## 日常使用

快捷方式指向 `%LOCALAPPDATA%\Programs\FH6-NetEaseRadio\NetEaseRadio.exe`，因此创建成功后可以移动解压目录。与 Steam 库匹配时通过 Steam 启动，其他手动指定的路径会直接启动所选程序。请仅选择可信的游戏文件。

移动游戏后，原路径失效时会重新打开设置窗口。更新版本或更换游戏路径时，双击新版启动器，确认路径后再次点击创建按钮即可更新同一快捷方式。
进入新增电台后，在控制面板试一下暂停和下一首，确认声音和歌名同步变化。快捷键以面板设置为准。

- **有歌名但无声**　确认 Windows 音量合成器里网易云的输出为 CABLE Input，游戏仍输出到耳机或音箱。检查电台音量和当前音源。
- **有声音但没有歌名**　在网易云播放一首歌，刷新面板，重新选择网易云的 Media session。
- **找不到电台**　核对模组安装目录、主播模式和[上游安装指南](https://github.com/g0ldyy/fh6-universal-radio#install)。

## 从源码构建（可选）

在源码目录打开 Windows PowerShell，运行 `.\build.ps1`。脚本调用 .NET Framework 64 位 C# 编译器，在同一目录生成并覆盖 `NetEaseRadio.exe`。仓库内预编译版本未签名。

预编译文件 SHA-256 为 `75309EB93E57028A44EFB477F7EA583FD9C2B0A1ED9B6693211F8D33CC4655EB`。

已在游戏外验证音频采集、曲目信息、播放控制和应用输出切换。尚未在游戏内完成端到端验证。测试使用基于[上游 bfaf3df](https://github.com/g0ldyy/fh6-universal-radio/commit/bfaf3df3eb80e1885f849f039faaa09051d919b8) 的本机构建，面板仅监听本机。上游发行版的网络监听范围和界面可能不同。
