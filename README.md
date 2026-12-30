# EdifierControl

English | [Русский](README.ru.md) | [简体中文](README.zh-CN.md)

Windows app for EDIFIER W820NB Plus headphones.

support me on boosty - boosty.to/superminer1999

## Run

`bin\EdifierControl.exe`

Build: `powershell -File build.ps1`

The interface language is English by default. Use the menu in the top-right corner to switch to Simplified Chinese or Russian.

## What it does

- Connects to the headphone control channel over RFCOMM without Qt.
- Controls ANC, Game/Music/Spatial mode, equalizer, name, battery, and media keys.
- The Games profile enables Game mode and keeps stereo output.
- The Music profile enables Music mode and keeps stereo output.
- Turns Hands-Free off so Discord does not open the headphone microphone and drop audio quality.
- Sets the default input to the Realtek jack microphone.

## Discord

After applying a profile, select in Discord:

- input: Microphone (Realtek(R) Audio)
- output: Headphones (EDIFIER W820NB Plus Stereo)

The **Set up Discord and microphone** button locks the Realtek input and Stereo output. If Discord switches back to experimental, the device list should still show Realtek because Hands-Free is hidden.

## Bluetooth driver

The Bluetooth section reports the adapter, driver version, and power-saving state. A driver update is recommended only when the adapter has an error, the driver version cannot be read, or a known MediaTek/RZ616 driver is outdated. The driver button opens the adapter vendor page when it can be identified, otherwise Windows Update.

## Logs

The program writes a local log from startup to:

`%APPDATA%\EdifierControl\logs\edifiercontrol-YYYYMMDD.log`

Logs stay on the computer and are never sent automatically. If the program crashes, already written lines remain in that folder. Use **Open log folder**, **Copy diagnostic report**, or **Save log as...** and attach the file to a GitHub issue if you want to share it. Bluetooth addresses in the log are masked.

## LDAC

Stock Windows 10 Bluetooth sends SBC to these headphones. LDAC needs a separate driver and is not included in this version.
