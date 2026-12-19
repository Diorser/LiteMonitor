using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using LiteMonitor.src.Core;

namespace LiteMonitor
{
    public class TrendChartPoint
    {
        public DateTime Time { get; set; }
        public float Avg { get; set; }
        public float Max { get; set; }
        public float Min { get; set; }
        public int Count { get; set; }
    }

    public class TrendChartSeries
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public string Unit { get; set; } = "";
        public Color Color { get; set; }
        public List<TrendChartPoint> Points { get; set; } = new List<TrendChartPoint>();
    }

    public class TrendChartControl : Control
    {
        private readonly Color _gridColor = Color.FromArgb(58, 58, 58);
        private readonly Color _axisColor = Color.FromArgb(95, 95, 95);
        private readonly Color _textColor = Color.FromArgb(220, 220, 220);
        private readonly Color _dimTextColor = Color.FromArgb(145, 145, 145);
        private readonly Color _tooltipBack = Color.FromArgb(235, 38, 38, 38);
        private readonly List<TrendChartSeries> _series = new List<TrendChartSeries>();
        private readonly HashSet<string> _hiddenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<LegendHit> _legendHits = new List<LegendHit>();

        // 缓存派生视图与绘图缓冲，消除每次 OnMouseMove / OnPaint 的 LINQ 与 GDI+ 分配
        private readonly List<TrendChartSeries> _visibleSeries = new List<TrendChartSeries>();
        private readonly List<DateTime> _allTimes = new List<DateTime>();
        private readonly HashSet<DateTime> _timeSet = new HashSet<DateTime>();
        private readonly List<string> _hoverRows = new List<string>(8);
        private readonly Dictionary<TrendChartSeries, PointF[]> _seriesPointArrays = new Dictionary<TrendChartSeries, PointF[]>();
        private readonly Dictionary<int, Pen> _dashedLegendPens = new Dictionary<int, Pen>();
        private readonly StringFormat _legendFormat = new StringFormat
        {
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
            LineAlignment = StringAlignment.Center
        };

        private Font? _titleFont;
        private Font? _titleFontSource;
        private Pen? _thresholdPen;
        private float _thresholdPenWidth = -1f;
        private GraphicsPath? _hoverPath;

        private float _cachedRawMin = 0f;
        private float _cachedRawMax = 100f;
        private bool _hasSeriesPoints = false;

        private Rectangle _lastPlotRect;
        private DateTime _lastMinTime;
        private DateTime _lastMaxTime;
        private float _lastMinVal;
        private float _lastMaxVal;
        private bool _linePointsValid = false;

        private DateTime? _hoverTime;
        private string? _highlightKey;
        private int _legendRows = 1;

        public float? Threshold { get; set; }
        public string Title { get; set; } = "";
        public string EmptyText { get; set; } = "暂无历史数据";
        public string? HighlightKey => _highlightKey;

        public TrendChartControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(38, 38, 38);
            ForeColor = _textColor;
            Font = new Font("Microsoft YaHei UI", 9F);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont?.Dispose();
                _titleFont = null;
                _titleFontSource = null;
                _thresholdPen?.Dispose();
                _thresholdPen = null;
                _hoverPath?.Dispose();
                _hoverPath = null;
                _legendFormat.Dispose();
                foreach (var p in _dashedLegendPens.Values) p.Dispose();
                _dashedLegendPens.Clear();
            }
            base.Dispose(disposing);
        }

        public void SetSeries(IEnumerable<TrendChartSeries> series)
        {
            _series.Clear();
            _seriesPointArrays.Clear();
            foreach (var s in series)
            {
                if (s.Points.Count > 0)
                {
                    EnsureSortedPoints(s.Points);
                    _series.Add(s);
                }
            }
            _hiddenKeys.RemoveWhere(key =>
            {
                for (int i = 0; i < _series.Count; i++)
                {
                    if (_series[i].Key.Equals(key, StringComparison.OrdinalIgnoreCase)) return false;
                }
                return true;
            });

            if (!string.IsNullOrEmpty(_highlightKey))
            {
                bool found = false;
                for (int i = 0; i < _series.Count; i++)
                {
                    if (_series[i].Key.Equals(_highlightKey, StringComparison.OrdinalIgnoreCase)) { found = true; break; }
                }
                if (!found) _highlightKey = null;
            }

            _hoverTime = null;
            RebuildVisibleCache();
            Invalidate();
        }

        private static void EnsureSortedPoints(List<TrendChartPoint> points)
        {
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].Time < points[i - 1].Time)
                {
                    points.Sort((a, b) => a.Time.CompareTo(b.Time));
                    return;
                }
            }
        }

        private void RebuildVisibleCache()
        {
            _visibleSeries.Clear();
            _timeSet.Clear();
            _allTimes.Clear();
            _hasSeriesPoints = false;
            float min = float.MaxValue;
            float max = float.MinValue;

            for (int i = 0; i < _series.Count; i++)
            {
                var s = _series[i];
                if (_hiddenKeys.Contains(s.Key)) continue;
                _visibleSeries.Add(s);

                var pts = s.Points;
                for (int j = 0; j < pts.Count; j++)
                {
                    var p = pts[j];
                    _timeSet.Add(p.Time);
                    if (p.Min < min) min = p.Min;
                    if (p.Avg < min) min = p.Avg;
                    if (p.Max < min) min = p.Max;
                    if (p.Min > max) max = p.Min;
                    if (p.Avg > max) max = p.Avg;
                    if (p.Max > max) max = p.Max;
                    _hasSeriesPoints = true;
                }
            }

            if (_timeSet.Count > 0)
            {
                _allTimes.AddRange(_timeSet);
                _allTimes.Sort();
            }

            _cachedRawMin = _hasSeriesPoints ? min : 0f;
            _cachedRawMax = _hasSeriesPoints ? max : 100f;
            _linePointsValid = false;
        }

        public void SetHighlightedSeries(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                if (_highlightKey == null) return;
                _highlightKey = null;
                Invalidate();
                return;
            }

            _hiddenKeys.Remove(key);
            if (_highlightKey != null && _highlightKey.Equals(key, StringComparison.OrdinalIgnoreCase)) return;

            _highlightKey = key;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;

            string? legendKey = HitTestLegend(e.Location);
            if (legendKey == null) return;

            bool isHidden = _hiddenKeys.Contains(legendKey);
            if (!isHidden && _visibleSeries.Count <= 1) return;

            if (isHidden)
            {
                _hiddenKeys.Remove(legendKey);
            }
            else
            {
                _hiddenKeys.Add(legendKey);
                if (_highlightKey != null && _highlightKey.Equals(legendKey, StringComparison.OrdinalIgnoreCase))
                    _highlightKey = null;
            }

            _hoverTime = null;
            RebuildVisibleCache();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (HitTestLegend(e.Location) != null)
            {
                Cursor = Cursors.Hand;
                if (_hoverTime.HasValue)
                {
                    _hoverTime = null;
                    Invalidate();
                }
                return;
            }

            Cursor = Cursors.Default;
            var plot = GetPlotRect();
            if (!plot.Contains(e.Location) || _visibleSeries.Count == 0)
            {
                if (_hoverTime.HasValue)
                {
                    _hoverTime = null;
                    Invalidate();
                }
                return;
            }

            if (_allTimes.Count == 0) return;

            DateTime minTime = _allTimes[0];
            DateTime maxTime = _allTimes[_allTimes.Count - 1];
            double span = Math.Max(1, (maxTime - minTime).TotalSeconds);
            double cursorSeconds = ((double)(e.X - plot.Left) / Math.Max(1, plot.Width)) * span;
            DateTime cursorTime = minTime.AddSeconds(cursorSeconds);
            DateTime nearest = FindNearestTime(_allTimes, cursorTime);

            if (_hoverTime != nearest)
            {
                _hoverTime = nearest;
                Invalidate();
            }
        }

        private static DateTime FindNearestTime(List<DateTime> sortedTimes, DateTime target)
        {
            int idx = sortedTimes.BinarySearch(target);
            if (idx >= 0) return sortedTimes[idx];
            int next = ~idx;
            if (next <= 0) return sortedTimes[0];
            if (next >= sortedTimes.Count) return sortedTimes[sortedTimes.Count - 1];
            DateTime left = sortedTimes[next - 1];
            DateTime right = sortedTimes[next];
            return (target - left) <= (right - target) ? left : right;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Cursor = Cursors.Default;
            if (_hoverTime.HasValue)
            {
                _hoverTime = null;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            g.FillRectangle(UIUtils.GetBrush(BackColor), ClientRectangle);

            if (_series.Count == 0)
            {
                DrawEmpty(g);
                return;
            }

            DrawTitleAndLegend(g);

            if (_visibleSeries.Count == 0 || _allTimes.Count == 0)
            {
                DrawEmptyText(g);
                return;
            }

            var plot = GetPlotRect();
            var range = GetValueRange();
            DateTime minTime = _allTimes[0];
            DateTime maxTime = _allTimes[_allTimes.Count - 1];
            if (minTime == maxTime) maxTime = minTime.AddMinutes(1);

            DrawGrid(g, plot, range.Min, range.Max, minTime, maxTime);
            DrawThreshold(g, plot, range.Min, range.Max);
            DrawLines(g, plot, range.Min, range.Max, minTime, maxTime);
            DrawHover(g, plot, range.Min, range.Max, minTime, maxTime);
        }

        private Rectangle GetPlotRect()
        {
            int left = Width < S(520) ? S(46) : S(54);
            int right = Width < S(520) ? S(12) : S(22);
            int bottom = Height < S(280) ? S(32) : S(42);
            int top = S(48 + Math.Max(0, _legendRows - 1) * 22);

            return new Rectangle(
                left,
                top,
                Math.Max(S(80), Width - left - right),
                Math.Max(S(80), Height - top - bottom));
        }

        private void DrawEmpty(Graphics g)
        {
            DrawTitleAndLegend(g);
            DrawEmptyText(g);
        }

        private void DrawEmptyText(Graphics g)
        {
            var dimBrush = UIUtils.GetBrush(_dimTextColor);
            var size = g.MeasureString(EmptyText, Font);
            g.DrawString(EmptyText, Font, dimBrush, (Width - size.Width) / 2, (Height - size.Height) / 2);
        }

        private Font GetTitleFont()
        {
            if (_titleFont == null || !ReferenceEquals(_titleFontSource, Font))
            {
                _titleFont?.Dispose();
                _titleFont = new Font(Font, FontStyle.Bold);
                _titleFontSource = Font;
            }
            return _titleFont;
        }

        private Pen GetDashedLegendPen(Color lineColor, float width)
        {
            int key = HashCode.Combine(lineColor.ToArgb(), (int)MathF.Round(width * 10f));
            if (!_dashedLegendPens.TryGetValue(key, out var pen))
            {
                if (_dashedLegendPens.Count >= 32)
                {
                    foreach (var p in _dashedLegendPens.Values) p.Dispose();
                    _dashedLegendPens.Clear();
                }
                pen = new Pen(lineColor, width) { DashStyle = DashStyle.Dot };
                _dashedLegendPens[key] = pen;
            }
            return pen;
        }

        private void DrawTitleAndLegend(Graphics g)
        {
            _legendHits.Clear();

            var titleBrush = UIUtils.GetBrush(_textColor);
            var titleFont = GetTitleFont();

            if (!string.IsNullOrEmpty(Title))
                g.DrawString(Title, titleFont, titleBrush, S(16), S(12));

            int maxRight = Math.Max(S(180), Width - S(16));
            int x = Math.Max(S(160), (int)g.MeasureString(Title, titleFont).Width + S(30));
            int y = S(13);
            int rowHeight = S(22);
            int rows = 1;

            for (int i = 0; i < _series.Count; i++)
            {
                var s = _series[i];
                int textWidth = (int)g.MeasureString(s.Label, Font).Width;
                int itemWidth = Math.Min(S(170), Math.Max(S(82), textWidth + S(48)));

                if (x + itemWidth > maxRight && x > S(16))
                {
                    x = S(16);
                    y += rowHeight;
                    rows++;
                }

                bool hidden = _hiddenKeys.Contains(s.Key);
                bool highlighted = IsHighlighted(s);
                Color lineColor = hidden ? Color.FromArgb(80, s.Color) : s.Color;
                Color textColor = hidden ? Color.FromArgb(105, _dimTextColor) : (highlighted ? _textColor : _dimTextColor);

                float lineW = hidden ? Math.Max(1f, SF(1)) : Math.Max(1f, SF(2));
                var pen = hidden ? GetDashedLegendPen(lineColor, lineW) : UIUtils.GetPen(lineColor, lineW);
                g.DrawLine(pen, x, y + S(9), x + S(18), y + S(9));

                var textRect = new RectangleF(x + S(24), y - S(4), itemWidth - S(28), rowHeight);
                g.DrawString(s.Label, Font, UIUtils.GetBrush(textColor), textRect, _legendFormat);

                if (highlighted)
                {
                    var border = UIUtils.GetPen(Color.FromArgb(120, s.Color), 1);
                    g.DrawRectangle(border, x - S(4), y - S(3), itemWidth, rowHeight - S(2));
                }

                if (i < _legendHits.Count)
                {
                    _legendHits[i].Key = s.Key;
                    _legendHits[i].Bounds = new Rectangle(x - S(6), y - S(5), itemWidth + S(4), rowHeight);
                }
                else
                {
                    _legendHits.Add(new LegendHit { Key = s.Key, Bounds = new Rectangle(x - S(6), y - S(5), itemWidth + S(4), rowHeight) });
                }
                x += itemWidth + S(6);
            }

            _legendRows = Math.Max(1, rows);
        }

        private void DrawGrid(Graphics g, Rectangle plot, float minValue, float maxValue, DateTime minTime, DateTime maxTime)
        {
            var gridPen = UIUtils.GetPen(_gridColor, 1);
            var axisPen = UIUtils.GetPen(_axisColor, 1);
            var textBrush = UIUtils.GetBrush(_dimTextColor);

            g.DrawRectangle(axisPen, plot);

            int ySteps = plot.Height < S(180) ? 3 : 4;
            for (int i = 0; i <= ySteps; i++)
            {
                float y = plot.Top + plot.Height * i / (float)ySteps;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);

                float value = maxValue - (maxValue - minValue) * i / ySteps;
                string text = FormatAxisValue(value);
                var size = g.MeasureString(text, Font);
                g.DrawString(text, Font, textBrush, plot.Left - size.Width - S(6), y - size.Height / 2);
            }

            int xSteps = plot.Width < S(360) ? 2 : 4;
            for (int i = 0; i <= xSteps; i++)
            {
                float x = plot.Left + plot.Width * i / (float)xSteps;
                g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);

                DateTime t = minTime.AddSeconds((maxTime - minTime).TotalSeconds * i / xSteps);
                string label = FormatTimeLabel(t, maxTime - minTime);
                var size = g.MeasureString(label, Font);
                g.DrawString(label, Font, textBrush, x - size.Width / 2, plot.Bottom + S(8));
            }
        }

        private void DrawThreshold(Graphics g, Rectangle plot, float minValue, float maxValue)
        {
            if (!Threshold.HasValue || Threshold.Value < minValue || Threshold.Value > maxValue) return;

            float y = ValueToY(Threshold.Value, plot, minValue, maxValue);
            float w = Math.Max(1f, SF(1));
            if (_thresholdPen == null || Math.Abs(_thresholdPenWidth - w) > 0.01f)
            {
                _thresholdPen?.Dispose();
                _thresholdPen = new Pen(Color.FromArgb(210, 210, 75, 75), w) { DashStyle = DashStyle.Dash };
                _thresholdPenWidth = w;
            }
            g.DrawLine(_thresholdPen, plot.Left, y, plot.Right, y);
        }

        private void DrawLines(Graphics g, Rectangle plot, float minValue, float maxValue, DateTime minTime, DateTime maxTime)
        {
            bool hasHighlight = !string.IsNullOrEmpty(_highlightKey);
            bool needRebuildPoints = !_linePointsValid ||
                                     _lastPlotRect != plot ||
                                     _lastMinTime != minTime ||
                                     _lastMaxTime != maxTime ||
                                     _lastMinVal != minValue ||
                                     _lastMaxVal != maxValue;

            if (needRebuildPoints)
            {
                _lastPlotRect = plot;
                _lastMinTime = minTime;
                _lastMaxTime = maxTime;
                _lastMinVal = minValue;
                _lastMaxVal = maxValue;
                _linePointsValid = true;
            }

            // Two passes: non-highlighted first, then highlighted (zero OrderBy/ToList allocation)
            for (int pass = 0; pass < 2; pass++)
            {
                bool drawHighlightedPass = (pass == 1);
                if (drawHighlightedPass && !hasHighlight) break;

                for (int i = 0; i < _visibleSeries.Count; i++)
                {
                    var s = _visibleSeries[i];
                    bool highlighted = IsHighlighted(s);
                    if (highlighted != drawHighlightedPass) continue;

                    var pts = s.Points;
                    if (pts.Count == 0) continue;

                    if (!_seriesPointArrays.TryGetValue(s, out var pointArr) || pointArr.Length != pts.Count)
                    {
                        pointArr = new PointF[pts.Count];
                        _seriesPointArrays[s] = pointArr;
                        needRebuildPoints = true;
                    }

                    if (needRebuildPoints)
                    {
                        for (int j = 0; j < pts.Count; j++)
                        {
                            var p = pts[j];
                            pointArr[j] = new PointF(TimeToX(p.Time, plot, minTime, maxTime), ValueToY(p.Avg, plot, minValue, maxValue));
                        }
                    }

                    Color color = hasHighlight && !highlighted ? Color.FromArgb(95, s.Color) : s.Color;
                    float width = highlighted ? Math.Max(2f, SF(3)) : Math.Max(1f, SF(2));

                    if (pointArr.Length == 1)
                    {
                        float r = highlighted ? SF(4) : SF(3);
                        g.FillEllipse(UIUtils.GetBrush(color), pointArr[0].X - r, pointArr[0].Y - r, r * 2, r * 2);
                    }
                    else
                    {
                        g.DrawLines(UIUtils.GetPen(color, width), pointArr);
                    }
                }
            }
        }

        private static TrendChartPoint? FindPointByTime(List<TrendChartPoint> sortedPoints, DateTime time)
        {
            int lo = 0, hi = sortedPoints.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                DateTime t = sortedPoints[mid].Time;
                if (t == time) return sortedPoints[mid];
                if (t < time) lo = mid + 1;
                else hi = mid - 1;
            }
            return null;
        }

        private void DrawHover(Graphics g, Rectangle plot, float minValue, float maxValue, DateTime minTime, DateTime maxTime)
        {
            if (!_hoverTime.HasValue) return;

            DateTime hoverVal = _hoverTime.Value;
            float x = TimeToX(hoverVal, plot, minTime, maxTime);
            g.DrawLine(UIUtils.GetPen(Color.FromArgb(130, 220, 220, 220), 1), x, plot.Top, x, plot.Bottom);

            _hoverRows.Clear();
            _hoverRows.Add(hoverVal.ToString("MM-dd HH:mm"));
            for (int i = 0; i < _visibleSeries.Count; i++)
            {
                var s = _visibleSeries[i];
                var p = FindPointByTime(s.Points, hoverVal);
                if (p == null) continue;
                _hoverRows.Add($"{s.Label}: {FormatValue(p.Avg, s.Unit)}");
            }
            if (_hoverRows.Count <= 1) return;

            int rowHeight = Font.Height + S(6);
            float maxRowWidth = 0f;
            for (int i = 0; i < _hoverRows.Count; i++)
            {
                float rw = g.MeasureString(_hoverRows[i], Font).Width;
                if (rw > maxRowWidth) maxRowWidth = rw;
            }
            float width = maxRowWidth + S(18);
            float height = _hoverRows.Count * rowHeight + S(10);
            float left = Math.Min(Math.Max(plot.Left + S(8), x + S(12)), plot.Right - width - S(8));
            float top = plot.Top + S(8);

            _hoverPath ??= new GraphicsPath();
            BuildRoundedRect(_hoverPath, new RectangleF(left, top, width, height), S(5));
            g.FillPath(UIUtils.GetBrush(_tooltipBack), _hoverPath);
            g.DrawPath(UIUtils.GetPen(Color.FromArgb(95, 95, 95), 1), _hoverPath);

            var textBrush = UIUtils.GetBrush(_textColor);
            for (int i = 0; i < _hoverRows.Count; i++)
            {
                g.DrawString(_hoverRows[i], Font, textBrush, left + S(9), top + S(6) + i * rowHeight);
            }
        }

        private (float Min, float Max) GetValueRange()
        {
            if (!_hasSeriesPoints && !Threshold.HasValue) return (0, 100);

            float min = _hasSeriesPoints ? _cachedRawMin : Threshold!.Value;
            float max = _hasSeriesPoints ? _cachedRawMax : Threshold!.Value;
            if (Threshold.HasValue)
            {
                float t = Threshold.Value;
                if (t < min) min = t;
                if (t > max) max = t;
            }

            if (Math.Abs(max - min) < 0.01f)
            {
                max += 1;
                min -= 1;
            }

            float padding = Math.Max(1, (max - min) * 0.12f);
            min = Math.Max(0, min - padding);
            max += padding;
            return (min, max);
        }

        private bool IsHighlighted(TrendChartSeries s)
        {
            return _highlightKey != null && s.Key.Equals(_highlightKey, StringComparison.OrdinalIgnoreCase);
        }

        private string? HitTestLegend(Point location)
        {
            foreach (var hit in _legendHits)
            {
                if (hit.Bounds.Contains(location)) return hit.Key;
            }
            return null;
        }

        private static float TimeToX(DateTime time, Rectangle plot, DateTime minTime, DateTime maxTime)
        {
            double span = Math.Max(1, (maxTime - minTime).TotalSeconds);
            double pos = (time - minTime).TotalSeconds / span;
            return plot.Left + (float)(plot.Width * pos);
        }

        private static float ValueToY(float value, Rectangle plot, float minValue, float maxValue)
        {
            float span = Math.Max(0.0001f, maxValue - minValue);
            float pos = (value - minValue) / span;
            return plot.Bottom - plot.Height * pos;
        }

        private static string FormatAxisValue(float value)
        {
            if (value >= 100) return value.ToString("0");
            if (value >= 10) return value.ToString("0.#");
            return value.ToString("0.##");
        }

        private static string FormatValue(float value, string unit)
        {
            string val = value >= 100 ? value.ToString("0") : value.ToString("0.#");
            return string.IsNullOrEmpty(unit) ? val : val + unit;
        }

        private static string FormatTimeLabel(DateTime time, TimeSpan span)
        {
            return span.TotalDays >= 2 ? time.ToString("MM-dd HH:mm") : time.ToString("HH:mm");
        }

        private static void BuildRoundedRect(GraphicsPath path, RectangleF rect, float radius)
        {
            path.Reset();
            float d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
        }

        private int S(int pixel)
        {
            return Math.Max(1, (int)Math.Round(pixel * (DeviceDpi > 0 ? DeviceDpi : 96) / 96f));
        }

        private float SF(float pixel)
        {
            return pixel * (DeviceDpi > 0 ? DeviceDpi : 96) / 96f;
        }

        private sealed class LegendHit
        {
            public string Key { get; set; } = "";
            public Rectangle Bounds { get; set; }
        }
    }
}
