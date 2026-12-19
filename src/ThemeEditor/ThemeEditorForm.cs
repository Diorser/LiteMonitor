using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Drawing.Text;
using LiteMonitor.src.Core;

namespace LiteMonitor.ThemeEditor
{
    /// <summary>
    /// LiteMonitor 主题编辑器主窗口
    /// 左侧：主题管理
    /// 中间：TabControl（Layout / Font / Colors / Threshold）
    /// 右侧：ThemePreviewControl（实时预览）
    /// </summary>
    public class ThemeEditorForm : Form
    {
        // 左栏：主题管理
        private ListBox? lstThemes;
        private Button? btnNew;
        private Button? btnRename;
        private Button? btnCopy;
        private Button? btnDelete;

        // 中间：TabControl + 编辑页
        private TabControl? tab;
        private Panel? pageLayout;
        private Panel? pageFont;
        private Panel? pageColors;

        // 右栏：预览
        private ThemePreviewControl? preview;

        private Theme? _theme;
        private string _currentThemeName = "";

        // 系统字体缓存
        private InstalledFontCollection _fontCollection;

        public ThemeEditorForm()
        {
            Text = LanguageManager.T("Menu.ThemeEditor");
            StartPosition = FormStartPosition.CenterScreen;
            
            // DPI 缩放支持
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            
            // 基础尺寸（96 DPI 下的尺寸）
            int baseWidth = 1050;
            int baseHeight = 720;
            
            // 计算 DPI 缩放后的尺寸
            using (Graphics g = CreateGraphics())
            {
                float dpiScaleX = g.DpiX / 96f;
                float dpiScaleY = g.DpiY / 96f;
                
                Width = (int)(baseWidth * dpiScaleX);
                Height = (int)(baseHeight * dpiScaleY);
                MinimumSize = new Size((int)(baseWidth * dpiScaleX), (int)(baseHeight * dpiScaleY));
            }

            DoubleBuffered = true;

            _fontCollection = new InstalledFontCollection();

            BuildUI();
            LoadThemeList();
        }

        // ============================================================
        // 初始化 UI 布局
        // ============================================================
        private void BuildUI()
        {
            // 获取 DPI 缩放比例
            float dpiScale = GetDpiScale();
            
            // ------------- 中间：TabControl -------------
            tab = new TabControl
            {
                Dock = DockStyle.Fill,
                Alignment = TabAlignment.Top,
                Font = new Font("Microsoft YaHei UI", 10) // 字体自动 DPI 缩放
            };
            
            pageLayout = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
            pageFont = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
            pageColors = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
            
            
            var tpColors = new TabPage(" " + LanguageManager.T("ThemeEd.TabColors").Trim() + " ");
            tpColors.Controls.Add(pageColors);
            tab.TabPages.Add(tpColors);

            var tpFont = new TabPage(" " + LanguageManager.T("ThemeEd.TabFont").Trim() + " ");
            tpFont.Controls.Add(pageFont);
            tab.TabPages.Add(tpFont);

            var tpLayout = new TabPage(" " + LanguageManager.T("ThemeEd.TabLayout").Trim() + " ");
            tpLayout.Controls.Add(pageLayout);
            tab.TabPages.Add(tpLayout);

           

            
            
            // ------------- 右侧：预览 -------------
            preview = new ThemePreviewControl
            {
                Dock = DockStyle.Right,
                Width = (int)((this.Width / 3.0) * dpiScale),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            
            // ------------- 左侧：主题管理 -------------
            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = (int)(220 * dpiScale),
                Padding = new Padding((int)(10 * dpiScale)),
                BackColor = Color.WhiteSmoke
            };
            
            lstThemes = new ListBox
            {
                Dock = DockStyle.Top,
                Height = (int)(500 * dpiScale),
                Font = new Font("Microsoft YaHei UI", 10), // 字体自动 DPI 缩放
            };
            lstThemes.SelectedIndexChanged += (_, __) => LoadSelectedTheme();
            leftPanel.Controls.Add(lstThemes);

            
            btnDelete = new Button { Text = LanguageManager.T("ThemeEd.Delete"), Dock = DockStyle.Top, Height = (int)(40 * dpiScale) };
            btnDelete.Click += (_, __) => CmdDeleteTheme();
            leftPanel.Controls.Add(btnDelete);

            btnCopy = new Button { Text = LanguageManager.T("ThemeEd.Copy"), Dock = DockStyle.Top, Height = (int)(40 * dpiScale) };
            btnCopy.Click += (_, __) => CmdCopyTheme();
            leftPanel.Controls.Add(btnCopy);

            btnRename = new Button { Text = LanguageManager.T("ThemeEd.Rename"), Dock = DockStyle.Top, Height = (int)(40 * dpiScale) };
            btnRename.Click += (_, __) => CmdRenameTheme();
            leftPanel.Controls.Add(btnRename);

             
            btnNew = new Button { Text = LanguageManager.T("ThemeEd.New"), Dock = DockStyle.Top, Height = (int)(40 * dpiScale) };
            btnNew.Click += (_, __) => CmdNewTheme();
            leftPanel.Controls.Add(btnNew);
            
            // 按照正确的顺序添加控件到主窗体
            Controls.Add(tab);      // 先添加填充中间的控件
            Controls.Add(preview);  // 再添加右侧控件
            Controls.Add(leftPanel); // 最后添加左侧控件

            // 确保预览区域自适应宽度
            void UpdatePreviewWidth()
            {
                // 计算预览区域宽度，留出左侧面板和中间选项卡的空间
                int remainingWidth = this.Width - leftPanel.Width - (int)(20 * dpiScale); // 减去左侧面板宽度和一些边距
                preview.Width = Math.Max((int)(240 * dpiScale), remainingWidth / 3); // 确保最小宽度为240
            }
            
            // 初始化时设置宽度
            UpdatePreviewWidth();
            
            // 窗口大小改变时更新宽度
            this.Resize += (_, __) =>
            {
                UpdatePreviewWidth();
            };
        }

        // ============================================================
        // 加载主题列表
        // ============================================================
        private void LoadThemeList()
        {
            lstThemes.Items.Clear();
            foreach (var t in ThemeFileService.ListThemes())
                lstThemes.Items.Add(t);

            if (lstThemes.Items.Count > 0)
                lstThemes.SelectedIndex = 0;
        }

        // ============================================================
        // 获取 DPI 缩放比例
        // ============================================================
        private float GetDpiScale()
        {
            using (Graphics g = CreateGraphics())
            {
                return g.DpiX / 96f;
            }
        }

        // ============================================================
        // 加载选中的主题
        // ============================================================
        private void LoadSelectedTheme()
        {
            if (lstThemes.SelectedItem == null) return;

            _currentThemeName = lstThemes.SelectedItem.ToString()!;
            try
            {
                _theme = ThemeFileService.LoadTheme(_currentThemeName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LanguageManager.T("ThemeEd.LoadError"), ex.Message), LanguageManager.T("ThemeEd.ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            BuildLayoutPage();
            BuildFontPage();
            BuildColorsPage();

            preview.SetTheme(_theme);
        }


        // ============================================================
        // 页面构建：Layout
        // ============================================================
        private void BuildLayoutPage()
        {
            pageLayout.Controls.Clear();
            if (_theme == null) return;

            float dpiScale = GetDpiScale();
            int y = (int)(10 * dpiScale);

            NumericUpDown AddNum(string label, Func<int> get, Action<int> set)
            {
                pageLayout.Controls.Add(new Label
                {
                    Text = label,
                    Location = new Point((int)(10 * dpiScale), y + (int)(4 * dpiScale)),
                    Width = (int)(240 * dpiScale),
                    Height = (int)(25 * dpiScale) // Fix DPI clipping
                });

                var n = new NumericUpDown
                {
                    Location = new Point((int)(260 * dpiScale), y),
                    Width = (int)(100 * dpiScale),
                    Minimum = 0,
                    Maximum = 2000,
                    Value = get()
                };
                n.ValueChanged += (_, __) => { set((int)n.Value); preview.SetTheme(_theme!); };
                pageLayout.Controls.Add(n);

                y += (int)(36 * dpiScale);
                return n;
            }

            var L = _theme.Layout;

            pageLayout.Controls.Add(new Label
            {
                Text = LanguageManager.T("ThemeEd.CornerNote"),
                Location = new Point((int)(10 * dpiScale), y),
                Width = (int)(350 * dpiScale),
                Height = (int)(20 * dpiScale), // Fix DPI clipping
                ForeColor = Color.Gray,
                Font = new Font("Microsoft YaHei UI", 8f)
            });
            y += (int)(25 * dpiScale);
            AddNum(LanguageManager.T("ThemeEd.CornerRadius"), () => L.CornerRadius, v => L.CornerRadius = v);
            AddNum(LanguageManager.T("ThemeEd.RowHeight"), () => L.RowHeight, v => L.RowHeight = v);
            AddNum(LanguageManager.T("ThemeEd.Padding"), () => L.Padding, v => L.Padding = v);
            AddNum(LanguageManager.T("ThemeEd.GroupRadius"), () => L.GroupRadius, v => L.GroupRadius = v);
            AddNum(LanguageManager.T("ThemeEd.GroupPadding"), () => L.GroupPadding, v => L.GroupPadding = v);
            AddNum(LanguageManager.T("ThemeEd.GroupSpacing"), () => L.GroupSpacing, v => L.GroupSpacing = v);
            AddNum(LanguageManager.T("ThemeEd.GroupBottom"), () => L.GroupBottom, v => L.GroupBottom = v);
            AddNum(LanguageManager.T("ThemeEd.ItemGap"), () => L.ItemGap, v => L.ItemGap = v);
            AddNum(LanguageManager.T("ThemeEd.GroupTitleOffset"), () => L.GroupTitleOffset, v => L.GroupTitleOffset = v);

            AddSaveButton(pageLayout);
        }


        // ============================================================
        // 页面构建：Font
        // ============================================================
        private void BuildFontPage()
        {
            pageFont.Controls.Clear();
            if (_theme == null) return;

            float dpiScale = GetDpiScale();
            int y = (int)(10 * dpiScale);

            // 系统字体
            var fonts = _fontCollection.Families.Select(f => f.Name).OrderBy(n => n).ToList();

            ComboBox AddFontCombo(string label, Func<string> get, Action<string> set)
            {
                pageFont.Controls.Add(new Label
                {
                    Text = label,
                    Location = new Point((int)(10 * dpiScale), y + (int)(4 * dpiScale)),
                    Width = (int)(180 * dpiScale),
                    Height = (int)(25 * dpiScale) // Fix DPI clipping
                });

                var combo = new ComboBox
                {
                    Location = new Point((int)(200 * dpiScale), y),
                    Width = (int)(180 * dpiScale),
                    DropDownStyle = ComboBoxStyle.DropDownList
                };

                combo.Items.AddRange(fonts.ToArray());
                combo.SelectedItem = get();
                combo.SelectedIndexChanged += (_, __) =>
                {
                    set(combo.SelectedItem.ToString()!);
                    _theme!.BuildFonts(); // 添加这一行来构建新的字体
                    preview.SetTheme(_theme!);
                };

                pageFont.Controls.Add(combo);
                y += (int)(36 * dpiScale);

                return combo;
            }

            NumericUpDown AddNum(string label, Func<double> get, Action<int> set)
            {
                pageFont.Controls.Add(new Label
                {
                    Text = label,
                    Location = new Point((int)(10 * dpiScale), y + (int)(4 * dpiScale)),
                    Width = (int)(180 * dpiScale),
                    Height = (int)(25 * dpiScale) // Fix DPI clipping
                });

                var n = new NumericUpDown
                {
                    Location = new Point((int)(200 * dpiScale), y),
                    Width = (int)(150 * dpiScale),
                    Minimum = 8,
                    Maximum = 72,
                    Value = (decimal)get()
                };
                n.ValueChanged += (_, __) =>
                {
                    set((int)n.Value);
                    _theme!.BuildFonts();
                    preview.SetTheme(_theme!);
                };
                pageFont.Controls.Add(n);

                y += (int)(36 * dpiScale);
                return n;
            }

            var F = _theme.Font;

            AddFontCombo(LanguageManager.T("ThemeEd.FontFamily"), () => F.Family, v => F.Family = v);
            AddFontCombo(LanguageManager.T("ThemeEd.ValueFont"), () => F.ValueFamily, v => F.ValueFamily = v);

            AddNum(LanguageManager.T("ThemeEd.TitleSize"), () => F.Title, v => F.Title = v);
            AddNum(LanguageManager.T("ThemeEd.GroupSize"), () => F.Group, v => F.Group = v);
            AddNum(LanguageManager.T("ThemeEd.ItemSize"), () => F.Item, v => F.Item = v);
            AddNum(LanguageManager.T("ThemeEd.ValueSize"), () => F.Value, v => F.Value = v);

            var chkBold = new CheckBox
            {
                Text = LanguageManager.T("ThemeEd.Bold"),   
                Location = new Point((int)(10 * dpiScale), y),
                Checked = F.Bold
            };
            chkBold.CheckedChanged += (_, __) =>
            {
                F.Bold = chkBold.Checked;
                _theme.BuildFonts();
                preview.SetTheme(_theme!);
            };
            pageFont.Controls.Add(chkBold);

            y += (int)(40 * dpiScale);

            AddSaveButton(pageFont);
        }


        // ============================================================
        // 页面构建：Colors
        // ============================================================
        private void BuildColorsPage()
        {
            pageColors.Controls.Clear();
            if (_theme == null) return;

            float dpiScale = GetDpiScale();
            int y = (int)(10 * dpiScale);

            Button AddColor(string label, Func<string> get, Action<string> set)
            {
                pageColors.Controls.Add(new Label
                {
                    Text = label,
                    Location = new Point((int)(10 * dpiScale), y + (int)(6 * dpiScale)),
                    Width = (int)(210 * dpiScale),
                    Height = (int)(25 * dpiScale) // Fix DPI clipping
                });

                // 获取当前颜色
                Color currentColor = ThemeManager.ParseColor(get());
                
                // 简单的对比度计算：根据颜色亮度决定文字颜色
                var brightness = (currentColor.R * 0.299 + currentColor.G * 0.587 + currentColor.B * 0.114);
                var textColor = brightness > 127 ? Color.Black : Color.White;
                
                var btn = new Button
                {
                    Location = new Point((int)(220 * dpiScale), y),
                    Width = (int)(120 * dpiScale),
                    Height = (int)(30 * dpiScale), // 稍微增加高度
                    Text = get(),
                    BackColor = currentColor, // 设置按钮背景色为当前颜色
                    ForeColor = textColor // 根据背景亮度设置文字颜色
                };

                btn.Click += (_, __) =>
                {
                    using var cd = new ColorDialog();
                    cd.Color = ThemeManager.ParseColor(get());
                    // 配置新版颜色选择器选项
                    cd.AllowFullOpen = true; // 允许用户自定义颜色
                    cd.FullOpen = true; // 默认展开自定义颜色面板
                    cd.AnyColor = true; // 允许选择任何颜色
                    cd.SolidColorOnly = false; // 允许选择非纯色
                    cd.ShowHelp = false; // 不显示帮助按钮
                    
                    if (cd.ShowDialog() == DialogResult.OK)
                    {
                        string hex = $"#{cd.Color.R:X2}{cd.Color.G:X2}{cd.Color.B:X2}";
                        set(hex);
                        btn.Text = hex;
                        btn.BackColor = cd.Color; // 更新按钮背景色
                        // 更新文字颜色
                        var newBrightness = (cd.Color.R * 0.299 + cd.Color.G * 0.587 + cd.Color.B * 0.114);
                        btn.ForeColor = newBrightness > 127 ? Color.Black : Color.White;
                        preview.SetTheme(_theme!);
                    }
                };

                pageColors.Controls.Add(btn);

                y += (int)(45 * dpiScale); // 增加垂直间距以适应更高的按钮
                return btn;
            }

            var C = _theme.Color;

            AddColor(LanguageManager.T("ThemeEd.Background"), () => C.Background, v => C.Background = v);
            AddColor(LanguageManager.T("ThemeEd.GroupBackground"), () => C.GroupBackground, v => C.GroupBackground = v);

            AddColor(LanguageManager.T("ThemeEd.TextTitle"), () => C.TextTitle, v => C.TextTitle = v);
            AddColor(LanguageManager.T("ThemeEd.TextGroup"), () => C.TextGroup, v => C.TextGroup = v);
            AddColor(LanguageManager.T("ThemeEd.TextPrimary"), () => C.TextPrimary, v => C.TextPrimary = v);

            AddColor(LanguageManager.T("ThemeEd.ValueSafe"), () => C.ValueSafe, v => C.ValueSafe = v);    
            AddColor(LanguageManager.T("ThemeEd.ValueWarn"), () => C.ValueWarn, v => C.ValueWarn = v);
            AddColor(LanguageManager.T("ThemeEd.ValueCrit"), () => C.ValueCrit, v => C.ValueCrit = v);

            AddColor(LanguageManager.T("ThemeEd.BarBackground"), () => C.BarBackground, v => C.BarBackground = v);
            AddColor(LanguageManager.T("ThemeEd.BarLow"), () => C.BarLow, v => C.BarLow = v);
            AddColor(LanguageManager.T("ThemeEd.BarMid"), () => C.BarMid, v => C.BarMid = v);
            AddColor(LanguageManager.T("ThemeEd.BarHigh"), () => C.BarHigh, v => C.BarHigh = v);  

            AddSaveButton(pageColors);
        }

        // ============================================================
        // 通用保存按钮
        // ============================================================
        private void AddSaveButton(Panel page)
        {
            float dpiScale = GetDpiScale();
            
            var btn = new Button
            {
                Text = LanguageManager.T("ThemeEd.Save"),
                Width = (int)(200 * dpiScale),
                Height = (int)(40 * dpiScale),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new Point((int)(10 * dpiScale), 0) // 初始位置设为顶部，让Anchor属性自动处理到底部的定位
            };

            // 为了确保按钮在面板加载完成后正确定位到底部，添加Layout事件处理
            page.Layout += (sender, e) => {
                if (page.Controls.Contains(btn))
                {
                    btn.Top = page.ClientSize.Height - (int)(80 * dpiScale); // 增加底部间距，应用DPI缩放
                }
            };

            btn.Click += (_, __) => SaveCurrentTheme();
            page.Controls.Add(btn);
        }

        private void SaveCurrentTheme()
        {
            if (_theme == null) return;

            try
            {
                ThemeFileService.SaveTheme(_currentThemeName, _theme);

                // 刷新主界面菜单的主题列表
                RefreshMainFormThemeMenu();

                // 合并保存成功和是否应用主题的弹窗
                var result = MessageBox.Show(
                    string.Format(LanguageManager.T("ThemeEd.SavedPrompt"), _currentThemeName),
                    LanguageManager.T("ThemeEd.SaveSuccessTitle"),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    ApplyCurrentThemeToMainForm();
                    RefreshMainFormThemeMenu();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LanguageManager.T("ThemeEd.SaveFailed"), ex.Message),
                    LanguageManager.T("ThemeEd.ErrorTitle"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 刷新主界面的主题菜单列表
        /// </summary>
        private void RefreshMainFormThemeMenu()
        {
            // 查找主窗体实例
            var mainForm = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
            if (mainForm != null)
            {
                // 调用主窗体的菜单重建方法
                mainForm.RebuildMenus();
            }
        }

        /// <summary>
        /// 应用当前主题到主窗体
        /// </summary>
        private void ApplyCurrentThemeToMainForm()
        {
            // 查找主窗体实例
            var mainForm = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
            if (mainForm != null)
            {
                // 获取主窗体的UIController
                var uiControllerField = typeof(MainForm).GetField("_ui",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var settingsField = typeof(MainForm).GetField("_cfg",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                if (uiControllerField != null && settingsField != null)
                {
                    var uiController = uiControllerField.GetValue(mainForm) as UIController;
                    var settings = settingsField.GetValue(mainForm) as Settings;

                    if (uiController != null && settings != null)
                    {
                        // 更新设置中的主题名称
                        settings.Skin = _currentThemeName;
                        settings.Save();

                        // 应用新主题
                        uiController.ApplyTheme(_currentThemeName);

                    }
                }
            }
        }


        // ============================================================
        // 左侧菜单功能：新建、复制、重命名、删除
        // ============================================================
        private void CmdNewTheme()
        {
            string name = InputBox(LanguageManager.T("ThemeEd.NewPrompt"));
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                ThemeFileService.CreateTheme(name);
                LoadThemeList();
                lstThemes.SelectedItem = name;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void CmdRenameTheme()
        {
            if (_currentThemeName == "") return;

            string name = InputBox(LanguageManager.T("ThemeEd.RenamePrompt"), _currentThemeName);
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                ThemeFileService.RenameTheme(_currentThemeName, name);
                LoadThemeList();
                lstThemes.SelectedItem = name;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void CmdCopyTheme()
        {
            if (_currentThemeName == "") return;

            string name = InputBox(LanguageManager.T("ThemeEd.CopyPrompt"), _currentThemeName + "_copy");
            if (string.IsNullOrWhiteSpace(name)) return;

            try
            {
                ThemeFileService.DuplicateTheme(_currentThemeName, name);
                LoadThemeList();
                lstThemes.SelectedItem = name;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void CmdDeleteTheme()
        {
            if (_currentThemeName == "") return;

            if (MessageBox.Show(string.Format(LanguageManager.T("ThemeEd.DeleteConfirm"), _currentThemeName), LanguageManager.T("ThemeEd.ConfirmTitle"),
                MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;

            try
            {
                ThemeFileService.DeleteTheme(_currentThemeName);
                LoadThemeList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        // ============================================================
        // 简易输入框
        // ============================================================
        private string InputBox(string title, string defaultText = "")
        {
            float dpiScale = GetDpiScale();
            
            Form f = new Form
            {
                Text = title,
                Width = (int)(400 * dpiScale),
                Height = (int)(150 * dpiScale),
                StartPosition = FormStartPosition.CenterParent
            };

            TextBox tb = new TextBox
            {
                Left = (int)(20 * dpiScale),
                Top = (int)(20 * dpiScale),
                Width = (int)(340 * dpiScale),
                Text = defaultText
            };

            Button ok = new Button
            {
                Text = LanguageManager.T("ThemeEd.OK"),
                Left = (int)(80 * dpiScale),
                Top = (int)(60 * dpiScale),
                Width = (int)(100 * dpiScale),
                Height = (int)(30 * dpiScale) // 添加DPI缩放的高度
            };
            ok.Click += (_, __) => { f.DialogResult = DialogResult.OK; f.Close(); };

            Button cancel = new Button
            {
                Text = LanguageManager.T("ThemeEd.Cancel"),
                Left = (int)(180 * dpiScale),
                Top = (int)(60 * dpiScale),
                Width = (int)(100 * dpiScale),
                Height = (int)(30 * dpiScale) // 添加DPI缩放的高度
            };
            cancel.Click += (_, __) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

            f.Controls.Add(tb);
            f.Controls.Add(ok);
            f.Controls.Add(cancel);

            return f.ShowDialog() == DialogResult.OK ? tb.Text : "";
        }
    }
}