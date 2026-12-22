# 海绵动态壁纸 2.0

轻量的 Windows 动态桌面壁纸软件：选择本地视频、GIF 或图片，将其放置在桌面图标后方，并通过通知区域托盘菜单控制。

## 功能

- 播放本地 MP4、WMV、AVI、MOV、GIF 和常见图片
- 暂停、继续、切换壁纸和退出
- 支持开机启动
- 仅加载本地文件，不包含商店、广告或后台网络服务
- 基于纯 WinForms/Win32 实现，空闲私有内存约 12 MB

## 系统要求

- Windows 10 或 Windows 11
- x64 系统
- .NET Framework 4.x（Windows 通常已自带）

## 构建

在项目根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\native-wpf\build.ps1
```

构建产物：

```text
native-wpf\dist-native\SpongeDynamicWallpaper2.exe
```

## 安装

```powershell
powershell -ExecutionPolicy Bypass -File .\native-wpf\install.ps1
```

脚本会安装到：

```text
%LOCALAPPDATA%\Programs\海绵动态壁纸2.0\
```

## 配置

- 壁纸路径：`%LOCALAPPDATA%\海绵动态壁纸2.0\wallpaper.txt`
- 优化缓存：`%LOCALAPPDATA%\海绵动态壁纸2.0\optimized\`
- 开机启动：当前用户注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`

## 来源与许可证

本项目基于 [Mini Wallpaper](https://github.com/Mirochill/mini-wallpaper) 的桌面挂载、托盘和媒体播放核心进行修改。

上游项目及本项目均采用 MIT License；完整许可证见 [LICENSE](LICENSE)，第三方来源说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
