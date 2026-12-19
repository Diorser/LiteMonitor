using System;
using System.Text;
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

        private static readonly string[] WeatherConnectorsOrdered =
        {
            "伴有",
            "转",
            "间",
            "到",
            "夹"
        };

        private static bool ContainsCjk(string text)
        {
            foreach (char c in text)
            {
                if (c >= '\u4e00' && c <= '\u9fff') return true;
            }
            return false;
        }

        private static string GetConnectorReplacement(string connector)
        {
            string key = $"Plugins.Weather.Connectors.{connector}";
            if (LanguageManager.TryGet(key, out var localized) && !string.IsNullOrEmpty(localized))
                return localized;

            return connector switch
            {
                "转" => " to ",
                "间" => " / ",
                "到" => " to ",
                "伴有" => " w/ ",
                "夹" => " w/ ",
                _ => " "
            };
        }

        public static string TranslateRuntimeValue(string tmplId, string outputKey, string val)
        {
            if (string.IsNullOrEmpty(val) || LanguageManager.IsZh) return val;

            if (string.Equals(tmplId, "Weather", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(outputKey, "temp", StringComparison.OrdinalIgnoreCase))
            {
                if (!ContainsCjk(val)) return val;

                var sb = new StringBuilder(val.Length * 2);
                int i = 0;
                bool changed = false;

                while (i < val.Length)
                {
                    bool matched = false;

                    // Handle compound intensity ranges like "小到中雨", "中到大雨", "大到暴雨", "小到中雪", "中到大雪", "大到暴雪"
                    if (i + 4 <= val.Length && val[i + 1] == '到' &&
                        (val[i] == '小' || val[i] == '中' || val[i] == '大') &&
                        (val[i + 3] == '雨' || val[i + 3] == '雪'))
                    {
                        string firstCond = $"{val[i]}{val[i + 3]}";
                        string secondCond = val.Substring(i + 2, 2);
                        string firstKey = $"Plugins.Weather.Conditions.{firstCond}";
                        string secondKey = $"Plugins.Weather.Conditions.{secondCond}";
                        if (LanguageManager.TryGet(firstKey, out var firstLoc) && !string.IsNullOrEmpty(firstLoc) &&
                            LanguageManager.TryGet(secondKey, out var secondLoc) && !string.IsNullOrEmpty(secondLoc))
                        {
                            sb.Append(firstLoc);
                            sb.Append(GetConnectorReplacement("到"));
                            sb.Append(secondLoc);
                            i += 4;
                            matched = true;
                            changed = true;
                            continue;
                        }
                    }

                    foreach (var token in WeatherConditionsOrdered)
                    {
                        if (i + token.Length > val.Length) continue;
                        if (string.CompareOrdinal(val, i, token, 0, token.Length) != 0) continue;

                        string lookupToken = token == "冰雹" && !LanguageManager.HasKey("Plugins.Weather.Conditions.冰雹")
                            ? "雷阵雨伴有冰雹"
                            : token;

                        string key = $"Plugins.Weather.Conditions.{lookupToken}";
                        if (LanguageManager.TryGet(key, out var localized) && !string.IsNullOrEmpty(localized))
                        {
                            sb.Append(localized);
                            i += token.Length;
                            matched = true;
                            changed = true;
                            break;
                        }
                    }

                    if (matched) continue;

                    foreach (var conn in WeatherConnectorsOrdered)
                    {
                        if (i + conn.Length > val.Length) continue;
                        if (string.CompareOrdinal(val, i, conn, 0, conn.Length) != 0) continue;

                        string rep = GetConnectorReplacement(conn);
                        if (sb.Length > 0 && sb[sb.Length - 1] == ' ' && rep.StartsWith(" "))
                            sb.Append(rep, 1, rep.Length - 1);
                        else
                            sb.Append(rep);

                        i += conn.Length;
                        if (rep.EndsWith(" ") && i < val.Length && val[i] == ' ')
                            i++;

                        matched = true;
                        changed = true;
                        break;
                    }

                    if (!matched)
                    {
                        sb.Append(val[i]);
                        i++;
                    }
                }

                return changed ? sb.ToString() : val;
            }

            return val;
        }
    }
}
