using System.Buffers;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;

namespace LiteMonitor.src.WebServer
{
    /// <summary>
    /// 安卓 APP 专用只读数据接口（默认 8088 端口），与网页服务完全独立。
    /// <para>GET /api/perf  → { "sys": {...}, "perf": {...} }</para>
    /// <para>GET /api/ping  → { "ok": true }</para>
    /// </summary>
    public sealed class PerfApiServer : IDisposable
    {
        public static PerfApiServer? Instance { get; private set; }

        private readonly Settings _cfg;
        private TcpListener? _listener;
        private volatile bool _isRunning;
        private int _port = -1;

        public bool IsRunning => _isRunning;
        public int CurrentRunningPort => _isRunning ? _port : -1;
        public string CurrentPassword { get; private set; } = "";

        public PerfApiServer(Settings cfg)
        {
            _cfg = cfg;
            Instance = this;
        }

        public bool Start(out string errorMsg)
        {
            errorMsg = "";
            if (_isRunning) return true;
            if (!_cfg.AppServerEnabled) return true;

            int port = _cfg.AppServerPort;
            if (port <= 0 || port > 65535)
            {
                errorMsg = "Invalid port: " + port;
                return false;
            }

            try
            {
                try
                {
                    _listener = new TcpListener(IPAddress.IPv6Any, port);
                    _listener.Server.DualMode = true;
                    _listener.Start();
                }
                catch (Exception)
                {
                    _listener = new TcpListener(IPAddress.Any, port);
                    _listener.Start();
                }

                _port = port;
                _isRunning = true;
                CurrentPassword = _cfg.WebServerPassword;

                Task.Run(ListenLoop);
                return true;
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                Debug.WriteLine("PerfApiServer Start Error: " + ex.Message);
                try { _listener?.Stop(); } catch { }
                _listener = null;
                _isRunning = false;
                _port = -1;
                return false;
            }
        }

        public void Stop()
        {
            _isRunning = false;
            _port = -1;
            try { _listener?.Stop(); } catch { }
            _listener = null;
        }

        public void Dispose() => Stop();

        private async Task ListenLoop()
        {
            while (_isRunning)
            {
                TcpListener? listener = _listener;
                if (listener == null) break;

                try
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    _ = HandleClientAsync(client);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { Debug.WriteLine("PerfApiServer: " + ex.Message); }
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;

                    NetworkStream stream = client.GetStream();
                    string? head = await ReadHeadAsync(stream);
                    if (head == null) return;

                    string[] lines = head.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length == 0) return;

                    string[] parts = lines[0].Split(' ');
                    if (parts.Length < 2) return;

                    string method = parts[0].ToUpperInvariant();
                    string target = parts[1];
                    string path = target;
                    string query = "";
                    int qIdx = target.IndexOf('?');
                    if (qIdx >= 0)
                    {
                        path = target.Substring(0, qIdx);
                        query = target.Substring(qIdx + 1);
                    }

                    if (method == "OPTIONS")
                    {
                        await SendAsync(stream, 204, "No Content", "text/plain; charset=utf-8", Array.Empty<byte>());
                        return;
                    }

                    if (method != "GET" && method != "HEAD")
                    {
                        await SendJsonAsync(stream, 405, "Method Not Allowed", "{\"error\":\"method\"}");
                        return;
                    }

                    if (path.Equals("/api/ping", StringComparison.OrdinalIgnoreCase))
                    {
                        await SendJsonAsync(stream, 200, "OK", "{\"ok\":true}");
                        return;
                    }

                    if (!path.Equals("/api/perf", StringComparison.OrdinalIgnoreCase))
                    {
                        await SendJsonAsync(stream, 404, "Not Found", "{\"error\":\"not_found\",\"hint\":\"/api/perf\"}");
                        return;
                    }

                    if (!CheckAuth(query, head))
                    {
                        await SendJsonAsync(stream, 401, "Unauthorized", "{\"error\":\"auth\"}");
                        return;
                    }

                    byte[] json = BuildSnapshotJson();
                    if (method == "HEAD")
                    {
                        await SendAsync(stream, 200, "OK", "application/json; charset=utf-8", Array.Empty<byte>(), json.Length);
                        return;
                    }
                    await SendAsync(stream, 200, "OK", "application/json; charset=utf-8", json);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("PerfApiServer client error: " + ex.Message);
            }
        }

        private static async Task<string?> ReadHeadAsync(NetworkStream stream)
        {
            byte[] buf = new byte[8192];
            var sb = new StringBuilder();
            int total = 0;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (total < buf.Length)
            {
                int n = await stream.ReadAsync(buf.AsMemory(0, Math.Min(1024, buf.Length - total)), cts.Token);
                if (n <= 0) break;
                total += n;
                sb.Append(Encoding.ASCII.GetString(buf, 0, n));

                string text = sb.ToString();
                if (text.Contains("\r\n\r\n", StringComparison.Ordinal))
                    return text.Substring(0, text.IndexOf("\r\n\r\n", StringComparison.Ordinal));
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        private bool CheckAuth(string query, string head)
        {
            string expected = _cfg.WebServerPassword;
            if (string.IsNullOrEmpty(expected)) return true;

            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                if (!pair.AsSpan(0, eq).Equals("pwd", StringComparison.OrdinalIgnoreCase)) continue;
                string value = Uri.UnescapeDataString(pair.Substring(eq + 1));
                if (value == expected) return true;
            }

            foreach (string line in head.Split("\r\n"))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                if (!line.AsSpan(0, colon).Trim().Equals("X-Pwd", StringComparison.OrdinalIgnoreCase)) continue;
                if (line.Substring(colon + 1).Trim() == expected) return true;
            }

            return false;
        }

        private byte[] BuildSnapshotJson()
        {
            try
            {
                return BuildSnapshotJsonCore();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("PerfApiServer build error: " + ex);
                return Encoding.UTF8.GetBytes("{\"sys\":{\"api\":\"1.0\"},\"perf\":null}");
            }
        }

        private byte[] BuildSnapshotJsonCore()
        {
            var buffer = new ArrayBufferWriter<byte>(16 * 1024);
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();

                writer.WriteStartObject("sys");
                string ip = "127.0.0.1";
                try { ip = HardwareMonitor.Instance?.GetNetworkIP() ?? ip; } catch { }
                writer.WriteString("ip", ip);
                writer.WriteString("host", Environment.MachineName);
                writer.WriteNumber("port", _port);
                writer.WriteString("uptime", (DateTime.Now - Process.GetCurrentProcess().StartTime).ToString(@"hh\:mm\:ss"));
                writer.WriteNumber("refresh", Math.Clamp(_cfg.WebRefreshMs, 200, 1500));
                writer.WriteString("api", "1.0");
                writer.WriteEndObject();

                try
                {
                    WritePerfSafe(writer);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("PerfApiServer snapshot error: " + ex.Message);
                }

                writer.WriteEndObject();
            }
            return buffer.WrittenSpan.ToArray();
        }

        /// <summary>
        /// 在独立缓冲区生成 perf 段，失败时只写 null，避免半截 JSON 破坏整个响应。
        /// </summary>
        private static void WritePerfSafe(Utf8JsonWriter writer)
        {
            byte[] head = Encoding.UTF8.GetBytes("{\"perf\":");
            try
            {
                var perfBuffer = new ArrayBufferWriter<byte>(32 * 1024);
                using (var perfWriter = new Utf8JsonWriter(perfBuffer))
                {
                    // PerfSnapshotWriter 会写 "perf" 这个属性，必须先有外层对象
                    perfWriter.WriteStartObject();
                    PerfSnapshotWriter.Write(perfWriter);
                    perfWriter.WriteEndObject();
                }

                ReadOnlySpan<byte> span = perfBuffer.WrittenSpan;
                if (span.Length > head.Length + 1 && span.StartsWith(head))
                {
                    ReadOnlySpan<byte> inner = span.Slice(head.Length, span.Length - head.Length - 1);
                    writer.WritePropertyName("perf");
                    writer.WriteRawValue(inner, skipInputValidation: true);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("PerfApiServer perf error: " + ex.Message);
            }

            writer.WriteNull("perf");
        }

        private static Task SendJsonAsync(NetworkStream stream, int code, string reason, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            return SendAsync(stream, code, reason, "application/json; charset=utf-8", body);
        }

        private static async Task SendAsync(NetworkStream stream, int code, string reason, string contentType, byte[] body, int? contentLength = null)
        {
            int len = contentLength ?? body.Length;
            var sb = new StringBuilder(256);
            sb.Append("HTTP/1.1 ").Append(code).Append(' ').Append(reason).Append("\r\n");
            sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
            sb.Append("Content-Length: ").Append(len).Append("\r\n");
            sb.Append("Cache-Control: no-store\r\n");
            sb.Append("Access-Control-Allow-Origin: *\r\n");
            sb.Append("Access-Control-Allow-Headers: *\r\n");
            sb.Append("Access-Control-Allow-Methods: GET, HEAD, OPTIONS\r\n");
            sb.Append("Connection: close\r\n\r\n");

            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(head);
            if (body.Length > 0)
                await stream.WriteAsync(body);
            await stream.FlushAsync();
        }
    }
}
