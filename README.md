# FH6 网易云电台 · 一键安装版

**[下载 Windows x64 安装包](https://github.com/qurahiru/FH6-NetEaseRadio/releases/download/v1.1.0/FH6-NetEaseRadio-v1.1.0-win-x64.zip)** · [发布记录](https://github.com/qurahiru/FH6-NetEaseRadio/releases)

在 Steam 版《极限竞速：地平线 6》中听网易云音乐，显示歌名和歌手，控制切歌、播放和暂停。安装器已内置修改版 FH6 Universal Radio、后台程序、网页控制面板和默认封面，无需另下原模组。请从 Release 下载安装包，仓库的 Code → Download ZIP 用于查看源码。

## 安装

适用于 Windows 11 x64。请先安装 [网易云音乐桌面版](https://music.163.com/#/download) 和标准版 [VB-CABLE](https://vb-audio.com/Cable/)，按驱动提示重启。两者均未打包。在网易云设置中开启 SMTC，输出设备跟随系统。

1. 关闭游戏，解压安装包，运行 **NetEaseRadio.exe**。
2. 核对自动识别的 Steam 游戏目录，或点 **浏览…** 选择包含 ForzaHorizon6.exe 的文件夹。点 **一键安装 / 更新**。
3. 打开网易云，双击桌面的 **地平线6 网易云电台**。首次进入游戏时开启主播模式（Streamer Mode），关闭 Radio DJ，切到新增电台。

默认使用 External Audio、CABLE Input 和 cloudmusic.exe。全新安装时 Ctrl+F9 为上一首，Ctrl+F10 播放或暂停，Ctrl+F11 下一首。游戏运行时可打开 [本机控制面板](http://localhost:8420)。本版未签名。

## 暂停与启动检查

通过桌面快捷方式启动游戏前，启动器会检查 version.dll 和 fh6-radio/netease-pause.ini。对已识别的旧版自动备份升级，修正并保存缺失或过长的等待值，保留有效的更短设置，按 20 毫秒一档向上取整。游戏已运行时只接入音频，不替换正在使用的文件。

| 触发条件 | 默认判定时间 |
| --- | --- |
| 曾调到目标电台后确认切走或关闭 | 60 毫秒 |
| 混音通道仍连接但停止读取 | 160 毫秒 |
| 通道丢失且无法确认切台 | 保留约 3.5 秒的重建等待 |

实际听感还受游戏、客户端淡出和输出设备影响。游戏启动后在 fh6-radio/bridge.log 查找 `[external_pause] v1.1.0` 可核对加载的参数。若仍有尾音，可关闭网易云的音乐淡入淡出，并确认 Windows 音量合成器里网易云在游戏运行时输出到 CABLE Input。直接输出到耳机会绕过电台。没有歌名时检查 SMTC 和控制面板的 Media session。

## 安装位置与回退

- 游戏目录中写入 version.dll 和 fh6-radio。安装时更新网易云音源设置，保留其他常规配置。被替换的游戏目录文件备份在 FH6-NetEase-backups 中。遇到未知 version.dll 会停止，以免覆盖其他模组。
- 启动器复制到 %LOCALAPPDATA%\Programs\FH6-NetEaseRadio。退出游戏时恢复网易云原有的应用输出，不更改 Windows 默认设备。
- 回退前先关闭游戏。升级安装可将备份内的文件按相对路径复制回游戏目录。全新安装可移走本项目安装的 version.dll 和 fh6-radio，再移除桌面快捷方式和启动器目录。请保留个人配置。
- 已在临时目录测试全新安装、重复安装、升级备份、等待参数修复、冲突保护和写入失败回滚。尚未完成此版本的游戏内端到端验证。

## 来源和构建

本项目是非官方适配。原模组由 **g0ldyy 及贡献者**开发，见 [FH6 Universal Radio](https://github.com/g0ldyy/fh6-universal-radio/tree/bfaf3df3eb80e1885f849f039faaa09051d919b8)、[Nexus Mods](https://www.nexusmods.com/forzahorizon6/mods/215) 和 [GPL-3.0](LICENSE-FH6-Radio)。2026-12-14 的修改包括外部音频暂停判定、缓冲清理、启动参数记录和控制面板仅监听本机。差异见 [radio.patch](radio.patch)。Windows 音频接口参考 [EarTrumpet](https://github.com/File-New-Project/EarTrumpet)。

发布包内的 Corresponding-Source.zip 包含修改后的模组源码、依赖、前端、许可及启动器源码。解压后使用 Visual Studio 2022 x64 开发者 PowerShell（需 C++、Windows SDK、CMake 和 Ninja）依次运行以下命令。源码已应用补丁。

    cmake -S source -B build -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded
    cmake --build build
    .\build.ps1

构建脚本使用 .NET Framework 64 位 C# 编译器，将模组和资源嵌入 NetEaseRadio.exe。
