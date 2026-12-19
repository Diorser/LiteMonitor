using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;

namespace LiteMonitor.src.Core
{
    /// <summary>
    /// LiteMonitor UI Utilities (Refactored)
    /// Logic delegated to MetricUtils.
    /// This class now focuses on GDI+ Rendering helpers and Resource Management.
    /// </summary>
    public static class UIUtils
    {
        // ============================================================
        // 1. String Interning (Memory Optimization)
        // ============================================================
        private static readonly Dictionary<string, string> _stringPool = new(StringComparer.Ordinal);
        private static readonly object _poolLock = new object();

        public static string Intern(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            lock (_poolLock)
            {
                if (_stringPool.TryGetValue(str, out var pooled)) return pooled;
                _stringPool[str] = str;
                return str;
            }
        }

        public static void ClearStringPool()
        {
            lock (_poolLock) _stringPool.Clear();
        }

        // ============================================================
        // 2. DPI Scaling
        // ============================================================
        public static float ScaleFactor { get; set; } = 1.0f;

        public static int S(int px) => (int)(px * ScaleFactor);
        public static float S(float px) => px * ScaleFactor;
        public static Size S(Size size) => new Size(S(size.Width), S(size.Height));
        public static Padding S(Padding p) => new Padding(S(p.Left), S(p.Top), S(p.Right), S(p.Bottom));

        // ============================================================
        // 3. GDI+ Resource Cache (Brushes, Pens & Fonts)
        // ============================================================
        private readonly record struct PenKey(int Argb, int WidthTenths);

        private readonly struct FontKey : IEquatable<FontKey>
        {
            public readonly string Family;
            public readonly float Size;
            public readonly bool Bold;

            public FontKey(string family, float size, bool bold)
            {
                Family = family ?? "";
                Size = size;
                Bold = bold;
            }

            public bool Equals(FontKey other) =>
                Bold == other.Bold &&
                Size.Equals(other.Size) &&
                string.Equals(Family, other.Family, StringComparison.OrdinalIgnoreCase);

            public override bool Equals(object? obj) => obj is FontKey other && Equals(other);

            public override int GetHashCode()
            {
                var hc = new HashCode();
                hc.Add(Family, StringComparer.OrdinalIgnoreCase);
                hc.Add(Size);
                hc.Add(Bold);
                return hc.ToHashCode();
            }
        }

        private static readonly Dictionary<string, SolidBrush> _brushCache = new(16);
        private static readonly Dictionary<int, SolidBrush> _argbBrushCache = new(32);
        private static readonly Dictionary<PenKey, Pen> _penCache = new(16);
        private static readonly Dictionary<FontKey, Font> _fontCache = new(16);
        private static readonly object _brushLock = new object();
        private const int MAX_BRUSH_CACHE = 32;
        private const int MAX_ARGB_BRUSH_CACHE = 64;
        private const int MAX_PEN_CACHE = 64;

        private static long _brushCacheHits;
        private static long _brushCacheMisses;
        private static long _penCacheHits;
        private static long _penCacheMisses;
        private static long _fontCacheHits;
        private static long _fontCacheMisses;
        private static int _cacheGeneration;

        public static long BrushCacheHits => _brushCacheHits;
        public static long BrushCacheMisses => _brushCacheMisses;
        public static long PenCacheHits => _penCacheHits;
        public static long PenCacheMisses => _penCacheMisses;
        public static long FontCacheHits => _fontCacheHits;
        public static long FontCacheMisses => _fontCacheMisses;
        public static int CacheGeneration => Volatile.Read(ref _cacheGeneration);

        [ThreadStatic]
        private static GraphicsPath? t_scratchPath;

        public static Pen GetPen(Color color, float width = 1.0f)
        {
            var key = new PenKey(color.ToArgb(), (int)MathF.Round(width * 10f));
            lock (_brushLock)
            {
                if (_penCache.TryGetValue(key, out var pen))
                {
                    _penCacheHits++;
                    return pen;
                }

                _penCacheMisses++;
                if (_penCache.Count >= MAX_PEN_CACHE)
                {
                    foreach (var p in _penCache.Values) p.Dispose();
                    _penCache.Clear();
                }
                pen = new Pen(color, width);
                _penCache[key] = pen;
                return pen;
            }
        }

        public static SolidBrush GetBrush(Color color)
        {
            if (color.A == 0) return (SolidBrush)Brushes.Transparent;

            int argb = color.ToArgb();
            lock (_brushLock)
            {
                if (_argbBrushCache.TryGetValue(argb, out var br))
                {
                    _brushCacheHits++;
                    return br;
                }

                _brushCacheMisses++;
                if (_argbBrushCache.Count >= MAX_ARGB_BRUSH_CACHE)
                {
                    foreach (var old in _argbBrushCache.Values) old.Dispose();
                    _argbBrushCache.Clear();
                }

                br = new SolidBrush(color);
                _argbBrushCache[argb] = br;
                return br;
            }
        }

        public static SolidBrush GetBrush(string color)
        {
            if (string.IsNullOrEmpty(color)) return (SolidBrush)Brushes.Transparent;

            lock (_brushLock)
            {
                if (_brushCache.TryGetValue(color, out var br))
                {
                    _brushCacheHits++;
                    return br;
                }

                _brushCacheMisses++;
                if (_brushCache.Count >= MAX_BRUSH_CACHE)
                {
                    foreach (var oldBrush in _brushCache.Values) oldBrush.Dispose();
                    _brushCache.Clear();
                }

                br = new SolidBrush(ThemeManager.ParseColor(color));
                _brushCache[color] = br;
                return br;
            }
        }

        public static Font GetFont(string familyName, float size, bool bold)
        {
            var key = new FontKey(familyName, size, bold);
            lock (_brushLock)
            {
                if (_fontCache.TryGetValue(key, out var font))
                {
                    _fontCacheHits++;
                    return font;
                }

                _fontCacheMisses++;
                try
                {
                    var style = bold ? FontStyle.Bold : FontStyle.Regular;
                    font = new Font(familyName, size, style);
                }
                catch
                {
                    font = new Font(SystemFonts.DefaultFont.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular);
                }
                _fontCache[key] = font;
                return font;
            }
        }

        public static void ClearBrushCache()
        {
            lock (_brushLock)
            {
                foreach (var b in _brushCache.Values) b.Dispose();
                _brushCache.Clear();

                foreach (var b in _argbBrushCache.Values) b.Dispose();
                _argbBrushCache.Clear();

                foreach (var p in _penCache.Values) p.Dispose();
                _penCache.Clear();

                foreach (var f in _fontCache.Values) f.Dispose();
                _fontCache.Clear();

                Interlocked.Increment(ref _cacheGeneration);
            }

            if (t_scratchPath != null)
            {
                t_scratchPath.Dispose();
                t_scratchPath = null;
            }
        }

        // ============================================================
        // 4. Theme Helpers
        // ============================================================

        public static Color GetStateColor(int state, Theme t, bool isValueText = true)
        {
            if (state == MetricUtils.STATE_CRIT) return ThemeManager.ParseColor(isValueText ? t.Color.ValueCrit : t.Color.BarHigh);
            if (state == MetricUtils.STATE_WARN) return ThemeManager.ParseColor(isValueText ? t.Color.ValueWarn : t.Color.BarMid);
            return ThemeManager.ParseColor(t.Color.ValueSafe);
        }

        // ============================================================
        // 5. Drawing Helpers
        // ============================================================

        private static GraphicsPath GetScratchPath()
        {
            return t_scratchPath ??= new GraphicsPath();
        }

        private static void BuildRoundRectPath(GraphicsPath p, Rectangle r, int radius)
        {
            p.Reset();
            if (r.Width <= 0 || r.Height <= 0) return;

            if (radius <= 0)
            {
                p.AddRectangle(r);
                return;
            }

            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;

            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            BuildRoundRectPath(p, r, radius);
            return p;
        }

        public static void FillRoundRect(Graphics g, Rectangle r, int radius, Color c)
        {
            if (r.Width <= 0 || r.Height <= 0 || c.A == 0) return;

            var brush = GetBrush(c);
            if (radius <= 0)
            {
                g.FillRectangle(brush, r);
                return;
            }

            var path = GetScratchPath();
            BuildRoundRectPath(path, r, radius);
            g.FillPath(brush, path);
        }

        public static void DrawBar(Graphics g, MetricItem item, Theme t)
        {
            if (item.BarRect.Width <= 0 || item.BarRect.Height <= 0) return;

            var path = GetScratchPath();

            // Background
            int bgRadius = item.BarRect.Height / 2;
            var bgBrush = GetBrush(t.Color.BarBackground);
            if (bgRadius <= 0)
            {
                g.FillRectangle(bgBrush, item.BarRect);
            }
            else
            {
                BuildRoundRectPath(path, item.BarRect, bgRadius);
                g.FillPath(bgBrush, path);
            }

            // 2. Value Bar
            // [Refactor] CachedPercent already includes visual correction (min 5%, max 100%) via MetricUtils.GetProgressValue
            double percent = item.CachedPercent;

            int w = (int)(item.BarRect.Width * percent);
            if (w < 1 && percent > 0) w = 1; // 绝对防御：只要有百分比，至少画1像素

            if (w > 0)
            {
                Rectangle bar = new Rectangle(item.BarRect.X, item.BarRect.Y, w, item.BarRect.Height);
                if (bar.Width > 0 && bar.Height > 0)
                {
                    Color barColor = GetStateColor(item.CachedColorState, t, false);
                    var fgBrush = GetBrush(barColor);
                    int fgRadius = bar.Height / 2;
                    if (fgRadius <= 0)
                    {
                        g.FillRectangle(fgBrush, bar);
                    }
                    else
                    {
                        BuildRoundRectPath(path, bar, fgRadius);
                        g.FillPath(fgBrush, path);
                    }
                }
            }
        }
    }
}
