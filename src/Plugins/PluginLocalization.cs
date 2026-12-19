using System;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.Plugins
{
    public static class PluginLocalization
    {
        private static readonly string[] WeatherConditionsLongestFirst =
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

        public static string GetName(PluginTemplate tmpl)
        {
            if (tmpl == null) return "";
            if (LanguageManager.TryGet($"Plugins.{tmpl.Id}.Name", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return tmpl.Meta?.Name ?? tmpl.Id;
        }

        public static string GetDescription(PluginTemplate tmpl)
        {
            if (tmpl == null) return "";
            if (LanguageManager.TryGet($"Plugins.{tmpl.Id}.Desc", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return tmpl.Meta?.Description ?? "";
        }

        public static string GetInputLabel(string templateId, PluginInput input)
        {
            if (input == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Inputs.{input.Key}.Label", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return input.Label;
        }

        public static string GetInputPlaceholder(string templateId, PluginInput input)
        {
            if (input == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Inputs.{input.Key}.Placeholder", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return input.Placeholder;
        }

        public static string GetInputOptionLabel(string templateId, string inputKey, PluginInputOption opt)
        {
            if (opt == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Inputs.{inputKey}.Options.{opt.Value}", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return opt.Label;
        }

        public static string GetOutputLabel(string templateId, PluginOutput output)
        {
            if (output == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Outputs.{output.Key}.Label", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return output.Label;
        }

        public static string GetOutputShortLabel(string templateId, PluginOutput output)
        {
            if (output == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Outputs.{output.Key}.ShortLabel", out var val) && !string.IsNullOrEmpty(val))
                return val;
            return output.ShortLabel;
        }

        public static string GetOutputUnit(string templateId, PluginOutput output)
        {
            if (output == null) return "";
            if (LanguageManager.TryGet($"Plugins.{templateId}.Outputs.{output.Key}.Unit", out var val))
                return val;
            return output.Unit;
        }

        public static string GetDevGuideUrl()
        {
            if (LanguageManager.CurrentLang.Equals("pt-br", StringComparison.OrdinalIgnoreCase))
                return "https://github.com/Diorser/LiteMonitor/blob/master/docs/pt-BR/PLUGIN_DEV_GUIDE.md";
            if (!LanguageManager.IsZh)
                return "https://github.com/Diorser/LiteMonitor/blob/master/docs/en-US/PLUGIN_DEV_GUIDE.md";
            return "https://github.com/Diorser/LiteMonitor/blob/master/resources/plugins/PLUGIN_DEV_GUIDE.md";
        }

        public static string TranslateRuntimeValue(string templateId, string outputKey, string val)
        {
            if (LanguageManager.IsZh || string.IsNullOrEmpty(val)) return val;

            if (templateId.Equals("Weather", StringComparison.OrdinalIgnoreCase) &&
                outputKey.Equals("temp", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cond in WeatherConditionsLongestFirst)
                {
                    if (!val.Contains(cond, StringComparison.Ordinal)) continue;

                    string lookupKey = cond == "冰雹"
                        ? "Plugins.Weather.Conditions.雷阵雨伴有冰雹"
                        : $"Plugins.Weather.Conditions.{cond}";

                    if (LanguageManager.TryGet(lookupKey, out var localized) && !string.IsNullOrEmpty(localized))
                    {
                        return val.Replace(cond, localized, StringComparison.Ordinal);
                    }
                    break;
                }
            }

            return val;
        }
    }
}
