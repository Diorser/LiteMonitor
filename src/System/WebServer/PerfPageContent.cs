namespace LiteMonitor.src.WebServer
{
    /// <summary>
    /// Windows 任务管理器「性能」标签页风格网页。
    /// <para>自动识别多磁盘 / 多网卡 / 多显卡，字段无数据时自动隐藏；刷新间隔可调（200~1500ms）。</para>
    /// </summary>
    public static class PerfPageContent
    {
        public const string Html = """
<!DOCTYPE html>
<html lang='zh-CN'>
<head>
<meta charset='UTF-8'>
<meta name='viewport' content='width=device-width, initial-scale=1.0'>
{{FAVICON}}
<title>LiteMonitor · 性能</title>
<style>
:root {
    --bg: #ffffff;
    --panel: #ffffff;
    --hover: #f4f4f4;
    --active: #eaeaea;
    --border: #e6e6e6;
    --grid: #ededed;
    --text: #1a1a1a;
    --sub: #6b6b6b;
    --accent: #0067c0;
    --thumb: #ffffff;
    --fill: rgba(43, 124, 211, .22);
}
@media (prefers-color-scheme: dark) {
    :root {
        --bg: #1f1f1f; --panel: #1f1f1f; --hover: #2a2a2a; --active: #333333;
        --border: #383838; --grid: #303030; --text: #ebebeb; --sub: #a0a0a0;
        --accent: #4cc2ff; --thumb: #191919; --fill: rgba(76, 194, 255, .20);
    }
}
* { box-sizing: border-box; }
html, body { height: 100%; margin: 0; }
body {
    background: var(--bg); color: var(--text);
    font-family: "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei", system-ui, sans-serif;
    font-size: 13px; display: flex; flex-direction: column; overflow: hidden;
}
.titlebar { height: 40px; flex: 0 0 40px; display: flex; align-items: center; justify-content: space-between; padding: 0 10px 0 16px; }
.tb-title { font-size: 15px; font-weight: 600; }
.tb-right { display: flex; align-items: center; gap: 4px; }
.conn { font-size: 12px; color: var(--sub); display: flex; align-items: center; gap: 6px; margin-right: 6px; }
.dot { width: 7px; height: 7px; border-radius: 50%; background: #d9534f; }
.dot.live { background: #4caf50; }
.icon-btn {
    width: 34px; height: 30px; border: none; border-radius: 4px; background: transparent;
    color: var(--text); cursor: pointer; font-size: 15px; line-height: 1;
    display: flex; align-items: center; justify-content: center;
}
.icon-btn:hover { background: var(--hover); }

.pop {
    position: fixed; top: 42px; right: 10px; z-index: 30; width: 320px; padding: 14px;
    background: var(--panel); border: 1px solid var(--border); border-radius: 6px;
    box-shadow: 0 8px 24px rgba(0,0,0,.18);
}
.pop.hidden { display: none; }
.pop-title { font-size: 13px; font-weight: 600; margin-bottom: 12px; }
.pop-label { font-size: 12px; color: var(--sub); margin: 12px 0 6px; }
.pop-label:first-of-type { margin-top: 0; }
.seg { display: flex; gap: 6px; }
.seg-btn {
    flex: 1; padding: 7px 6px; font-size: 12px; cursor: pointer;
    background: transparent; color: var(--text); border: 1px solid var(--border); border-radius: 4px;
}
.seg-btn:hover { background: var(--hover); }
.seg-btn.active { background: var(--accent); color: #fff; border-color: var(--accent); font-weight: 600; }
.range-row { display: flex; align-items: center; gap: 10px; }
.range-row input[type=range] { flex: 1; }
.range-val { width: 66px; text-align: right; font-variant-numeric: tabular-nums; }
.pop-hint { margin-top: 10px; font-size: 11px; color: var(--sub); }

.layout { flex: 1; display: flex; min-height: 0; }
.sidebar { width: 206px; flex: 0 0 206px; overflow-y: auto; padding: 2px 6px 12px; }
.nav-item {
    display: flex; align-items: center; gap: 10px; padding: 6px; cursor: pointer;
    border: 1px solid var(--border); background: var(--panel); margin-bottom: 6px;
}
.nav-item:hover { background: var(--hover); }
.nav-item.active { background: var(--active); border-color: #8a8a8a; }
.mini { width: 44px; height: 44px; flex: 0 0 44px; background: var(--thumb); border: 1px solid var(--border); }
.nav-text { min-width: 0; line-height: 16px; }
.nav-name { font-size: 13px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.nav-sub { font-size: 11px; color: var(--sub); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }

.content { flex: 1; min-width: 0; padding: 6px 22px 18px; overflow-y: auto; display: flex; flex-direction: column; }
.head { display: flex; align-items: baseline; justify-content: space-between; gap: 16px; margin-bottom: 2px; }
.dev-title { font-size: 28px; font-weight: 400; margin: 0; white-space: nowrap; }
.dev-model { font-size: 13px; text-align: right; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

.charts { display: flex; flex-direction: column; gap: 10px; }
.chart-sec { display: flex; flex-direction: column; gap: 2px; }
.chart-head { display: flex; align-items: baseline; justify-content: space-between; gap: 12px; }
.chart-title { font-size: 13px; }
.chart-pick {
    font-size: 13px; color: var(--text); background: transparent; border: 1px solid transparent;
    border-radius: 3px; padding: 1px 2px; cursor: pointer; max-width: 70%;
}
.chart-pick:hover { border-color: var(--border); background: var(--hover); }
.chart-val { font-size: 11px; color: var(--sub); font-variant-numeric: tabular-nums; }
.chart-box { position: relative; border: 1px solid var(--border); background: var(--panel); }
.chart-box canvas { display: block; width: 100%; height: 100%; }
.chart-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 10px 12px; }

.details { margin-top: 14px; display: flex; gap: 34px; align-items: flex-start; flex-wrap: wrap; }
.metrics { display: grid; grid-auto-flow: column; grid-template-rows: repeat(2, auto); gap: 6px 34px; }
.m { min-width: 86px; }
.m-l { font-size: 12px; color: var(--sub); margin-bottom: 1px; white-space: nowrap; }
.m-v { font-size: 22px; font-weight: 400; font-variant-numeric: tabular-nums; white-space: nowrap; }
.m.big .m-v { font-size: 26px; }
.fields { min-width: 250px; padding-top: 1px; }
.frow { display: flex; justify-content: space-between; gap: 26px; padding: 1px 0; line-height: 17px; }
.fk { color: var(--sub); white-space: nowrap; }
.fv { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; }
.empty { color: var(--sub); padding: 12px 0; }

.comp { margin-top: 8px; }
.comp-title { font-size: 12px; color: var(--sub); margin-bottom: 4px; }
.comp-bar { display: flex; height: 34px; border: 1px solid var(--accent); }
.comp-seg { height: 100%; }
.comp-legend { display: flex; gap: 16px; margin-top: 4px; font-size: 11px; color: var(--sub); }
.comp-legend i { display: inline-block; width: 8px; height: 8px; margin-right: 5px; border: 1px solid var(--border); }

.modal-overlay { position: fixed; inset: 0; z-index: 50; background: rgba(0,0,0,.45); display: none; align-items: center; justify-content: center; }
.modal { width: 300px; padding: 20px; background: var(--panel); border: 1px solid var(--border); border-radius: 6px; }
.modal h3 { margin: 0 0 12px; font-size: 14px; }
.inp { width: 100%; padding: 8px; margin-bottom: 12px; background: var(--bg); color: var(--text); border: 1px solid var(--border); border-radius: 4px; outline: none; }
.inp.error { border-color: #d9534f; }
.btn { width: 100%; padding: 8px; cursor: pointer; background: var(--accent); color: #fff; font-weight: 600; border: none; border-radius: 4px; }
</style>
</head>
<body>

<div class='titlebar'>
    <div class='tb-title' id='tb-title'>性能</div>
    <div class='tb-right'>
        <span class='conn'><i class='dot' id='dot'></i><span id='conn-text'>连接中</span></span>
        <button class='icon-btn' id='gear' title='设置 / Settings'>&#9881;</button>
    </div>
</div>

<div class='pop hidden' id='settings'>
    <div class='pop-title'>设置 / Settings</div>
    <div class='pop-label'>界面风格 / Interface</div>
    <div class='seg'>
        <button class='seg-btn' id='mode-perf'>任务管理器风格</button>
        <button class='seg-btn' id='mode-classic'>原版看板</button>
    </div>
    <div class='pop-label'>刷新间隔 / Refresh interval</div>
    <div class='range-row'>
        <input type='range' id='refresh' min='200' max='1500' step='50' value='1000' />
        <span class='range-val' id='refresh-val'>1000 ms</span>
    </div>
    <div class='pop-hint'>切换后所有已打开的页面会自动刷新</div>
</div>

<div class='layout'>
    <nav class='sidebar' id='sidebar'></nav>
    <section class='content'>
        <div class='head'>
            <h1 class='dev-title' id='dev-title'>--</h1>
            <div class='dev-model' id='dev-model'></div>
        </div>
        <div class='charts' id='charts'></div>
        <div id='composition'></div>
        <div class='details' id='details'></div>
    </section>
</div>

<div id='auth-modal' class='modal-overlay'>
    <div class='modal'>
        <h3>访问密码 / Password</h3>
        <input type='password' id='pwd-input' class='inp' placeholder='输入密码 / Enter Password...' />
        <button class='btn' id='pwd-ok'>连接 / Connect</button>
    </div>
</div>

<script>
const AUTH_REQUIRED = {{AUTH_REQUIRED}};
const PAGE_MODE = '{{UI_MODE}}';
let pwd = localStorage.getItem('ws_pwd') || '';

const ZH = (navigator.language || 'zh').toLowerCase().indexOf('zh') === 0;
const t = (zh, en) => ZH ? zh : en;

const WINDOW_MS = 30000;
const COLORS = { cpu: '#2b7cd3', mem: '#2b7cd3', disk: '#6aa84f', net: '#d6336c', net2: '#e59aae', gpu: '#a06fd4', comp: ['#cfe3f7', '#2b7cd3', '#7fa9d8', '#ffffff'] };

let latest = null;
let selected = null;
let devices = [];
let ws = null;
let reconnectTimer = null;
let refreshMs = 1000;
const hist = {};

// ---------- 格式化 ----------
const isNum = v => typeof v === 'number' && isFinite(v);
const pct = v => isNum(v) ? Math.round(v) + '%' : null;
const pct1 = v => isNum(v) ? v.toFixed(1) + '%' : null;
const ghz = v => isNum(v) ? (v / 1000).toFixed(2) + ' GHz' : null;
const mhz = v => isNum(v) ? Math.round(v) + ' MHz' : null;
const mts = v => isNum(v) ? Math.round(v) + ' MT/' + t('秒', 's') : null;
const gb = v => isNum(v) ? v.toFixed(1) + ' GB' : null;
const gb0 = v => isNum(v) ? Math.round(v) + ' GB' : null;
const mb = v => isNum(v) ? Math.round(v) + ' MB' : null;
const degc = v => isNum(v) ? Math.round(v) + ' °C' : null;
const watt = v => isNum(v) ? v.toFixed(1) + ' W' : null;
const volt = v => isNum(v) ? v.toFixed(3) + ' V' : null;
const rpm = v => isNum(v) ? Math.round(v) + ' RPM' : null;
const msVal = v => isNum(v) ? v.toFixed(1) + ' ' + t('毫秒', 'ms') : null;
const int = v => isNum(v) ? String(Math.round(v)) : null;
const bool = v => typeof v === 'boolean' ? (v ? t('是', 'Yes') : t('否', 'No')) : null;
const str = v => (typeof v === 'string' && v.trim() !== '') ? v : null;
const cacheSize = v => isNum(v) ? (v >= 1024 ? (v / 1024).toFixed(1) + ' MB' : Math.round(v) + ' KB') : null;

function uptime(sec) {
    if (!isNum(sec)) return null;
    const d = Math.floor(sec / 86400);
    const h = Math.floor(sec % 86400 / 3600);
    const m = Math.floor(sec % 3600 / 60);
    const s = Math.floor(sec % 60);
    const pad = n => String(n).padStart(2, '0');
    return d + ':' + pad(h) + ':' + pad(m) + ':' + pad(s);
}

function bytesRate(v) {
    if (!isNum(v)) return null;
    if (v >= 1073741824) return (v / 1073741824).toFixed(1) + ' GB/' + t('秒', 's');
    if (v >= 1048576) return (v / 1048576).toFixed(1) + ' MB/' + t('秒', 's');
    if (v >= 1024) return (v / 1024).toFixed(0) + ' KB/' + t('秒', 's');
    return Math.round(v) + ' B/' + t('秒', 's');
}

function bitsRate(v) {
    if (!isNum(v)) return null;
    const b = v * 8;
    if (b >= 1000000000) return (b / 1000000000).toFixed(1) + ' Gbps';
    if (b >= 1000000) return (b / 1000000).toFixed(1) + ' Mbps';
    if (b >= 1000) return (b / 1000).toFixed(0) + ' Kbps';
    return Math.round(b) + ' bps';
}

function linkSpeed(v) {
    if (!isNum(v) || v <= 0) return null;
    if (v >= 1000000000) return (v / 1000000000).toFixed(1) + ' Gbps';
    return (v / 1000000).toFixed(0) + ' Mbps';
}

function pair(a, b, unit, digits) {
    if (!isNum(a)) return null;
    const d = digits === undefined ? 1 : digits;
    return isNum(b) ? a.toFixed(d) + '/' + b.toFixed(d) + ' ' + unit : a.toFixed(d) + ' ' + unit;
}

function slots(d) {
    if (!isNum(d.slotsUsed)) return null;
    return isNum(d.slotsTotal) ? Math.round(d.slotsUsed) + '/' + Math.round(d.slotsTotal) : String(Math.round(d.slotsUsed));
}

// ---------- 设备定义 ----------
function cpuDevice(d) {
    return {
        id: 'cpu', kind: 'cpu', color: COLORS.cpu,
        title: 'CPU', model: d.name,
        sub1: () => [pct(d.load), ghz(d.speed)].filter(Boolean).join(' '),
        sub2: () => null,
        charts: [{ cap: t('% 利用率', '% Utilization'), keys: ['load'], percent: true, max: '100%', main: true }],
        metrics: [
            { l: t('利用率', 'Utilization'), v: () => pct(d.load), big: true },
            { l: t('速度', 'Speed'), v: () => ghz(d.speed), big: true },
            { l: t('进程', 'Processes'), v: () => int(d.procs) },
            { l: t('线程', 'Threads'), v: () => int(d.threads) },
            { l: t('句柄', 'Handles'), v: () => int(d.handles) },
            { l: t('正常运行时间', 'Up time'), v: () => uptime(d.uptimeSec) || str(d.uptime) }
        ],
        fields: [
            [t('基准速度', 'Base speed'), () => ghz(d.base)],
            [t('插槽', 'Sockets'), () => int(d.sockets)],
            [t('内核', 'Cores'), () => int(d.cores)],
            [t('逻辑处理器', 'Logical processors'), () => int(d.logical)],
            [t('虚拟化', 'Virtualization'), () => typeof d.virt === 'boolean' ? (d.virt ? t('已启用', 'Enabled') : t('已禁用', 'Disabled')) : null],
            ['L1 ' + t('缓存', 'cache'), () => cacheSize(d.l1)],
            ['L2 ' + t('缓存', 'cache'), () => cacheSize(d.l2)],
            ['L3 ' + t('缓存', 'cache'), () => cacheSize(d.l3)],
            [t('温度', 'Temperature'), () => degc(d.temp)],
            [t('功耗', 'Power'), () => watt(d.power)],
            [t('电压', 'Voltage'), () => volt(d.voltage)],
            [t('风扇', 'Fan'), () => rpm(d.fan)],
            [t('水泵', 'Pump'), () => rpm(d.pump)]
        ]
    };
}

function memDevice(d) {
    return {
        id: 'mem', kind: 'mem', color: COLORS.mem,
        title: t('内存', 'Memory'), model: '',
        sub1: () => {
            if (!isNum(d.inuse) || !isNum(d.total)) return null;
            return d.inuse.toFixed(1) + '/' + d.total.toFixed(1) + ' GB' + (isNum(d.load) ? ' (' + Math.round(d.load) + '%)' : '');
        },
        sub2: () => null,
        charts: [{ cap: t('内存使用量', 'Memory usage'), keys: ['load'], percent: true, max: gb(d.total), main: true }],
        composition: true,
        metrics: [
            { l: t('使用中', 'In use'), v: () => gb(d.inuse), big: true },
            { l: t('可用', 'Available'), v: () => gb(d.avail), big: true },
            { l: t('已提交', 'Committed'), v: () => pair(d.committed, d.commitLimit, 'GB'), big: true },
            { l: t('已缓存', 'Cached'), v: () => gb(d.cached), big: true },
            { l: t('分页缓冲池', 'Paged pool'), v: () => mb(d.pagedPool), big: true },
            { l: t('非分页缓冲池', 'Non-paged pool'), v: () => mb(d.nonPagedPool), big: true }
        ],
        fields: [
            [t('速度', 'Speed'), () => mts(d.speed)],
            [t('已使用的插槽', 'Slots used'), () => slots(d)],
            [t('外形规格', 'Form factor'), () => str(d.form)],
            [t('为硬件保留的内存', 'Hardware reserved'), () => mb(isNum(d.reserved) ? d.reserved * 1024 : null)],
            [t('温度', 'Temperature'), () => degc(d.temp)]
        ]
    };
}

function diskDevice(d) {
    return {
        id: d.id, kind: 'disk', color: COLORS.disk,
        title: t('磁盘', 'Disk') + ' ' + d.index + (d.letter ? ' (' + d.letter + ')' : ''),
        model: d.name,
        sub1: () => str(d.type),
        sub2: () => pct(d.active),
        charts: [
            { cap: t('活动时间', 'Active time'), keys: ['active'], percent: true, max: '100%', main: true },
            { cap: t('磁盘传输速率', 'Disk transfer rate'), keys: ['read', 'write'], percent: false, rate: 'bytes', h: 92, colors: ['#6aa84f', '#a8d08d'] }
        ],
        metrics: [
            { l: t('活动时间', 'Active time'), v: () => pct(d.active), big: true },
            { l: t('平均响应时间', 'Average response time'), v: () => msVal(d.resp), big: true },
            { l: t('读取速度', 'Read speed'), v: () => bytesRate(d.read), big: true },
            { l: t('写入速度', 'Write speed'), v: () => bytesRate(d.write), big: true }
        ],
        fields: [
            [t('容量', 'Capacity'), () => gb0(d.capacity)],
            [t('已格式化', 'Formatted'), () => gb0(d.formatted)],
            [t('系统磁盘', 'System disk'), () => bool(d.system)],
            [t('页面文件', 'Page file'), () => d.pagefile === true ? t('是', 'Yes') : null],
            [t('类型', 'Type'), () => str(d.type)],
            [t('温度', 'Temperature'), () => degc(d.temp)]
        ]
    };
}

function netDevice(d) {
    return {
        id: d.id, kind: 'net', color: COLORS.net,
        title: d.type === 'Wi-Fi' ? 'Wi-Fi' : t('以太网', 'Ethernet'),
        model: d.desc || d.name,
        sub1: () => {
            const s = bitsRate(d.up), r = bitsRate(d.down);
            if (!s && !r) return null;
            return t('发送', 'Send') + ': ' + (s || '-') + ' ' + t('接收', 'Receive') + ': ' + (r || '-');
        },
        sub2: () => null,
        charts: [{ cap: t('吞吐量', 'Throughput'), keys: ['down', 'up'], percent: false, rate: 'bits', main: true, colors: [COLORS.net, COLORS.net2], dashed: [false, true] }],
        metrics: [
            { l: t('发送', 'Send'), v: () => bitsRate(d.up), big: true },
            { l: t('接收', 'Receive'), v: () => bitsRate(d.down), big: true }
        ],
        fields: [
            [t('适配器名称', 'Adapter name'), () => str(d.name)],
            ['DNS ' + t('名称', 'name'), () => str(d.host)],
            [t('连接类型', 'Connection type'), () => str(d.type)],
            ['SSID', () => str(d.ssid)],
            [t('信号强度', 'Signal strength'), () => pct(d.signal)],
            [t('链接速度', 'Link speed'), () => linkSpeed(d.link)],
            ['IPv4 ' + t('地址', 'address'), () => str(d.ipv4)],
            ['IPv6 ' + t('地址', 'address'), () => str(d.ipv6)]
        ]
    };
}

// GPU 每个窗格可选的监控项
const GPU_METRICS = [
    { key: 'd3d', kind: 'pct', label: () => '3D' },
    { key: 'copy', kind: 'pct', label: () => t('复制', 'Copy') },
    { key: 'vdec', kind: 'pct', label: () => t('视频解码', 'Video decode') },
    { key: 'venc', kind: 'pct', label: () => t('视频编码', 'Video encode') },
    { key: 'load', kind: 'pct', label: () => t('利用率', 'Utilization') },
    { key: 'vramUsed', kind: 'mb', label: () => t('专用 GPU 内存', 'Dedicated GPU memory') },
    { key: 'sharedUsed', kind: 'mb', label: () => t('共享 GPU 内存', 'Shared GPU memory') },
    { key: 'vramLoad', kind: 'pct', label: () => t('显存占用', 'VRAM usage') },
    { key: 'temp', kind: 'c', label: () => t('温度', 'Temperature') },
    { key: 'vramTemp', kind: 'c', label: () => t('显存温度', 'VRAM temperature') },
    { key: 'clock', kind: 'mhz', label: () => t('频率', 'Clock') },
    { key: 'power', kind: 'w', label: () => t('功耗', 'Power') },
    { key: 'fan', kind: 'rpm', label: () => t('风扇', 'Fan') }
];
const GPU_PANE_DEFAULT = ['d3d', 'copy', 'vdec', 'venc'];
let gpuPanes = loadGpuPanes();

function loadGpuPanes() {
    try {
        const arr = JSON.parse(localStorage.getItem('lm-gpu-panes') || 'null');
        if (Array.isArray(arr) && arr.length === 4 && arr.every(k => GPU_METRICS.some(m => m.key === k))) return arr;
    } catch (e) { }
    return GPU_PANE_DEFAULT.slice();
}

function saveGpuPanes() {
    try { localStorage.setItem('lm-gpu-panes', JSON.stringify(gpuPanes)); } catch (e) { }
}

function gpuChart(d, key, h) {
    const m = GPU_METRICS.find(x => x.key === key) || GPU_METRICS[0];
    const chart = { key: m.key, cap: m.label(), keys: [m.key], h: h, choices: GPU_METRICS };
    const v = () => d[m.key];

    if (m.kind === 'pct') {
        chart.percent = true;
        chart.max = '100%';
        chart.value = () => pct(v());
    } else if (m.kind === 'mb') {
        chart.rate = 'mb';
        chart.value = () => mb(v());
        // 量程按本机实际显存固定，避免曲线随使用量自动缩放
        if (m.key === 'vramUsed' && isNum(d.vramTotal) && d.vramTotal > 0) {
            chart.yMax = d.vramTotal;
            chart.max = gb(d.vramTotal / 1024);
        } else if (m.key === 'sharedUsed' && isNum(d.sharedTotal) && d.sharedTotal > 0) {
            chart.yMax = d.sharedTotal;
            chart.max = gb(d.sharedTotal / 1024);
        }
    } else if (m.kind === 'c') {
        chart.rate = 'degc';
        chart.yMax = 120;
        chart.max = '120 °C';
        chart.value = () => degc(v());
    } else if (m.kind === 'mhz') {
        chart.rate = 'mhz';
        chart.yMax = 2800;
        chart.max = '2800 MHz';
        chart.value = () => mhz(v());
    } else if (m.kind === 'w') {
        chart.rate = 'w';
        chart.yMax = isNum(d.powerMax) && d.powerMax > 0 ? d.powerMax : 300;
        chart.max = watt(chart.yMax);
        chart.value = () => watt(v());
    } else if (m.kind === 'rpm') {
        chart.rate = 'rpm';
        chart.value = () => rpm(v());
    }
    return chart;
}

function gpuDevice(d) {
    // LHM 的显存数据以 MB 为单位
    const mb2gb = v => isNum(v) ? v / 1024 : null;
    const vramUsed = mb2gb(d.vramUsed), vramTotal = mb2gb(d.vramTotal);
    const sharedUsed = mb2gb(d.sharedUsed), sharedTotal = mb2gb(d.sharedTotal);

    // 四个引擎窗格（2×2，可分别下拉切换为任意 GPU 监控项）+ 专用/共享显存通栏
    const charts = gpuPanes.map(k => gpuChart(d, k, 138));
    charts.push({ cap: t('专用 GPU 内存', 'Dedicated GPU memory'), keys: ['vramUsed'], rate: 'mb', h: 74, max: gb(vramTotal), yMax: isNum(d.vramTotal) && d.vramTotal > 0 ? d.vramTotal : undefined });
    if (isNum(d.sharedUsed)) charts.push({ cap: t('共享 GPU 内存', 'Shared GPU memory'), keys: ['sharedUsed'], rate: 'mb', h: 74, max: gb(sharedTotal), yMax: isNum(d.sharedTotal) && d.sharedTotal > 0 ? d.sharedTotal : undefined });

    return {
        id: d.id, kind: 'gpu', color: COLORS.gpu,
        title: 'GPU ' + d.index, model: d.name,
        sub1: () => {
            const parts = [];
            if (isNum(d.load)) parts.push(Math.round(d.load) + '%');
            if (isNum(d.temp)) parts.push('(' + Math.round(d.temp) + ' °C)');
            return parts.length ? parts.join(' ') : null;
        },
        sub2: () => null,
        charts: charts,
        gridHead: charts.length > 4 ? 4 : 0,
        histKeys: GPU_METRICS.map(m => m.key),
        metrics: [
            { l: t('利用率', 'Utilization'), v: () => pct(d.load), big: true },
            { l: t('专用 GPU 内存', 'Dedicated GPU memory'), v: () => pair(vramUsed, vramTotal, 'GB'), big: true },
            { l: t('GPU 内存', 'GPU memory'), v: () => pair(isNum(vramUsed) || isNum(sharedUsed) ? (vramUsed || 0) + (sharedUsed || 0) : null, (vramTotal || 0) + (sharedTotal || 0), 'GB'), big: true },
            { l: t('共享 GPU 内存', 'Shared GPU memory'), v: () => pair(sharedUsed, sharedTotal, 'GB'), big: true },
            { l: t('温度', 'Temperature'), v: () => degc(d.temp), big: true }
        ],
        fields: [
            [t('驱动程序版本', 'Driver version'), () => str(d.driver)],
            [t('驱动程序日期', 'Driver date'), () => str(d.driverDate)],
            [t('物理位置', 'Location'), () => str(d.location)],
            [t('显存类型', 'Memory type'), () => str(d.vramType)],
            [t('显存温度', 'VRAM temperature'), () => degc(d.vramTemp)],
            [t('显存占用', 'VRAM usage'), () => pct(d.vramLoad)],
            [t('频率', 'Clock'), () => mhz(d.clock)],
            [t('功耗', 'Power'), () => watt(d.power)],
            [t('风扇', 'Fan'), () => rpm(d.fan)]
        ]
    };
}

function buildDevices(perf) {
    const list = [];
    if (perf.cpu) list.push(cpuDevice(perf.cpu));
    if (perf.mem) list.push(memDevice(perf.mem));
    (perf.disks || []).forEach(d => list.push(diskDevice(d)));
    (perf.nets || []).forEach(d => list.push(netDevice(d)));
    (perf.gpus || []).forEach(d => list.push(gpuDevice(d)));
    return list;
}

function rawOf(dev) {
    const perf = latest && latest.perf;
    if (!perf) return null;
    if (dev.id === 'cpu') return perf.cpu;
    if (dev.id === 'mem') return perf.mem;
    return (perf.disks || []).find(x => x.id === dev.id)
        || (perf.nets || []).find(x => x.id === dev.id)
        || (perf.gpus || []).find(x => x.id === dev.id) || null;
}

function deviceHasData(dev) {
    const d = rawOf(dev);
    if (!d) return false;
    for (const c of dev.charts) for (const k of c.keys) if (isNum(d[k])) return true;
    for (const f of dev.fields) if (f[1]() !== null) return true;
    for (const m of dev.metrics) if (m.v() !== null) return true;
    return false;
}

// ---------- 历史（按时间戳，适配可变刷新率） ----------
function pushHistory() {
    const perf = latest.perf;
    const ts = isNum(perf.ts) ? perf.ts : Date.now();

    devices.forEach(dev => {
        const d = rawOf(dev);
        if (!d) return;

        const keys = new Set();
        dev.charts.forEach(c => c.keys.forEach(k => keys.add(k)));
        (dev.histKeys || []).forEach(k => keys.add(k));

        keys.forEach(k => {
            const key = dev.id + ':' + k;
            const arr = hist[key] || (hist[key] = []);

            // 值为空时沿用上一个有效值，避免折线中断
            let v = isNum(d[k]) ? d[k] : null;
            if (v === null && arr.length > 0) {
                for (let i = arr.length - 1; i >= 0; i--) {
                    if (isNum(arr[i].v)) { v = arr[i].v; break; }
                }
            }

            arr.push({ t: ts, v: v });
            const cutoff = ts - WINDOW_MS;
            while (arr.length && arr[0].t < cutoff) arr.shift();
        });
    });
}

// ---------- 侧边栏 ----------
const sidebar = document.getElementById('sidebar');
let navSignature = '';

function renderSidebar() {
    const visible = devices.filter(deviceHasData);
    if (visible.length === 0) { sidebar.innerHTML = ''; navSignature = ''; return; }
    if (!visible.some(d => d.id === selected)) selected = visible[0].id;

    const sig = visible.map(d => d.id).join('|');
    if (sig !== navSignature) {
        navSignature = sig;
        sidebar.innerHTML = '';
        visible.forEach(dev => {
            const item = document.createElement('div');
            item.className = 'nav-item';
            item.dataset.id = dev.id;
            item.innerHTML = "<canvas class='mini'></canvas><div class='nav-text'><div class='nav-name'></div><div class='nav-sub'></div><div class='nav-sub'></div></div>";
            item.addEventListener('click', () => { selected = dev.id; chartSignature = ''; renderAll(); });
            sidebar.appendChild(item);
        });
    }

    visible.forEach(dev => {
        const item = sidebar.querySelector("[data-id='" + dev.id + "']");
        if (!item) return;
        item.classList.toggle('active', dev.id === selected);
        item.querySelector('.nav-name').textContent = dev.title;
        const subs = item.querySelectorAll('.nav-sub');
        subs[0].textContent = dev.sub1() || '';
        subs[1].textContent = dev.sub2() || '';
        drawMini(item.querySelector('canvas'), dev);
    });
}

// ---------- 曲线 ----------
function niceMax(v) {
    if (!isNum(v) || v <= 0) return 1;
    const exp = Math.floor(Math.log10(v));
    const base = Math.pow(10, exp);
    const n = v / base;
    const step = n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10;
    return step * base;
}

function seriesMax(keys) {
    let m = 0;
    keys.forEach(k => (hist[k] || []).forEach(p => { if (isNum(p.v) && p.v > m) m = p.v; }));
    return m;
}

function axisLabel(v, chart) {
    if (chart.percent) return Math.round(v) + '%';
    if (chart.rate === 'bits') return bitsRate(v);
    if (chart.rate === 'mb') return Math.round(v) + ' MB';
    if (chart.rate === 'degc') return Math.round(v) + ' °C';
    if (chart.rate === 'mhz') return Math.round(v) + ' MHz';
    if (chart.rate === 'w') return v.toFixed(1) + ' W';
    if (chart.rate === 'rpm') return Math.round(v) + ' RPM';
    return bytesRate(v);
}

function setupCanvas(cv) {
    const dpr = window.devicePixelRatio || 1;
    const w = cv.clientWidth, h = cv.clientHeight;
    if (!w || !h) return null;
    if (cv.width !== Math.round(w * dpr) || cv.height !== Math.round(h * dpr)) {
        cv.width = Math.round(w * dpr);
        cv.height = Math.round(h * dpr);
    }
    const ctx = cv.getContext('2d');
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);
    return { ctx, w, h };
}

function drawSeries(ctx, arr, x, y, w, h, yMax, color, now, fill, dashed) {
    if (!arr || arr.length === 0) return;
    const start = now - WINDOW_MS;
    // 采样间隔异常（断线 / 切后台）时用阶梯连接，避免出现长斜线或折线中断
    const gapLimit = Math.max(2500, (typeof refreshMs === 'number' ? refreshMs : 1000) * 3);

    ctx.beginPath();
    let started = false, firstX = x, lastX = x, lastY = y + h, prevT = 0, prevY = y + h;
    for (let i = 0; i < arr.length; i++) {
        const p = arr[i];
        if (!isNum(p.v)) continue;
        const px = x + Math.min(1, Math.max(0, (p.t - start) / WINDOW_MS)) * w;
        const py = y + h - Math.min(1, Math.max(0, p.v / yMax)) * h;

        if (!started) {
            ctx.moveTo(px, py);
            started = true;
            firstX = px;
        } else if (p.t - prevT > gapLimit) {
            // 缺口：先水平保持上一值，再垂直落到新值
            ctx.lineTo(px, prevY);
            ctx.lineTo(px, py);
        } else {
            ctx.lineTo(px, py);
        }

        prevT = p.t;
        prevY = py;
        lastX = px;
        lastY = py;
    }
    if (!started) return;

    // 末点延伸到右边缘，避免曲线提前结束
    if (lastX < x + w) {
        ctx.lineTo(x + w, lastY);
        lastX = x + w;
    }

    if (dashed) ctx.setLineDash([3, 3]);
    ctx.globalAlpha = .8;
    ctx.strokeStyle = color;
    ctx.lineWidth = 0.5;
    ctx.stroke();
    ctx.setLineDash([]);

    if (fill && lastX > firstX) {
        ctx.lineTo(lastX, y + h);
        ctx.lineTo(firstX, y + h);
        ctx.closePath();
        ctx.globalAlpha = .2;
        ctx.fillStyle = color;
        ctx.fill();
    }
    ctx.globalAlpha = 1;
}

function drawMini(cv, dev) {
    const c = setupCanvas(cv);
    if (!c) return;
    const chart = dev.charts[0];
    const key = dev.id + ':' + chart.keys[0];
    const yMax = chart.percent ? 100 : niceMax(seriesMax([key]));
    const now = isNum(latest.perf.ts) ? latest.perf.ts : Date.now();
    drawSeries(c.ctx, hist[key], 2, 3, c.w - 4, c.h - 6, yMax, chart.colors ? chart.colors[0] : dev.color, now, true);
}

function drawChart(cv, dev, chart) {
    const c = setupCanvas(cv);
    if (!c) return undefined;
    const { ctx, w, h } = c;
    const padL = 3, padR = 3, padT = 6, padB = 17;
    const pw = w - padL - padR, ph = h - padT - padB;
    if (pw <= 0 || ph <= 0) return undefined;

    const keys = chart.keys.map(k => dev.id + ':' + k);
    const yMax = chart.percent ? 100
        : (isNum(chart.yMax) ? chart.yMax : niceMax(seriesMax(keys)));
    const now = isNum(latest.perf.ts) ? latest.perf.ts : Date.now();

    ctx.lineWidth = 1;
    ctx.strokeStyle = getComputedStyle(document.documentElement).getPropertyValue('--grid').trim() || '#ededed';
    for (let i = 0; i <= 4; i++) {
        const y = Math.round(padT + ph - ph * i / 4) + .5;
        ctx.beginPath(); ctx.moveTo(padL, y); ctx.lineTo(padL + pw, y); ctx.stroke();
    }
    for (let i = 0; i <= 6; i++) {
        const x = Math.round(padL + pw * i / 6) + .5;
        ctx.beginPath(); ctx.moveTo(x, padT); ctx.lineTo(x, padT + ph); ctx.stroke();
    }

    chart.keys.forEach((k, idx) => {
        const color = chart.colors ? chart.colors[idx] : dev.color;
        const dashed = chart.dashed ? chart.dashed[idx] : false;
        drawSeries(ctx, hist[dev.id + ':' + k], padL, padT, pw, ph, yMax, color, now, true, dashed);
    });

    ctx.font = '11px "Segoe UI", system-ui, sans-serif';
    ctx.fillStyle = getComputedStyle(document.documentElement).getPropertyValue('--sub').trim() || '#6b6b6b';
    ctx.textAlign = 'left';
    ctx.fillText('30 ' + t('秒', 's'), padL + 2, h - 4);
    ctx.textAlign = 'right';
    ctx.fillText('0', padL + pw - 2, h - 4);

    return yMax;
}

// ---------- 内容区 ----------
const chartsBox = document.getElementById('charts');
const compBox = document.getElementById('composition');
let chartSignature = '';

function currentDevice() {
    const visible = devices.filter(deviceHasData);
    return visible.find(d => d.id === selected) || visible[0] || null;
}

function chartHeight(chart, index) {
    if (isNum(chart.h)) return chart.h;
    return Math.max(240, Math.round(window.innerHeight * 0.52));
}

function renderCharts(dev) {
    const sig = dev.id + '|' + dev.charts.map(c => c.cap + ':' + c.keys.join(',')).join(';');
    if (sig !== chartSignature) {
        chartSignature = sig;
        chartsBox.innerHTML = '';
        const gridHead = dev.gridHead || 0;
        let grid = null;

        dev.charts.forEach((c, i) => {
            const sec = document.createElement('div');
            sec.className = 'chart-sec';

            const head = document.createElement('div');
            head.className = 'chart-head';

            if (c.choices) {
                // 可下拉切换监控项的窗格
                const pick = document.createElement('select');
                pick.className = 'chart-pick';
                c.choices.forEach(m => {
                    const opt = document.createElement('option');
                    opt.value = m.key;
                    opt.textContent = m.label();
                    if (m.key === c.key) opt.selected = true;
                    pick.appendChild(opt);
                });
                pick.addEventListener('change', () => {
                    const pane = i;
                    gpuPanes[pane] = pick.value;
                    saveGpuPanes();
                    chartSignature = '';
                    renderAll();
                });
                head.appendChild(pick);
            } else {
                const title = document.createElement('span');
                title.className = 'chart-title';
                title.textContent = c.cap;
                head.appendChild(title);
            }

            const val = document.createElement('span');
            val.className = 'chart-val';
            head.appendChild(val);

            const box = document.createElement('div');
            box.className = 'chart-box';
            box.style.height = chartHeight(c, i) + 'px';
            box.innerHTML = '<canvas></canvas>';

            sec.appendChild(head);
            sec.appendChild(box);

            if (gridHead && i < gridHead) {
                if (!grid) {
                    grid = document.createElement('div');
                    grid.className = 'chart-grid';
                    chartsBox.appendChild(grid);
                }
                grid.appendChild(sec);
            } else {
                chartsBox.appendChild(sec);
            }
        });
    }

    const secs = chartsBox.querySelectorAll('.chart-sec');
    dev.charts.forEach((c, i) => {
        const sec = secs[i];
        if (!sec) return;
        const yMax = drawChart(sec.querySelector('canvas'), dev, c);
        let text = '';
        if (c.value) text = c.value() || '';
        if (!text && c.max) text = c.max;
        if (!text && yMax !== undefined) text = axisLabel(yMax, c);
        sec.querySelector('.chart-val').textContent = text;
    });
}

function renderComposition(dev, raw) {
    if (!dev.composition || !raw) { compBox.innerHTML = ''; return; }
    const total = isNum(raw.total) ? raw.total : null;
    const inuse = isNum(raw.inuse) ? raw.inuse : null;
    const mod = isNum(raw.modified) ? raw.modified : null;
    const standby = isNum(raw.standby) ? raw.standby : null;
    const free = isNum(raw.free) ? raw.free : null;
    if (!total || inuse === null) { compBox.innerHTML = ''; return; }

    const parts = [
        { name: t('使用中', 'In use'), v: inuse, color: COLORS.comp[0] },
        { name: t('已修改', 'Modified'), v: mod, color: COLORS.comp[1] },
        { name: t('待机', 'Standby'), v: standby, color: COLORS.comp[2] },
        { name: t('可用', 'Free'), v: free, color: COLORS.comp[3] }
    ].filter(p => isNum(p.v) && p.v > 0);

    if (parts.length < 2) { compBox.innerHTML = ''; return; }

    const sum = parts.reduce((a, p) => a + p.v, 0);
    let html = "<div class='comp'><div class='comp-title'>" + t('内存组合', 'Memory composition') + "</div><div class='comp-bar'>";
    parts.forEach(p => {
        const w = (p.v / sum * 100).toFixed(2);
        html += "<div class='comp-seg' style='width:" + w + "%;background:" + p.color + "' title='" + p.name + " " + p.v.toFixed(1) + " GB'></div>";
    });
    html += "</div><div class='comp-legend'>";
    parts.forEach(p => {
        html += "<span><i style='background:" + p.color + "'></i>" + p.name + " " + p.v.toFixed(1) + " GB</span>";
    });
    html += "</div></div>";
    compBox.innerHTML = html;
}

function renderContent() {
    const dev = currentDevice();
    const details = document.getElementById('details');

    if (!dev) {
        document.getElementById('dev-title').textContent = '--';
        document.getElementById('dev-model').textContent = '';
        chartsBox.innerHTML = '';
        compBox.innerHTML = '';
        details.innerHTML = "<div class='empty'>" + t('暂无数据', 'No data') + "</div>";
        chartSignature = '';
        return;
    }

    selected = dev.id;
    document.getElementById('dev-title').textContent = dev.title;
    document.getElementById('dev-model').textContent = dev.model || '';

    renderCharts(dev);
    renderComposition(dev, rawOf(dev));

    let metricsHtml = '';
    dev.metrics.forEach(m => {
        const v = m.v();
        if (v === null || v === undefined || v === '') return;
        metricsHtml += "<div class='m" + (m.big ? " big" : "") + "'><div class='m-l'>" + m.l + "</div><div class='m-v'>" + v + "</div></div>";
    });

    let fieldsHtml = '';
    dev.fields.forEach(f => {
        const v = f[1]();
        if (v === null || v === undefined || v === '') return;
        fieldsHtml += "<div class='frow'><span class='fk'>" + f[0] + "</span><span class='fv'>" + v + "</span></div>";
    });

    details.innerHTML =
        (metricsHtml ? "<div class='metrics'>" + metricsHtml + "</div>" : '') +
        (fieldsHtml ? "<div class='fields'>" + fieldsHtml + "</div>" : '');
}

function renderAll() {
    renderSidebar();
    renderContent();
}

// ---------- 设置 ----------
const settingsPop = document.getElementById('settings');
const refreshInput = document.getElementById('refresh');
const refreshVal = document.getElementById('refresh-val');

document.getElementById('gear').addEventListener('click', e => {
    e.stopPropagation();
    settingsPop.classList.toggle('hidden');
});
document.addEventListener('click', e => {
    if (!settingsPop.contains(e.target)) settingsPop.classList.add('hidden');
});

function markMode() {
    document.getElementById('mode-perf').classList.toggle('active', PAGE_MODE === 'perf');
    document.getElementById('mode-classic').classList.toggle('active', PAGE_MODE === 'classic');
}

async function callUiApi(params) {
    const qs = params + (pwd ? '&pwd=' + encodeURIComponent(pwd) : '');
    return fetch('/api/ui?' + qs, { cache: 'no-store' });
}

async function switchMode(mode) {
    if (mode === PAGE_MODE) { settingsPop.classList.add('hidden'); return; }
    try {
        const res = await callUiApi('mode=' + encodeURIComponent(mode));
        if (res.status === 401) { showAuth(); return; }
    } catch (e) { console.error(e); }
    location.replace(location.pathname + '?_t=' + Date.now());
}

document.getElementById('mode-perf').addEventListener('click', () => switchMode('perf'));
document.getElementById('mode-classic').addEventListener('click', () => switchMode('classic'));

let refreshTimer = null;
refreshInput.addEventListener('input', () => {
    refreshVal.textContent = refreshInput.value + ' ms';
    if (refreshTimer) clearTimeout(refreshTimer);
    refreshTimer = setTimeout(() => {
        callUiApi('mode=' + encodeURIComponent(PAGE_MODE) + '&refresh=' + encodeURIComponent(refreshInput.value))
            .catch(e => console.error(e));
    }, 400);
});

function syncRefresh(ms) {
    if (!isNum(ms)) return;
    refreshMs = ms;
    if (document.activeElement === refreshInput) return;
    refreshInput.value = ms;
    refreshVal.textContent = ms + ' ms';
}

// ---------- 密码 ----------
const authModal = document.getElementById('auth-modal');
const pwdInput = document.getElementById('pwd-input');

function showAuth() {
    authModal.style.display = 'flex';
    pwdInput.value = pwd;
    pwdInput.classList.remove('error');
    pwdInput.focus();
}

async function savePwd() {
    const newPwd = pwdInput.value;
    if (AUTH_REQUIRED) {
        try {
            const res = await fetch('/api/snapshot?pwd=' + encodeURIComponent(newPwd));
            if (res.status === 401) {
                pwdInput.classList.remove('error');
                void pwdInput.offsetWidth;
                pwdInput.classList.add('error');
                pwdInput.value = '';
                pwdInput.placeholder = t('密码错误', 'Wrong Password');
                return;
            }
        } catch (e) { console.error(e); }
    }
    pwd = newPwd;
    localStorage.setItem('ws_pwd', pwd);
    authModal.style.display = 'none';
    if (ws) { ws.onclose = null; ws.close(); ws = null; }
    connect();
}
document.getElementById('pwd-ok').addEventListener('click', savePwd);
pwdInput.addEventListener('keyup', e => { if (e.key === 'Enter') savePwd(); });

// ---------- 连接 ----------
const dot = document.getElementById('dot');
const connText = document.getElementById('conn-text');

function connect() {
    if (ws) return;
    const protocol = location.protocol === 'https:' ? 'wss://' : 'ws://';
    const qs = pwd ? '?pwd=' + encodeURIComponent(pwd) : '';
    ws = new WebSocket(protocol + location.host + qs);

    ws.onopen = () => {
        dot.classList.add('live');
        connText.textContent = t('实时', 'LIVE');
        if (reconnectTimer) { clearInterval(reconnectTimer); reconnectTimer = null; }
    };

    ws.onmessage = event => {
        try {
            const d = JSON.parse(event.data);
            if (d.sys && d.sys.ui && d.sys.ui !== PAGE_MODE) { location.replace(location.pathname + '?_t=' + Date.now()); return; }
            if (d.sys) syncRefresh(d.sys.refresh);
            if (d.perf) {
                latest = d;
                devices = buildDevices(d.perf);
                pushHistory();
                renderAll();
            }
        } catch (e) { console.error(e); }
    };

    ws.onclose = () => {
        dot.classList.remove('live');
        connText.textContent = t('已断开', 'OFFLINE');
        ws = null;
        const reconnect = () => { if (!reconnectTimer) reconnectTimer = setInterval(connect, 2000); };
        if (AUTH_REQUIRED) {
            fetch('/api/snapshot?pwd=' + encodeURIComponent(pwd))
                .then(res => {
                    if (res.status === 401) { showAuth(); if (reconnectTimer) { clearInterval(reconnectTimer); reconnectTimer = null; } }
                    else reconnect();
                })
                .catch(reconnect);
        } else reconnect();
    };

    ws.onerror = () => { if (ws) ws.close(); };
}

let resizeTimer = null;
window.addEventListener('resize', () => {
    if (!latest) return;
    if (resizeTimer) clearTimeout(resizeTimer);
    resizeTimer = setTimeout(() => { chartSignature = ''; renderAll(); }, 120);
});

markMode();
document.getElementById('tb-title').textContent = t('性能', 'Performance');
if (AUTH_REQUIRED && !pwd) showAuth();
connect();
</script>
</body>
</html>
""";
    }
}
