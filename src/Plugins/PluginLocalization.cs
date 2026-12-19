using System;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.Plugins
{
    /// <summary>
    /// Helper for localizing built-in plugin metadata, inputs, outputs, and known runtime values
    /// via LanguageManager while preserving JSON template defaults when keys are absent.
    /// </summary>
    public static class PluginLocalization
    {
        private static readonly string[] WeatherConditionsOrdered =
        {
            "雷阵雨伴有冰雹",
            "强沙尘暴",
            "沙尘暴",
            "雷阵雨",
            "雨夹雪",
            "小雨",
            "中雨",
            "大雨",
            "暴雨",
            "阵雨",
            "小雪",
            "中雪",
            "大雪",
            "暴雪",
            "阵雪",
            "多云",
            "扬沙",
            "浮尘",
            "冰雹",
            "晴",
            "阴",
            "雾",
            "霾"
        };

        public static string GetTemplateName(PluginTemplate tmpl)
        {
            if (tmpl == null) return "";
            string key = $"Plugins.{tmpl.Id}.Name";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : (tmpl.Meta?.Name ?? tmpl.Id);
        }

        public static string GetTemplateDesc(PluginTemplate tmpl)
        {
            if (tmpl == null) return "";
            string key = $"Plugins.{tmpl.Id}.Desc";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : (tmpl.Meta?.Description ?? "");
        }

        public static string GetInputLabel(string tmplId, PluginInput input)
        {
            if (input == null) return "";
            string key = $"Plugins.{tmplId}.Inputs.{input.Key}.Label";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : input.Label;
        }

        public static string GetInputPlaceholder(string tmplId, PluginInput input)
        {
            if (input == null) return "";
            string key = $"Plugins.{tmplId}.Inputs.{input.Key}.Placeholder";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : input.Placeholder;
        }

        public static string GetInputOptionLabel(string tmplId, string inputKey, PluginInputOption opt)
        {
            if (opt == null) return "";
            string key = $"Plugins.{tmplId}.Inputs.{inputKey}.Options.{opt.Value}";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : opt.Label;
        }

        public static string GetOutputLabel(PluginTemplate tmpl, PluginOutput output)
        {
            if (tmpl == null || output == null) return "";
            string key = $"Plugins.{tmpl.Id}.Outputs.{output.Key}.Label";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : output.Label;
        }

        public static string GetOutputShortLabel(PluginTemplate tmpl, PluginOutput output)
        {
            if (tmpl == null || output == null) return "";
            string key = $"Plugins.{tmpl.Id}.Outputs.{output.Key}.ShortLabel";
            return LanguageManager.TryGet(key, out var val) && !string.IsNullOrEmpty(val)
                ? val
                : output.ShortLabel;
        }

        public static string GetOutputUnit(PluginTemplate tmpl, PluginOutput output)
        {
            if (tmpl == null || output == null) return "";
            string key = $"Plugins.{tmpl.Id}.Outputs.{output.Key}.Unit";
            return LanguageManager.TryGet(key, out var val)
                ? val
                : output.Unit;
        }

        public static string GetDevGuideUrl()
        {
            if (LanguageManager.CurrentLang.Equals("pt-br", StringComparison.OrdinalIgnoreCase))
                return "https://github.com/Diorser/LiteMonitor/blob/master/docs/pt-BR/PLUGIN_DEV_GUIDE.md";
            if (!LanguageManager.IsZh)
                return "https://github.com/Diorser/LiteMonitor/blob/master/docs/en-US/PLUGIN_DEV_GUIDE.md";
            return "https://github.com/Diorser/LiteMonitor/blob/master/resources/plugins/PLUGIN_DEV_GUIDE.md";
        }

        public static string TranslateRuntimeValue(string tmplId, string outputKey, string val)
        {
            if (string.IsNullOrEmpty(val) || LanguageManager.IsZh) return val;

            if (string.Equals(tmplId, "Weather", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(outputKey, "temp", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var token in WeatherConditionsOrdered)
                {
                    if (!val.Contains(token, StringComparison.Ordinal)) continue;

                    string lookupToken = token == "冰雹" && !LanguageManager.HasKey("Plugins.Weather.Conditions.冰雹")
                        ? "雷阵雨伴有冰雹"
                        : token;

                    string key = $"Plugins.Weather.Conditions.{lookupToken}";
                    if (LanguageManager.TryGet(key, out var localized) && !string.IsNullOrEmpty(localized))
                    {
                        return val.Replace(token, localized, StringComparison.Ordinal);
                    }
                    break;
                }
            }

            return val;
        }
    }
}
