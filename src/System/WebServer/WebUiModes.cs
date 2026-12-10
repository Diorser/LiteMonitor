using System;

namespace LiteMonitor.src.WebServer
{
    /// <summary>
    /// 网页版界面模式：perf = 任务管理器「性能」风格，classic = 原版看板。
    /// </summary>
    public static class WebUiModes
    {
        public const string Perf = "perf";
        public const string Classic = "classic";

        public static string Normalize(string? mode)
            => string.Equals(mode, Classic, StringComparison.OrdinalIgnoreCase) ? Classic : Perf;
    }
}
