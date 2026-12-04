# AuroraDock／流光 Dock

[繁體中文](README.md) | [English](README.en.md)

AuroraDock（流光 Dock）v1.3.0 是為 Windows 11 設計的使用者層級應用程式啟動器。它提供懸浮玻璃 Dock，協助啟動、釘選及切換應用程式視窗，並與 Windows 工作列及 Explorer 整合。

## 實機畫面

**一般狀態**

![一般狀態下的流光 Dock](images/dock-normal.png)

**有最小化視窗**

![流光 Dock 右側顯示最小化視窗的即時縮圖](images/dock-minimized-window.png)

## 功能

- 玻璃懸浮列有折射、高光及陰影，寬度依內容調整。滑鼠停在圖示上時，主圖示與兩側圖示會分級放大並自然回彈。執行狀態指示沿用 Windows 強調色。
- 左鍵可啟動應用程式、切換或還原視窗。多視窗應用程式可開啟視窗選擇器。
- 釘選項目及順序會反映 Windows 的釘選狀態。Windows 有提供 Jump List 時，應用程式右鍵選單會使用 Windows 原生選單。
- 縮小的視窗可在 DWM 提供縮圖時顯示即時預覽。預覽右鍵會開啟原生視窗選單，按住 Ctrl 再右鍵可開啟應用程式的 Jump List。原生功能無法使用時會顯示替代選單。
- Dock 會偵測前景最大化視窗或無邊框全螢幕視窗，將列高收合至 Windows 工作列高度，並在視窗狀態解除後恢復。
- Windows 原生時間、網路、音量、電源及通知區仍由 Windows 提供。
- Ctrl+Alt+F11 開啟鍵盤視窗切換器。Ctrl+Alt+F12 結束 AuroraDock 並還原工作列。
- Dock 自有選單依 Windows 顯示語言呈現繁體中文或英文。原生選單沿用 Windows 的顯示語言。

若 Explorer 的應用程式區域無法安全整合，v1.3.0 會保留 Windows 工作列並以浮動啟動器模式運作。重新啟動後，Explorer 整合狀態可再次生效。

## 下載與安裝

1. 前往最新版本頁面，下載 `AuroraDock-1.3.0-win-x64-Setup.exe`。[前往最新版本下載](https://github.com/Lii010-Cyrus/AuroraDock/releases/latest)
2. 執行安裝程式。它會以目前使用者帳戶安裝，無需系統管理員權限。預設位置為 `%LOCALAPPDATA%\Programs\AuroraDock`，並建立開始功能表捷徑。
3. 若想在登入時自動啟動，可勾選「登入 Windows 時啟動 AuroraDock」。之後也能在 Dock 設定調整。安裝後可在精靈中啟動，或從 Windows 開始功能表開啟 AuroraDock。

在支援的 Windows 11 環境中不需另外安裝執行階段，也不依賴 A 槽。

安裝程式目前未簽署。發行說明列有可核對下載檔案的 SHA-256 雜湊值。[查看發行說明與 SHA-256](https://github.com/Lii010-Cyrus/AuroraDock/releases/latest)

## 設定與常用操作

在玻璃底板空白處或 Dock 內的「開始」圖示按右鍵，即可調整圖示大小、動畫、顯示器、最小化縮圖與自動收合。

| 操作 | 步驟 |
|---|---|
| 切換視窗 | 按 Ctrl+Alt+F11 開啟鍵盤切換器，或左鍵點擊 Dock 圖示。 |
| 開啟設定 | 在玻璃底板空白處或 Dock 內的「開始」圖示按右鍵。 |
| 更新 | 先按 Ctrl+Alt+F12 結束 AuroraDock，再執行新版安裝程式並沿用原有安裝位置。`settings.json` 介面偏好會保留。 |
| 解除安裝 | 先結束 Dock，再前往 Windows 設定 → 應用程式 → 已安裝的應用程式 → AuroraDock。程式和捷徑會移除，介面偏好與 Windows 工作列釘選仍可供下次使用。 |
| 復原工作列 | Dock 異常結束時，保護機制會嘗試還原原生工作列。若工作階段仍異常，請在工作管理員重新啟動 Windows Explorer。仍未恢復時，正常重新啟動 Windows。 |

## 相容範圍

- 目標平台為使用原生 Explorer 的 Windows 11 Intel／AMD x64。
- 實機測試環境為 Windows 11 25H2 x64。ARM64 與 Windows 10 不在本安裝包的支援範圍內。替代 Shell 和獨佔全螢幕模式尚未驗證。
- 若 Explorer 整合無法安全啟用，Dock 會保留原生工作列並退回浮動啟動器模式。

## 原始碼

原始碼與安裝腳本皆可檢視。目前儲存庫尚未附加原始碼再利用或散布授權。[AuroraDock GitHub 儲存庫](https://github.com/Lii010-Cyrus/AuroraDock)

建置程式可在 x64 Windows 執行 `powershell -File .\source\Build.ps1`。建置安裝檔時，提供 Inno Setup 7 的 `ISCC.exe` 路徑給 `Build-Setup.ps1` 的 `-InnoCompiler` 參數，輸出位於 `dist`。[Inno Setup](https://jrsoftware.org/inno-setup/downloads)
