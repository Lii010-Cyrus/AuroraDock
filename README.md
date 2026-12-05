# AuroraDock／流光 Dock

**繁體中文** · [简体中文](README.zh-Hans.md) · [English](README.en.md) · [한국어](README.ko.md) · [日本語](README.ja.md)

AuroraDock v1.4.0 為 Windows 11 加上一列懸浮玻璃 Dock。你可以從 Dock 啟動、切換和還原應用程式視窗。底板帶有桌布折射、高光及陰影，列寬會隨項目數量調整，圖示下方的執行指示沿用 Windows 強調色。

[下載 v1.4.0 的 Windows x64 安裝程式](https://github.com/Lii010-Cyrus/AuroraDock/releases/download/v1.4.0/AuroraDock-1.4.0-win-x64-Setup.exe) · [發行說明與 SHA-256](https://github.com/Lii010-Cyrus/AuroraDock/releases/tag/v1.4.0)

## 動畫與實機畫面

**圖示放大、回彈與 Dock 伸縮**

![滑鼠移過圖示時，主圖示和相鄰圖示分級放大，離開後回彈。Dock 隨項目數量伸縮。](images/dock-motion.gif)

**一般視窗 → 最大化收合 → 全螢幕隱藏 → 恢復**

![Dock 在一般模式顯示完整大小，視窗最大化時收合，全螢幕時隱藏，離開後恢復。](images/dock-window-modes.gif)

畫面只保留本機 Dock 的區域。動畫由本機 Dock 的繪圖輸出錄製，Dock 在全螢幕時隱藏的那一段會留空。[一般狀態的實機截圖](images/dock-normal.png) · [滑鼠停留時的放大畫面](images/dock-hover.png)

![實機畫面中，Dock 右側顯示最小化視窗的即時縮圖。](images/dock-minimized-window.png)

## 美化桌面與控制視窗

在玻璃底板空白處或 Dock 內的「開始」圖示按右鍵，即可開啟設定。

| 想做的事 | 操作方式 |
|---|---|
| 放大或縮小圖示 | 在「圖示大小」選小、標準或大。滑鼠移到圖示上會放大主圖示及相鄰圖示，移開就會回彈。 |
| 調整動畫與位置 | 在「動畫」選標準、省電或減少動態。連接多台顯示器時，可從「顯示器」指定 Dock 的位置。 |
| 整理圖示與視窗 | 釘選及順序會反映 Windows 的設定。左鍵可啟動、切換或還原視窗。應用程式有多個視窗時，可開啟視窗選擇器。 |
| 分開顯示最小化視窗 | 開啟「顯示獨立的縮小視窗」。Windows 提供 DWM 縮圖時，最小化視窗會在右側顯示即時預覽。 |
| 視窗最大化時收合 | 預設開啟「最大化視窗時縮小 Dock」。同一顯示器的前景視窗最大化後，Dock 會縮至接近原生工作列高度。 |
| 全螢幕播放或遊戲時隱藏 | 預設開啟「全螢幕時隱藏 Dock」。偵測到覆蓋 Dock 所在顯示器的全螢幕前景視窗時，Dock 會完全隱藏。退出全螢幕、最小化或切換到其他視窗後，Dock 會依當時的視窗狀態恢復。 |
| 切換介面語言 | 從「語言」選繁體中文、简体中文、English、한국어或日本語，也可跟隨 Windows 顯示語言。所選語言會立即套用並保存。 |

應用程式的右鍵選單會在 Windows 提供時使用原生 Jump List。右鍵點擊最小化預覽會開啟原生視窗選單，Ctrl＋右鍵可叫出該應用程式的 Jump List。原生選單使用 Windows 的語言。Windows 繼續提供時間、網路、音量、電源和通知區。

**快捷鍵**　Ctrl＋Alt＋F11 開啟視窗切換器。Ctrl＋Alt＋F12 結束 Dock 並還原原生工作列。

## 安裝、更新與復原

1. 下載上方的 x64 安裝程式。預設安裝到 `%LOCALAPPDATA%\Programs\AuroraDock`，使用目前的 Windows 使用者帳戶即可執行。
2. 若要自動啟動，在安裝精靈勾選「登入 Windows 時啟動 AuroraDock」。安裝後也可在 Dock 設定切換。
3. 更新前按 Ctrl＋Alt＋F12 結束舊版。新版安裝時沿用原安裝位置，即可保留 `settings.json` 裡的偏好。

解除安裝可從 Windows 設定 → 應用程式 → 已安裝的應用程式選擇 AuroraDock。Dock 異常結束時，守護程式會嘗試還原工作列。如果工作列仍未恢復，在工作管理員重新啟動 Windows Explorer。

## 相容性與原始碼

此安裝包適用於使用原生 Explorer 的 Windows 11 Intel／AMD x64。Explorer 無法啟用工作列整合時，Dock 會以浮動啟動器模式顯示，原生工作列保持可用。無邊框全螢幕已驗證。獨佔全螢幕須由 Windows 回報狀態，各遊戲的行為可能不同。

在 x64 Windows 執行 `powershell -File .\source\Build.ps1` 可建置程式。建置安裝包時，把 Inno Setup 7 的 `ISCC.exe` 路徑傳給 `Build-Setup.ps1` 的 `-InnoCompiler`，輸出在 `dist`。原始碼與安裝腳本公開供檢視，再利用或散布請先取得作者授權。[Inno Setup](https://jrsoftware.org/inno-setup/downloads)
