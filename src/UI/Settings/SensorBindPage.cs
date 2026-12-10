using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using LiteMonitor.src.UI.Controls;

namespace LiteMonitor.src.UI.SettingsPage
{
    /// <summary>
    /// ★★★ [新增] 温度传感器绑定页 ★★★
    /// 为 CPU/GPU/显存/内存/SSD/HDD 六类温度分别绑定硬件传感器 (空 = 自动模式)。
    /// 绑定结果由 HardwareValueProvider.PreCacheAllSensors 解析并覆盖自动识别的传感器。
    /// </summary>
    public class SensorBindPage : SettingsPageBase
    {
        private Panel _container;
        private LiteComboBox _cbCpu, _cbGpu, _cbVram, _cbMem, _cbSsd, _cbHdd;

        // ★★★ [新增] 温度显示模式选项 (索引与 MemTempDisplayMode 等对应) ★★★
        private static readonly string[] TempModeOptions =
        {
            LanguageManager.T("Menu.TempAggSingle"),
            LanguageManager.T("Menu.TempAggMax"),
            LanguageManager.T("Menu.TempAggAvg"),
        };

        public SensorBindPage()
        {
            this.BackColor = UIColors.MainBg;
            this.Dock = DockStyle.Fill;
            this.Padding = new Padding(0);
            _container = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = UIUtils.S(new Padding(20)) };
            this.Controls.Add(_container);

            InitializeUI();
        }

        private void InitializeUI()
        {
            var group = new LiteSettingsGroup(LanguageManager.T("Menu.TempSensorBind"));
            group.AddHint(LanguageManager.T("Menu.SensorBindTip"));

            string strAuto = LanguageManager.T("Menu.Auto");

            _cbCpu = (LiteComboBox)group.AddCombo(this, "Menu.CpuTemp", new List<string> { strAuto },
                () => Config?.PreferredCpuTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredCpuTemp = (v == strAuto ? "" : v); });

            _cbGpu = (LiteComboBox)group.AddCombo(this, "Menu.GpuTemp", new List<string> { strAuto },
                () => Config?.PreferredGpuTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredGpuTemp = (v == strAuto ? "" : v); });

            _cbVram = (LiteComboBox)group.AddCombo(this, "Menu.VramTemp", new List<string> { strAuto },
                () => Config?.PreferredVramTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredVramTemp = (v == strAuto ? "" : v); });

            _cbMem = (LiteComboBox)group.AddCombo(this, "Menu.MemTemp", new List<string> { strAuto },
                () => Config?.PreferredMemTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredMemTemp = (v == strAuto ? "" : v); });

            // ★★★ [新增] 内存温度显示模式 (单传感器/最高/平均) ★★★
            group.AddComboIndex(this, "Menu.MemTempMode", TempModeOptions,
                () => Config?.MemTempDisplayMode ?? 0,
                idx => { if (Config != null) Config.MemTempDisplayMode = idx; });

            _cbSsd = (LiteComboBox)group.AddCombo(this, "Menu.SsdTemp", new List<string> { strAuto },
                () => Config?.PreferredSsdTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredSsdTemp = (v == strAuto ? "" : v); });

            // ★★★ [新增] SSD 温度显示模式 ★★★
            group.AddComboIndex(this, "Menu.SsdTempMode", TempModeOptions,
                () => Config?.SsdTempDisplayMode ?? 0,
                idx => { if (Config != null) Config.SsdTempDisplayMode = idx; });

            _cbHdd = (LiteComboBox)group.AddCombo(this, "Menu.HddTemp", new List<string> { strAuto },
                () => Config?.PreferredHddTemp ?? strAuto,
                v => { if (Config != null) Config.PreferredHddTemp = (v == strAuto ? "" : v); });

            // ★★★ [新增] HDD 温度显示模式 ★★★
            group.AddComboIndex(this, "Menu.HddTempMode", TempModeOptions,
                () => Config?.HddTempDisplayMode ?? 0,
                idx => { if (Config != null) Config.HddTempDisplayMode = idx; });

            var wrapper = new Panel { Dock = DockStyle.Top, AutoSize = true, Padding = UIUtils.S(new Padding(0, 0, 0, 20)) };
            wrapper.Controls.Add(group);
            _container.Controls.Add(wrapper);
        }

        public override void OnShow()
        {
            base.OnShow();
            if (Config == null) return;
            PopulateAsyncData();
        }

        private async void PopulateAsyncData()
        {
            try
            {
                string strAuto = LanguageManager.T("Menu.Auto");

                var taskTemps = Task.Run(() => HardwareMonitor.ListAllTempSensors());

                var temps = await taskTemps;

                this.SuspendLayout();

                void FillSync(LiteComboBox combo, List<string> data, string currentVal)
                {
                    if (combo == null || combo.Inner.Items.Count > 2) return;

                    var fullList = new List<string>(data);
                    fullList.Insert(0, strAuto);

                    combo.Inner.BeginUpdate();
                    combo.Inner.Items.Clear();
                    foreach (var item in fullList) combo.Inner.Items.Add(item);

                    if (!string.IsNullOrEmpty(currentVal) && fullList.Contains(currentVal))
                        combo.Inner.SelectedItem = currentVal;
                    else
                        combo.Inner.SelectedIndex = 0;

                    combo.Inner.EndUpdate();
                }

                FillSync(_cbCpu, temps.Cpu, Config.PreferredCpuTemp);
                FillSync(_cbGpu, temps.Gpu, Config.PreferredGpuTemp);
                FillSync(_cbVram, temps.Gpu, Config.PreferredVramTemp);
                FillSync(_cbMem, temps.Memory, Config.PreferredMemTemp);
                FillSync(_cbSsd, temps.Storage, Config.PreferredSsdTemp);
                FillSync(_cbHdd, temps.Storage, Config.PreferredHddTemp);
            }
            catch (Exception ex)
            {
                // 硬件读取失败不应影响用户进入设置
                Console.WriteLine("温度传感器列表加载失败: " + ex.Message);
            }
            finally
            {
                this.ResumeLayout(true);
            }
        }
    }
}
