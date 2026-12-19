using System;
using System.Drawing;
using System.Linq; // 需要 Linq 来查询 Config
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices.InfoService; // [New] For Plugin Color Override

namespace LiteMonitor
{
    public enum MetricRenderStyle
    {
        StandardBar, 
        TwoColumn,   
        TextOnly     
    }

    public class MetricItem
    {
        // [新增] 绑定原始配置对象，实现动态 Label
        public MonitorItemConfig BoundConfig { get; set; }

        private string _key = "";
        
        // [Optimization] 缓存 InfoService 查找键与指标元数据
        private string? _dashColorKey;
        private string? _dashSubKey;
        private MetricType _metricType = MetricType.Unknown;
        private bool _isBat;
        private const string PluginPrefix = "DASH.";

        internal string? DashSubKey => _dashSubKey;

        public string Key 
        { 
            get => _key;
            set 
            {
                _key = UIUtils.Intern(value);
                _metricType = MetricUtils.GetType(_key);
                _isBat = _key.StartsWith("BAT", StringComparison.OrdinalIgnoreCase);

                // 预计算查找键
                if (_key.StartsWith(PluginPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    _dashColorKey = UIUtils.Intern(string.Concat(_key.AsSpan(PluginPrefix.Length), ".Color".AsSpan()));
                    _dashSubKey = _key.StartsWith(PluginPrefix, StringComparison.Ordinal)
                        ? UIUtils.Intern(_key.Substring(PluginPrefix.Length))
                        : null;
                }
                else
                {
                    _dashColorKey = null;
                    _dashSubKey = null;
                }
            } 
        }

        private string _label = "";
        public string Label 
        {
            get 
            {
                // [Refactor] 使用统一的 Label 解析器
                string labelResolved = MetricLabelResolver.ResolveLabel(BoundConfig);
                if (!string.IsNullOrEmpty(labelResolved)) return labelResolved;

                return _label;
            }
            set => _label = UIUtils.Intern(value);
        }
        
        private string _shortLabel = "";
        public string ShortLabel 
        {
            get 
            {
                // [Refactor] 使用统一的 Label 解析器
                string shortResolved = MetricLabelResolver.ResolveShortLabel(BoundConfig);
                if (!string.IsNullOrEmpty(shortResolved)) return shortResolved;

                return _shortLabel;
            }
            set => _shortLabel = UIUtils.Intern(value);
        }
        
        public float? Value { get; set; } = null;
        public float DisplayValue { get; set; } = 0f;
        public string TextValue { get; set; } = null;

        // =============================
        // 缓存字段
        // =============================
        private float _cachedDisplayValue = -99999f; 
        private (bool Ac, bool Charging) _cachedPowerState = (false, false); // [Fix] 缓存完整电源状态
        private string _cachedNormalText = "";       // 完整文本 (值+单位)
        private string _cachedHorizontalText = "";   // 完整横屏文本
        private bool _normalValid = false;
        private bool _horizontalValid = false;
        
        // ★★★ [新增] 分离缓存 ★★★
        public string CachedValueText { get; private set; } = "";
        public string CachedUnitText { get; private set; } = "";
        public bool HasCustomUnit { get; private set; } = false; // 标记是否使用了自定义单位


        public int CachedColorState { get; private set; } = 0;
        public double CachedPercent { get; private set; } = 0.0;

        public Color GetTextColor(Theme t)
        {
            return UIUtils.GetStateColor(CachedColorState, t, true);
        }

        public string GetFormattedText(bool isHorizontal)
        {
            // [Debug & Fix] 1. Always update color state for Plugin Items FIRST
            if (_dashColorKey != null) // Use cached check
            {
                string colorVal = InfoService.Instance.GetValue(_dashColorKey);
                
                if (!string.IsNullOrEmpty(colorVal))
                {
                    if (int.TryParse(colorVal, out int state)) 
                    {
                        CachedColorState = state;
                    }
                }
                else
                {
                    CachedColorState = 0; // Default Safe if no color override
                }
            }

            // 2. Load Config (Optimized)
            var cfg = BoundConfig;
            Settings? globalCfg = null;
            if (cfg == null)
            {
                globalCfg = Settings.Load();
                var items = globalCfg.MonitorItems;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].Key == Key) { cfg = items[i]; break; }
                }
            }
            
            string? userFormat = isHorizontal ? cfg?.UnitTaskbar : cfg?.UnitPanel;
            HasCustomUnit = !string.IsNullOrEmpty(userFormat);

            // 3. Return TextValue (Plugin/Dashboard items)
            if (TextValue != null) 
            {
                // [Optimization] 统一使用 MetricUtils 处理单位逻辑
                var ctx = isHorizontal ? MetricUtils.UnitContext.Taskbar : MetricUtils.UnitContext.Panel;
                string defUnit = MetricUtils.GetUnitStrInternal(Key, _metricType, null, ctx, globalCfg);

                // 2. 确定最终单位 (自动处理：用户设为Null时用默认，否则用自定义)
                string finalUnit = MetricUtils.GetDisplayUnit(Key, defUnit, userFormat);

                // 3. 智能拼接：如果文本里还没包含这个单位，就拼上去
                if (!string.IsNullOrEmpty(finalUnit) && !TextValue.EndsWith(finalUnit, StringComparison.Ordinal))
                {
                    return TextValue + finalUnit;
                }

                return TextValue;
            }

            // 4. Numeric Value Processing (Hardware items)
            // [Fix] 增加充电状态检查：仅电池项才查询电源状态，避免非电池项每帧调用 GetPowerStatus()
            (bool Ac, bool Charging) currentPower = default;
            bool powerChanged = false;
            if (_isBat)
            {
                currentPower = MetricUtils.GetPowerStatus();
                powerChanged = (_cachedPowerState != currentPower);
            }

            // [Fix] 降低缓存失效阈值：从 0.05 降低到 0.005
            bool valueChanged = Math.Abs(DisplayValue - _cachedDisplayValue) > 0.005f || powerChanged;
            if (valueChanged)
            {
                _cachedDisplayValue = DisplayValue;
                if (_isBat) _cachedPowerState = currentPower;
                _normalValid = false;
                _horizontalValid = false;

                globalCfg ??= Settings.Load();
                if (_dashColorKey == null)
                {
                    CachedColorState = MetricUtils.GetStateInternal(Key, _metricType, DisplayValue, globalCfg);
                }
                CachedPercent = MetricUtils.GetProgressValueInternal(Key, _metricType, DisplayValue, globalCfg);
            }

            if (isHorizontal)
            {
                if (!_horizontalValid)
                {
                    globalCfg ??= Settings.Load();
                    string? userFmtTaskbar = cfg?.UnitTaskbar;
                    bool hasCustomTaskbar = !string.IsNullOrEmpty(userFmtTaskbar);

                    var (valTaskbar, unitTaskbar) = MetricUtils.FormatMetricParts(
                        Key, _metricType, DisplayValue, MetricUtils.UnitContext.Taskbar, userFmtTaskbar, globalCfg);

                    string finalUnitTaskbar = MetricUtils.GetDisplayUnit(Key, unitTaskbar, userFmtTaskbar);
                    _cachedHorizontalText = string.IsNullOrEmpty(finalUnitTaskbar) ? valTaskbar : valTaskbar + finalUnitTaskbar;
                    _horizontalValid = true;

                    CachedValueText = valTaskbar;
                    CachedUnitText = finalUnitTaskbar;
                    HasCustomUnit = hasCustomTaskbar;
                }
                return _cachedHorizontalText;
            }
            else
            {
                if (!_normalValid)
                {
                    globalCfg ??= Settings.Load();
                    string? userFmtPanel = cfg?.UnitPanel;

                    var (valNormal, unitNormal) = MetricUtils.FormatMetricParts(
                        Key, _metricType, DisplayValue, MetricUtils.UnitContext.Panel, userFmtPanel, globalCfg);

                    string finalUnitPanel = MetricUtils.GetDisplayUnit(Key, unitNormal, userFmtPanel);
                    _cachedNormalText = string.IsNullOrEmpty(finalUnitPanel) ? valNormal : valNormal + finalUnitPanel;
                    _normalValid = true;

                    CachedValueText = valNormal;
                    CachedUnitText = finalUnitPanel;
                    HasCustomUnit = !string.IsNullOrEmpty(userFmtPanel);
                }
                return _cachedNormalText;
            }
        }

        public MetricRenderStyle Style { get; set; } = MetricRenderStyle.StandardBar;
        public Rectangle Bounds { get; set; } = Rectangle.Empty;

        public Rectangle LabelRect;   
        public Rectangle ValueRect;   
        public Rectangle BarRect;     
        public Rectangle BackRect;    

        public void TickSmooth(double speed)
        {
            if (!Value.HasValue) return;
            float target = Value.Value;
            float diff = Math.Abs(target - DisplayValue);
            
            // ★★★ [Fix] 核心修复：微小差异直接吸附，而不是跳过 ★★★
            if (diff < 0.05f) 
            {
                DisplayValue = target;
                return;
            }

            // 大幅跳变或高速模式直接更新
            if (diff > 15f || speed >= 0.9) DisplayValue = target;
            else DisplayValue += (float)((target - DisplayValue) * speed);
        }
    }
}
