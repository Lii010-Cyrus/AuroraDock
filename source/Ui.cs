using System;
using System.Collections.Generic;
using System.Globalization;

namespace AuroraDock
{
    internal enum UiMessage
    {
        Product, MoreItems, Start, TaskView, Settings, RestoreNamedWindow, RestoreWindow,
        CloseWindow, MinimizeWindow, Open, OpenNewWindow, ManagePins, IconSize, Small, Standard, Large,
        Animation, PowerSaving, ReducedMotion, Display, PrimaryDisplay, DisplayPrefix,
        SeparateMinimized, CompactMaximized, HideFullscreen, StartAtSignIn, RestoreTaskbar,
        Language, SystemLanguage, FileExplorer, OperationFailed, StartupFailed, RenderBufferFailed
    }

    internal enum UiLanguage { English, TraditionalChinese, SimplifiedChinese, Korean, Japanese }

    internal sealed class LanguageChoice
    {
        internal readonly string Code, NativeName;
        internal readonly UiLanguage Language;

        internal LanguageChoice(string code, string nativeName, UiLanguage language)
        {
            Code = code;
            NativeName = nativeName;
            Language = language;
        }
    }

    internal static class Ui
    {
        internal static readonly IReadOnlyList<LanguageChoice> Languages = Array.AsReadOnly(new[]
        {
            new LanguageChoice("en", "English", UiLanguage.English),
            new LanguageChoice("zh-Hant", "繁體中文", UiLanguage.TraditionalChinese),
            new LanguageChoice("zh-Hans", "简体中文", UiLanguage.SimplifiedChinese),
            new LanguageChoice("ko", "한국어", UiLanguage.Korean),
            new LanguageChoice("ja", "日本語", UiLanguage.Japanese)
        });

        // English, Traditional Chinese, Simplified Chinese, Korean, Japanese.
        private static readonly Dictionary<UiMessage, string[]> Messages = new Dictionary<UiMessage, string[]>
        {
            { UiMessage.Product, new[] { "AuroraDock", "流光 Dock", "流光 Dock", "AuroraDock", "AuroraDock" } },
            { UiMessage.MoreItems, new[] { "More items ({0})", "更多項目（{0}）", "更多项目（{0}）", "항목 더 보기 ({0})", "その他の項目（{0}）" } },
            { UiMessage.Start, new[] { "Start", "開始", "开始", "시작", "スタート" } },
            { UiMessage.TaskView, new[] { "Task view", "工作檢視", "任务视图", "작업 보기", "タスク ビュー" } },
            { UiMessage.Settings, new[] { "Dock settings", "Dock 設定", "Dock 设置", "Dock 설정", "Dock の設定" } },
            { UiMessage.RestoreNamedWindow, new[] { "Restore {0}", "還原 {0}", "还原 {0}", "{0} 복원", "{0} を元に戻す" } },
            { UiMessage.RestoreWindow, new[] { "Restore window", "還原視窗", "还原窗口", "창 복원", "ウィンドウを元に戻す" } },
            { UiMessage.CloseWindow, new[] { "Close window", "關閉視窗", "关闭窗口", "창 닫기", "ウィンドウを閉じる" } },
            { UiMessage.MinimizeWindow, new[] { "Minimize window", "縮小視窗", "最小化窗口", "창 최소화", "ウィンドウを最小化" } },
            { UiMessage.Open, new[] { "Open", "開啟", "打开", "열기", "開く" } },
            { UiMessage.OpenNewWindow, new[] { "Open new window", "開啟新視窗", "打开新窗口", "새 창 열기", "新しいウィンドウを開く" } },
            { UiMessage.ManagePins, new[] { "Manage Windows pins in Start…", "在「開始」管理 Windows 釘選…", "在“开始”中管理 Windows 固定项…", "시작 메뉴에서 Windows 고정 항목 관리…", "スタートで Windows のピン留めを管理…" } },
            { UiMessage.IconSize, new[] { "Icon size", "圖示大小", "图标大小", "아이콘 크기", "アイコンのサイズ" } },
            { UiMessage.Small, new[] { "Small", "小", "小", "작게", "小" } },
            { UiMessage.Standard, new[] { "Standard", "標準", "标准", "표준", "標準" } },
            { UiMessage.Large, new[] { "Large", "大", "大", "크게", "大" } },
            { UiMessage.Animation, new[] { "Animation", "動畫", "动画", "애니메이션", "アニメーション" } },
            { UiMessage.PowerSaving, new[] { "Power saving", "省電", "节能", "절전", "省電力" } },
            { UiMessage.ReducedMotion, new[] { "Reduced motion", "減少動態", "减少动态效果", "움직임 줄이기", "動きを抑える" } },
            { UiMessage.Display, new[] { "Display", "顯示器", "显示器", "디스플레이", "ディスプレイ" } },
            { UiMessage.PrimaryDisplay, new[] { "Primary display", "主要顯示器", "主显示器", "주 디스플레이", "メイン ディスプレイ" } },
            { UiMessage.DisplayPrefix, new[] { "Display ", "顯示器 ", "显示器 ", "디스플레이 ", "ディスプレイ " } },
            { UiMessage.SeparateMinimized, new[] { "Show minimized windows separately", "顯示獨立的縮小視窗", "单独显示最小化窗口", "최소화된 창을 별도로 표시", "最小化したウィンドウを個別に表示" } },
            { UiMessage.CompactMaximized, new[] { "Compact Dock for maximized windows", "最大化視窗時縮小 Dock", "窗口最大化时缩小 Dock", "창이 최대화되면 Dock 축소", "ウィンドウの最大化時に Dock を縮小" } },
            { UiMessage.HideFullscreen, new[] { "Hide Dock in fullscreen", "全螢幕時隱藏 Dock", "全屏时隐藏 Dock", "전체 화면에서 Dock 숨기기", "全画面表示中に Dock を隠す" } },
            { UiMessage.StartAtSignIn, new[] { "Start at Windows sign-in", "登入 Windows 時啟動", "登录 Windows 时启动", "Windows 로그인 시 시작", "Windows にサインインしたときに起動" } },
            { UiMessage.RestoreTaskbar, new[] { "Restore Windows taskbar and quit", "切回 Windows 工作列並結束 Dock", "恢复 Windows 任务栏并退出 Dock", "Windows 작업 표시줄을 복원하고 종료", "Windows のタスクバーを復元して終了" } },
            { UiMessage.Language, new[] { "Language", "語言", "语言", "언어", "言語" } },
            { UiMessage.SystemLanguage, new[] { "Follow Windows display language", "跟隨 Windows 顯示語言", "跟随 Windows 显示语言", "Windows 표시 언어 따르기", "Windows の表示言語に従う" } },
            { UiMessage.FileExplorer, new[] { "File Explorer", "檔案總管", "文件资源管理器", "파일 탐색기", "エクスプローラー" } },
            { UiMessage.OperationFailed, new[] { "The action could not be completed. Check that the app, shortcut, and install path are accessible.", "操作無法完成。請確認程式、捷徑及安裝路徑可以存取。", "无法完成操作。请确认可以访问程序、快捷方式和安装路径。", "작업을 완료할 수 없습니다. 앱, 바로 가기와 설치 경로에 액세스할 수 있는지 확인하세요.", "操作を完了できませんでした。アプリ、ショートカット、インストール先にアクセスできるか確認してください。" } },
            { UiMessage.StartupFailed, new[] { "AuroraDock could not start or has stopped.", "流光 Dock 無法啟動或已停止。", "流光 Dock 无法启动或已停止。", "AuroraDock을 시작할 수 없거나 실행이 중지되었습니다.", "AuroraDock を起動できないか、動作が停止しました。" } },
            { UiMessage.RenderBufferFailed, new[] { "Could not allocate the Dock drawing buffer.", "無法配置 Dock 的繪圖緩衝區。", "无法分配 Dock 的绘图缓冲区。", "Dock 그리기 버퍼를 할당하지 못했습니다.", "Dock の描画バッファーを確保できませんでした。" } }
        };

        private static UiLanguage current = ResolveLanguage(null, CultureInfo.CurrentUICulture);

        internal static string NormalizeLanguage(string code)
        {
            foreach (LanguageChoice language in Languages)
                if (String.Equals(code, language.Code, StringComparison.OrdinalIgnoreCase)) return language.Code;
            return null;
        }

        internal static UiLanguage ResolveLanguage(string code, CultureInfo system)
        {
            foreach (LanguageChoice language in Languages)
                if (String.Equals(code, language.Code, StringComparison.OrdinalIgnoreCase)) return language.Language;

            switch (system.TwoLetterISOLanguageName)
            {
                case "ko": return UiLanguage.Korean;
                case "ja": return UiLanguage.Japanese;
                case "zh":
                    for (CultureInfo culture = system; culture.Name.Length != 0; culture = culture.Parent)
                        if (String.Equals(culture.Name, "zh-Hans", StringComparison.OrdinalIgnoreCase)) return UiLanguage.SimplifiedChinese;
                    return UiLanguage.TraditionalChinese;
                default: return UiLanguage.English;
            }
        }

        internal static bool UseLanguage(string code)
        {
            UiLanguage language = ResolveLanguage(code, CultureInfo.CurrentUICulture);
            if (language == current) return false;
            current = language;
            return true;
        }

        internal static string Text(UiMessage message) { return Messages[message][(int)current]; }

        internal static bool IsFileExplorerName(string name)
        {
            foreach (string translated in Messages[UiMessage.FileExplorer])
                if (String.Equals(name, translated, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static string Product { get { return Text(UiMessage.Product); } }
    }
}
