using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace LiteMonitor.src.Core
{
    public static class LanguageManager
    {
        public static string CurrentLang { get; private set; } = "zh";
        public static bool IsZh => CurrentLang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

        private static Dictionary<string, string> _texts = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _fallbackTexts = new(StringComparer.OrdinalIgnoreCase);
        private static bool _fallbackLoaded = false;

        // ★★★ 1. 新增：用户自定义覆盖字典 ★★★
        private static Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, string> _displayNames = new(StringComparer.OrdinalIgnoreCase);

        private static string LangDir
        {
            get
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static bool HasLangFile(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return false;
            var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
            return File.Exists(Path.Combine(dir, $"{code}.json"));
        }

        public static string ResolveLangCode(string? langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
            {
                var culture = CultureInfo.CurrentUICulture;
                string uiName = culture.Name;

                if (uiName.StartsWith("pt", StringComparison.OrdinalIgnoreCase))
                    return HasLangFile("pt-br") ? "pt-br" : "en";
                if (uiName.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                    return "en";
                if (uiName.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                    uiName.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                    uiName.Equals("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                    uiName.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
                    return HasLangFile("zh-tw") ? "zh-tw" : "zh";
                if (uiName.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                    return "zh";

                string twoLetter = culture.TwoLetterISOLanguageName.ToLowerInvariant();
                return HasLangFile(twoLetter) ? twoLetter : "en";
            }

            string normalized = langCode.Trim().Replace('_', '-').ToLowerInvariant();
            if (normalized == "en" || normalized.StartsWith("en-"))
                return "en";
            if (normalized == "pt" || normalized == "pt-br" || normalized.StartsWith("pt-"))
                return "pt-br";
            if (normalized == "zh-tw" || normalized == "zh-hk" || normalized == "zh-mo" || normalized.StartsWith("zh-hant"))
                return "zh-tw";
            if (normalized == "zh" || normalized == "zh-cn" || normalized.StartsWith("zh-hans") || normalized.StartsWith("zh-"))
                return "zh";

            return normalized;
        }

        public static CultureInfo GetCulture()
        {
            switch (CurrentLang.ToLowerInvariant())
            {
                case "en":
                    return CultureInfo.GetCultureInfo("en-US");
                case "pt-br":
                    return CultureInfo.GetCultureInfo("pt-BR");
                case "zh":
                    return CultureInfo.GetCultureInfo("zh-CN");
                case "zh-tw":
                    return CultureInfo.GetCultureInfo("zh-TW");
                default:
                    try { return CultureInfo.GetCultureInfo(CurrentLang); }
                    catch { return CultureInfo.CurrentUICulture; }
            }
        }

        public static string GetDisplayName(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return "";
            string resolved = ResolveLangCode(code);
            if (_displayNames.TryGetValue(resolved, out var cached)) return cached;

            string? metaName = null;
            try
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "resources/lang");
                var path = Path.Combine(dir, $"{resolved}.json");
                if (File.Exists(path))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    if (doc.RootElement.TryGetProperty("Meta", out var meta) &&
                        meta.ValueKind == JsonValueKind.Object &&
                        meta.TryGetProperty("LanguageName", out var nameProp) &&
                        nameProp.ValueKind == JsonValueKind.String)
                    {
                        metaName = nameProp.GetString();
                    }
                }
            }
            catch { }

            string display = !string.IsNullOrWhiteSpace(metaName) ? metaName : resolved.ToLowerInvariant() switch
            {
                "en" => "English (en-US)",
                "pt-br" => "Português (pt-BR)",
                "zh" => "简体中文",
                "zh-tw" => "繁體中文",
                "ja" => "日本語",
                "ko" => "한국어",
                "fr" => "Français",
                "de" => "Deutsch",
                "es" => "Español",
                "ru" => "Русский",
                _ => resolved.ToUpperInvariant()
            };

            _displayNames[resolved] = display;
            return display;
        }

        public static bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return _overrides.ContainsKey(key) || _texts.ContainsKey(key);
        }

        public static void Load(string langCode)
        {
            string resolved = ResolveLangCode(langCode);

            // [优化] 如果请求的语言与当前已加载语言一致，且字典不为空，则跳过加载
            // 使用 OrdinalIgnoreCase 忽略大小写差异 (如 "zh" vs "ZH")
            if (string.Equals(CurrentLang, resolved, StringComparison.OrdinalIgnoreCase) && _texts.Count > 0)
            {
                return;
            }

            try
            {
                var path = Path.Combine(LangDir, $"{resolved}.json");
                if (!File.Exists(path) && !string.Equals(resolved, "en", StringComparison.OrdinalIgnoreCase))
                {
                    var enPath = Path.Combine(LangDir, "en.json");
                    if (File.Exists(enPath))
                    {
                        resolved = "en";
                        path = enPath;
                    }
                }

                if (!File.Exists(path))
                {
                    Console.WriteLine($"[LanguageManager] Missing lang file: {resolved}.json");
                    return;
                }
                var json = File.ReadAllText(path);
                using var doc = JsonDocument.Parse(json);
                _texts = Flatten(doc.RootElement);
                CurrentLang = resolved;

                if (string.Equals(resolved, "en", StringComparison.OrdinalIgnoreCase))
                {
                    _fallbackTexts = _texts;
                    _fallbackLoaded = true;
                }
                else
                {
                    EnsureFallbackLoaded();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LanguageManager] Load failed: {ex.Message}");
            }
        }

        private static void EnsureFallbackLoaded()
        {
            if (_fallbackLoaded) return;
            _fallbackLoaded = true;
            try
            {
                var enPath = Path.Combine(AppContext.BaseDirectory, "resources/lang", "en.json");
                if (File.Exists(enPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(enPath));
                    _fallbackTexts = Flatten(doc.RootElement);
                }
            }
            catch { }
        }

        // ★★★ 2. 新增：注入/清除覆盖的方法 ★★★
        public static void SetOverride(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (string.IsNullOrEmpty(value))
            {
                if (_overrides.ContainsKey(key)) _overrides.Remove(key);
            }
            else
            {
                _overrides[key] = value;
            }
        }

        public static void ClearOverrides() => _overrides.Clear();

        // [新增] 获取原始翻译值（这是基础逻辑）
        public static string GetOriginal(string key)
        {
            // 1. 查原始字典
            if (_texts.TryGetValue(key, out var val)) return val;

            // 2. 查英文兜底字典 (确保非英文/未完整语言包不显示裸 Key)
            EnsureFallbackLoaded();
            if (_fallbackTexts.TryGetValue(key, out var fb)) return fb;

            // 3. 没找到则回退到 Key 的后缀
            int dot = key.IndexOf('.');
            return dot >= 0 ? key[(dot + 1)..] : key;
        }
        public static string T(string key)         
        {
            // 1. 优先检查用户自定义覆盖
            if (_overrides.TryGetValue(key, out var overrideVal)) return UIUtils.Intern(overrideVal);

            // 2. 没有覆盖，就直接复用基础逻辑并驻留结果
            return UIUtils.Intern(GetOriginal(key));
        }

        // ★★★ 优化: Intern 驻留 Key 字符串，防止 Items.CPU.XXX 重复 ★★★
        private static Dictionary<string, string> Flatten(JsonElement element, string prefix = "")
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in element.EnumerateObject())
            {
                // 同样驻留 Key
                string fullKey = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
                if (prop.Value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var kv in Flatten(prop.Value, fullKey))
                        dict[kv.Key] = kv.Value;
                }
                else
                {
                    dict[UIUtils.Intern(fullKey)] = prop.Value.GetString() ?? "";
                }
            }
            return dict;
        }
    }
}