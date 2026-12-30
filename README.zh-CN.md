# EdifierControl

[English](README.md) | [Русский](README.ru.md) | 简体中文

适用于 Windows 和 EDIFIER W820NB Plus 耳机的程序。

## 运行

`bin\EdifierControl.exe`

构建：`powershell -File build.ps1`

界面默认语言为英语。可用右上角菜单切换到简体中文或俄语。

## 功能

- 通过 RFCOMM 连接耳机控制通道，不依赖 Qt。
- 控制降噪、游戏/音乐/空间音效模式、均衡器、名称、电量和媒体键。
- “游戏”配置会启用游戏模式并保持立体声输出。
- “音乐”配置会启用音乐模式并保持立体声输出。
- 关闭 Hands-Free，避免 Discord 打开耳机麦克风并降低音质。
- 将默认输入设为 Realtek 插孔麦克风。

## Discord

应用配置后，请在 Discord 中选择：

- 输入：Microphone (Realtek(R) Audio)
- 输出：Headphones (EDIFIER W820NB Plus Stereo)

**设置 Discord 和麦克风** 按钮会锁定 Realtek 输入和 Stereo 输出。如果 Discord 自行改回 experimental，设备列表仍应显示 Realtek，因为 Hands-Free 已被隐藏。

## 蓝牙驱动程序

蓝牙区域会显示适配器、驱动程序版本和节能状态。仅在适配器出错、无法读取驱动程序版本，或已知的 MediaTek/RZ616 驱动程序过旧时，才建议更新。驱动程序按钮会在能够识别时打开适配器厂商页面，否则打开 Windows 更新。

## 日志

程序从启动开始将本地日志写入：

`%APPDATA%\EdifierControl\logs\edifiercontrol-YYYYMMDD.log`

日志只保存在这台电脑上，不会自动发送。如果程序崩溃，已经写入的内容仍会留在该文件夹中。如需提交到 GitHub issue，可使用 **打开日志文件夹**、**复制诊断报告** 或 **日志另存为...**。日志中的蓝牙地址会被遮盖。

## LDAC

Windows 10 自带蓝牙会向这些耳机传输 SBC。LDAC 需要单独的驱动程序，本版本不包含该功能。
