# ClearIsland · 灵动岛

Windows 10 / 11 x64 桌面小工具，支持四边吸附、可拖动卡片、天气、系统监控、消息提示、游戏模式和同步歌词。

## 安装

1. [下载 Windows x64 安装包](https://github.com/kuduoyukiko/ClearIsland/releases/download/v2026.12.25.1/ClearIsland-2026.12.25.1-x64.exe)。
2. 如果正在使用便携版，先从托盘退出灵动岛。
3. 双击安装包，选择安装位置。默认创建桌面快捷方式。
4. 如需卸载，在 Windows 设置的“应用”中找到灵动岛。

## 2026.12.25.1

- 媒体卡片增加上一首、播放或暂停、下一首。部分播放器使用系统媒体键，同时运行多个播放器时由系统决定响应对象。
- 歌词背后显示默认输出设备的实时频谱，暂停和游戏模式下停止采样。
- 拖动或缩放卡片时，其他卡片会自动避让，已组合的卡片一起移动。
- 新增网易云音乐适配。可见时在本机识别播放栏时间，最小化后按最近位置和播放状态推算，恢复窗口后校准。QQ 音乐、酷狗、酷我和 Spotify 的备用识别规则仅通过样本测试。

支持从 Mineradio 读取歌曲和进度。开启在线匹配后，会使用歌曲信息查询同步歌词。歌词显示取决于播放器提供的信息和歌词库收录情况。

安装包未签名。可在 PowerShell 中运行 `Get-FileHash .\ClearIsland-2026.12.25.1-x64.exe` 核对 SHA-256。

`F702DBBE08157ACC87D1C4595E1197C1B670D19AEAFB26891FD0E3991FAD400A`

## 从源码构建

在 Windows x64 上安装 .NET Framework 4.8 和 Windows 10/11 SDK。构建脚本默认使用 10.0.26100.0 版 Windows.winmd，如使用其他版本，请按实际路径修改 build.ps1 中的 $meta。

在仓库根目录运行 PowerShell 命令 `powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`，成功后生成 `灵动岛新版.exe`。可在单独目录运行 `.\灵动岛新版.exe --qa` 执行内置界面测试，测试会生成截图和日志。

制作安装包时，将生成的程序复制为根目录下的 `灵动岛桌面版.exe`。另行获取 [Inno Setup 简体中文翻译](https://github.com/kira-96/Inno-Setup-Chinese-Simplified-Translation) 的 ChineseSimplified.isl 放在 installer 目录，用 Inno Setup 6.7.3 编译 installer/Island.iss。

## 数据来源

城市索引 cities.bin 由 cities.py 选取地名、坐标和人口数据后转换成二进制格式。数据来自 [GeoNames](https://www.geonames.org/)（通过 geonamescache 3.0.2 获取），按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 提供。重新生成时将对应的 wheel 文件单独放进 data-tools 目录后运行 cities.py。

## 许可证

ClearIsland 的原创代码采用 [MIT 许可证](LICENSE)。版权归 kuduoyukiko 所有。

城市索引 `cities.bin` 中的 GeoNames 数据单独适用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)，详见上方“数据来源”。
