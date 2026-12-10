namespace LiteMonitor.src.WebServer
{
    /// <summary>
    /// 任务管理器「性能」标签页风格网页（自动识别多磁盘 / 多网卡 / 多显卡，可切换刷新间隔）。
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
    --hover: #f3f3f3;
    --active: #e9e9e9;
    --border: #e2e2e2;
    --grid: #ececec;
    --text: #1b1b1b;
    --sub: #6a6a6a;
    --accent: #0067c0;
    --thumb: #ffffff;
}
@media (prefers-color-scheme: dark) {
    :root {
        --bg: #1b1b1b; --panel: #1b1b1b; --hover: #262626; --active: #2d2d2d;
        --border: #333333; --grid: #2c2c2c; --text: #e8e8e8; --sub: #9a9a9a;
        --accent: #4cc2ff; --thumb: #171717;
    }
}
* { box-sizing: border-box; }
html, body { height: 100%; margin: 0; }
body {
    background: var(--bg); color: var(--text);
    font-family: "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei", system-ui, sans-serif;
    font-size: 13px; display: flex; flex-direction: column; overflow: hidden;
}
.titlebar {
    height: 40px; flex: 0 0 40px; display: flex; align-items: center; justify-content: space-between;
    padding: 0 12px 0 16px;
}
.tb-title { font-size: 15px; font-weight: 600; }
.tb-right { display: flex; align-items: center; gap: 12px; }
.conn { font-size: 12px; color: var(--sub); display: flex; align-items: center; gap: 6px; }
.dot { width: 8px; height: 8px; border-radius: 50%; background: #d9534f; }
.dot.live { background: #4caf50; }
.icon-btn {
    width: 30px; height: 30px; border: none; border-radius: 4px; background: transparent;
    color: var(--text); cursor: pointer; font-size: 16px; line-height: 1;
    display: flex; align-items: center; justify-content: center;
}
.icon-btn:hover { background: var(--hover); }

.pop {
    position: fixed; top: 44px; right: 12px; z-index: 30; width: 320px; padding: 14px;
    background: var(--panel); border: 1px solid var(--border); border-radius: 6px;
    box-shadow: 0 8px 24px rgba(0,0,0,.18);
}
.pop.hidden { display: none; }
.pop-title { font-size: 13px; font-weight: 600; margin-bottom: 12px; }
.pop-label { font-size: 12px; color: var(--sub); margin: 10px 0 6px; }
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

.layout { flex: 1; display: flex; min-height: 0; border-top: 1px solid var(--border); }
.sidebar { width: 204px; flex: 0 0 204px; overflow-y: auto; padding: 6px 0; border-right: 1px solid var(--border); }
.nav-item {
    display: flex; align-items: center; gap: 10px; padding: 8px 12px 8px 9px; cursor: pointer;
    border-left: 3px solid transparent;
}
.nav-item:hover { background: var(--hover); }
.nav-item.active { background: var(--active); border-left-color: var(--accent); }
.mini { width: 44px; height: 44px; flex: 0 0 44px; background: var(--thumb); border: 1px solid var(--border); }
.nav-text { min-width: 0; }
.nav-name { font-size: 13px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.nav-sub { font-size: 11px; color: var(--sub); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; line-height: 15px; }

.content { flex: 1; min-width: 0; padding: 10px 20px 20px; overflow-y: auto; }
.head { display: flex; align-items: baseline; justify-content: space-between; gap: 16px; margin-bottom: 8px; }
.dev-title { font-size: 26px; font-weight: 600; margin: 0; white-space: nowrap; }
.dev-model { font-size: 12px; color: var(--text); text-align: right; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

.charts { display: flex; flex-direction: column; gap: 10px; }
.charts.grid { display: grid; grid-template-columns: repeat(2, 1fr); gap: 10px; }
.chart-box { position: relative; border: 1px solid var(--border); background: var(--panel); }
.chart-box canvas { display: block; width: 100%; height: 100%; }
.chart-cap { position: absolute; left: 8px; top: 4px; font-size: 11px; color: var(--sub); pointer-events: none; }
.chart-max { position: absolute; right: 8px; top: 4px; font-size: 11px; color: var(--sub); pointer-events: none; }

.details { margin-top: 16px; display: flex; gap: 40px; flex-wrap: wrap; align-items: flex-start; }
.prim { display: flex; gap: 28px; flex-wrap: wrap; }
.pm { min-width: 90px; }
.pm-l { font-size: 12px; color: var(--sub); margin-bottom: 2px; }
.pm-v { font-size: 24px; font-weight: 400; font-variant-numeric: tabular-nums; }
.fields { min-width: 240px; }
.frow { display: flex; justify-content: space-between; gap: 24px; padding: 2px 0; }
.fk { color: var(--sub); }
.fv { text-align: right; font-variant-numeric: tabular-nums; }
.empty { color: var(--sub); font-size: 13px; padding: 12px 0; }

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

const WINDOW_MS = 60000;
const COLORS = { cpu: '#2b7cd3', mem: '#2b7cd3', disk: '#6aa84f', net: '#d6336c', net2: '#f08fb0', gpu: '#8764b8' };

let latest = null;
let selected = null;
let devices = [];
let ws = null;
let reconnectTimer = null;
const hist = {};

// ---------- 格式化 ----------
const isNum = v => typeof v === 'number' && isFinite(v);
const pct = v => isNum(v) ? v.toFixed(0) + '%' : null;
const pct1 = v => isNum(v) ? v.toFixed(1) + '%' : null;
const ghz = v => isNum(v) ? (v / 1000).toFixed(2) + ' GHz' : null;
const mhz = v => isNum(v) ? Math.round(v) + ' MHz' : null;
const gb = v => isNum(v) ? v.toFixed(1) + ' GB' : null;
const gbRound = v => isNum(v) ? Math.round(v) + ' GB' : null;
const mb = v => isNum(v) ? Math.round(v) + ' MB' : null;
const degc = v => isNum(v) ? v.toFixed(0) + ' °C' : null;
const watt = v => isNum(v) ? v.toFixed(1) + ' W' : null;
const volt = v => isNum(v) ? v.toFixed(3) + ' V' : null;
const rpm = v => isNum(v) ? Math.round(v) + ' RPM' : null;
const msVal = v => isNum(v) ? v.toFixed(1) + ' ' + t('毫秒', 'ms') : null;
const int = v => isNum(v) ? String(Math.round(v)) : null;
const bool = v => typeof v === 'boolean' ? (v ? t('是', 'Yes') : t('否', 'No')) : null;
const str = v => (typeof v === 'string' && v.trim() !== '') ? v : null;
const cacheSize = v => isNum(v) ? (v >= 1024 ? (v / 1024).toFixed(1) + ' MB' : Math.round(v) + ' KB') : null;

function bytesRate(v) {
    if (!isNum(v)) return null;
    if (v >= 1073741824) return (v / 1073741824).toFixed(1) + ' GB/' + t('秒', 's');
    if (v >= 1048576) return (v / 1048576).toFixed(1) + ' MB/' + t('秒', 's');
    if (v >= 1024) return (v / 1024).toFixed(1) + ' KB/' + t('秒', 's');
    return v.toFixed(0) + ' B/' + t('秒', 's');
}

function bitsRate(v) {
    if (!isNum(v)) return null;
    const b = v * 8;
    if (b >= 1000000000) return (b / 1000000000).toFixed(1) + ' Gbps';
    if (b >= 1000000) return (b / 1000000).toFixed(1) + ' Mbps';
    if (b >= 1000) return (b / 1000).toFixed(1) + ' Kbps';
    return b.toFixed(0) + ' bps';
}

function linkSpeed(v) {
    if (!isNum(v) || v <= 0) return null;
    if (v >= 1000000000) return (v / 1000000000).toFixed(0) + ' Gbps';
    return (v / 1000000).toFixed(0) + ' Mbps';
}

function pair(a, b, unit, digits) {
    if (!isNum(a)) return null;
    const d = digits === undefined ? 1 : digits;
    return isNum(b) ? a.toFixed(d) + ' / ' + b.toFixed(d) + ' ' + unit : a.toFixed(d) + ' ' + unit;
}

function slots(d) {
    if (!isNum(d.slotsUsed)) return null;
    return isNum(d.slotsTotal) ? Math.round(d.slotsUsed) + ' / ' + Math.round(d.slotsTotal) : String(Math.round(d.slotsUsed));
}

// ---------- 设备定义 ----------
function cpuDevice(d) {
    return {
        id: 'cpu', kind: 'cpu', color: COLORS.cpu,
        title: 'CPU',
        model: d.name,
        sub1: () => [pct(d.load), ghz(d.speed)].filter(Boolean).join('  '),
        sub2: () => null,
        charts: [{ cap: t('利用率', 'Utilization'), keys: ['load'], percent: true, h: 300 }],
        prim: [
            { l: t('利用率', 'Utilization'), v: () => pct(d.load) },
            { l: t('速度', 'Speed'), v: () => ghz(d.speed) }
        ],
        fields: [
            [t('进程', 'Processes'), () => int(d.procs)],
            [t('线程', 'Threads'), () => int(d.threads)],
            [t('句柄', 'Handles'), () => int(d.handles)],
            [t('正常运行时间', 'Up time'), () => str(d.uptime)],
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
        title: t('内存', 'Memory'),
        model: '',
        sub1: () => {
            if (!isNum(d.inuse) || !isNum(d.total)) return null;
            return d.inuse.toFixed(1) + '/' + d.total.toFixed(1) + ' GB' + (isNum(d.load) ? ' (' + d.load.toFixed(0) + '%)' : '');
        },
        sub2: () => null,
        charts: [{ cap: t('内存使用量', 'Memory usage'), keys: ['load'], percent: true, h: 300 }],
        prim: [
            { l: t('使用中', 'In use'), v: () => gb(d.inuse) },
            { l: t('可用', 'Available'), v: () => gb(d.avail) },
            { l: t('已提交', 'Committed'), v: () => pair(d.committed, d.commitLimit, 'GB') },
            { l: t('已缓存', 'Cached'), v: () => gb(d.cached) }
        ],
        fields: [
            [t('分页缓冲池', 'Paged pool'), () => mb(d.pagedPool)],
            [t('非分页缓冲池', 'Non-paged pool'), () => mb(d.nonPagedPool)],
            [t('速度', 'Speed'), () => mhz(d.speed)],
            [t('已使用的插槽', 'Slots used'), () => slots(d)],
            [t('外形规格', 'Form factor'), () => str(d.form)],
            [t('为硬件保留', 'Hardware reserved'), () => gb(d.reserved)],
            [t('温度', 'Temperature'), () => degc(d.temp)]
        ]
    };
}

function diskDevice(d) {
    const label = t('磁盘', 'Disk') + ' ' + d.index + (d.letter ? ' (' + d.letter + ')' : '');
    return {
        id: d.id, kind: 'disk', color: COLORS.disk,
        title: label,
        model: d.name,
        sub1: () => pct(d.active),
        sub2: () => str(d.type),
        charts: [
            { cap: t('活动时间', 'Active time'), keys: ['active'], percent: true, h: 260 },
            { cap: t('磁盘传输速率', 'Disk transfer rate'), keys: ['read', 'write'], percent: false, h: 150, rate: 'bytes' }
        ],
        prim: [
            { l: t('活动时间', 'Active time'), v: () => pct(d.active) },
            { l: t('平均响应时间', 'Average response time'), v: () => msVal(d.resp) },
            { l: t('读取速度', 'Read speed'), v: () => bytesRate(d.read) },
            { l: t('写入速度', 'Write speed'), v: () => bytesRate(d.write) }
        ],
        fields: [
            [t('容量', 'Capacity'), () => gbRound(d.capacity)],
            [t('已格式化', 'Formatted'), () => gbRound(d.formatted)],
            [t('系统磁盘', 'System disk'), () => bool(d.system)],
            [t('页面文件', 'Page file'), () => gb(d.pagefile)],
            [t('类型', 'Type'), () => str(d.type)],
            [t('温度', 'Temperature'), () => degc(d.temp)]
        ]
    };
}

function netDevice(d) {
    const title = d.type === 'Wi-Fi' ? 'Wi-Fi' : t('以太网', 'Ethernet');
    return {
        id: d.id, kind: 'net', color: COLORS.net,
        title: title,
        model: d.desc || d.name,
        sub1: () => {
            const s = bitsRate(d.up), r = bitsRate(d.down);
            if (!s && !r) return null;
            return t('发送', 'Send') + ': ' + (s || '-') + '  ' + t('接收', 'Receive') + ': ' + (r || '-');
        },
        sub2: () => str(d.ssid) || str(d.ipv4),
        charts: [{ cap: t('吞吐量', 'Throughput'), keys: ['down', 'up'], percent: false, h: 300, rate: 'bits', colors: [COLORS.net, COLORS.net2] }],
        prim: [
            { l: t('发送', 'Send'), v: () => bitsRate(d.up) },
            { l: t('接收', 'Receive'), v: () => bitsRate(d.down) }
        ],
        fields: [
            [t('适配器', 'Adapter'), () => str(d.name)],
            [t('连接类型', 'Connection type'), () => str(d.type)],
            ['SSID', () => str(d.ssid)],
            [t('信号强度', 'Signal strength'), () => pct(d.signal)],
            [t('链接速度', 'Link speed'), () => linkSpeed(d.link)],
            ['IPv4', () => str(d.ipv4)],
            ['IPv6', () => str(d.ipv6)]
        ]
    };
}

function gpuDevice(d) {
    const charts = [];
    if (isNum(d.d3d)) charts.push({ cap: '3D', keys: ['d3d'], percent: true, h: 130 });
    if (isNum(d.copy)) charts.push({ cap: t('复制', 'Copy'), keys: ['copy'], percent: true, h: 130 });
    if (isNum(d.vdec)) charts.push({ cap: t('视频解码', 'Video decode'), keys: ['vdec'], percent: true, h: 130 });
    if (isNum(d.venc)) charts.push({ cap: t('视频编码', 'Video encode'), keys: ['venc'], percent: true, h: 130 });
    if (charts.length === 0) charts.push({ cap: t('利用率', 'Utilization'), keys: ['load'], percent: true, h: 300 });
    if (isNum(d.vramUsed)) charts.push({ cap: t('GPU 内存', 'GPU memory'), keys: ['vramUsed'], percent: false, h: 130, rate: 'mb' });

    return {
        id: d.id, kind: 'gpu', color: COLORS.gpu,
        title: 'GPU ' + d.index,
        model: d.name,
        sub1: () => {
            const parts = [];
            if (isNum(d.load)) parts.push(d.load.toFixed(0) + '%');
            if (isNum(d.temp)) parts.push('(' + d.temp.toFixed(0) + ' °C)');
            return parts.length ? parts.join(' ') : null;
        },
        sub2: () => str(d.driver),
        charts: charts,
        grid: charts.length > 1,
        prim: [
            { l: t('利用率', 'Utilization'), v: () => pct(d.load) },
            { l: t('GPU 内存', 'GPU memory'), v: () => pair(isNum(d.vramUsed) ? d.vramUsed / 1024 : null, isNum(d.vramTotal) ? d.vramTotal / 1024 : null, 'GB') }
        ],
        fields: [
            [t('驱动版本', 'Driver version'), () => str(d.driver)],
            [t('温度', 'Temperature'), () => degc(d.temp)],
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

function deviceHasData(dev) {
    const perf = latest && latest.perf;
    if (!perf) return false;
    const d = dev.id === 'cpu' ? perf.cpu : dev.id === 'mem' ? perf.mem
        : (perf.disks || []).find(x => x.id === dev.id) || (perf.nets || []).find(x => x.id === dev.id) || (perf.gpus || []).find(x => x.id === dev.id);
    if (!d) return false;
    for (const c of dev.charts) for (const k of c.keys) if (isNum(d[k])) return true;
    for (const f of dev.fields) if (f[1]() !== null) return true;
    for (const p of dev.prim) if (p.v() !== null) return true;
    return false;
}

// ---------- 历史（按时间戳，适配可变刷新率） ----------
function pushHistory() {
    const perf = latest.perf;
    const ts = isNum(perf.ts) ? perf.ts : Date.now();

    devices.forEach(dev => {
        const d = dev.id === 'cpu' ? perf.cpu : dev.id === 'mem' ? perf.mem
            : (perf.disks || []).find(x => x.id === dev.id) || (perf.nets || []).find(x => x.id === dev.id) || (perf.gpus || []).find(x => x.id === dev.id);
        if (!d) return;

        dev.charts.forEach(c => c.keys.forEach(k => {
            const key = dev.id + ':' + k;
            const arr = hist[key] || (hist[key] = []);
            arr.push({ t: ts, v: isNum(d[k]) ? d[k] : null });
            const cutoff = ts - WINDOW_MS;
            while (arr.length && arr[0].t < cutoff) arr.shift();
        }));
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

function drawSeries(ctx, arr, x, y, w, h, yMax, color, now, fill) {
    if (!arr || arr.length < 2) return;
    const start = now - WINDOW_MS;

    ctx.beginPath();
    let started = false, firstX = x, lastX = x;
    for (let i = 0; i < arr.length; i++) {
        const p = arr[i];
        if (!isNum(p.v)) { started = false; continue; }
        const px = x + Math.min(1, Math.max(0, (p.t - start) / WINDOW_MS)) * w;
        const py = y + h - Math.min(1, Math.max(0, p.v / yMax)) * h;
        if (!started) { ctx.moveTo(px, py); started = true; firstX = px; }
        else ctx.lineTo(px, py);
        lastX = px;
    }
    ctx.strokeStyle = color;
    ctx.lineWidth = 1.5;
    ctx.stroke();

    if (fill && lastX > firstX) {
        ctx.lineTo(lastX, y + h);
        ctx.lineTo(firstX, y + h);
        ctx.closePath();
        ctx.globalAlpha = .22;
        ctx.fillStyle = color;
        ctx.fill();
        ctx.globalAlpha = 1;
    }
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
    if (!c) return;
    const { ctx, w, h } = c;
    const padL = 4, padR = 4, padT = 18, padB = 18;
    const pw = w - padL - padR, ph = h - padT - padB;
    if (pw <= 0 || ph <= 0) return;

    const keys = chart.keys.map(k => dev.id + ':' + k);
    const yMax = chart.percent ? 100 : niceMax(seriesMax(keys));
    const now = isNum(latest.perf.ts) ? latest.perf.ts : Date.now();

    ctx.lineWidth = 1;
    ctx.strokeStyle = getComputedStyle(document.documentElement).getPropertyValue('--grid').trim() || '#ececec';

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
        drawSeries(ctx, hist[dev.id + ':' + k], padL, padT, pw, ph, yMax, color, now, true);
    });

    // 坐标轴标签
    ctx.font = '11px "Segoe UI", system-ui, sans-serif';
    ctx.fillStyle = getComputedStyle(document.documentElement).getPropertyValue('--sub').trim() || '#6a6a6a';
    ctx.textAlign = 'left';
    ctx.fillText('60 ' + t('秒', 's'), padL + 2, h - 5);
    ctx.textAlign = 'right';
    ctx.fillText('0', padL + pw - 2, h - 5);

    return yMax;
}

// ---------- 内容区 ----------
const chartsBox = document.getElementById('charts');
let chartSignature = '';

function currentDevice() {
    const visible = devices.filter(deviceHasData);
    return visible.find(d => d.id === selected) || visible[0] || null;
}

function renderContent() {
    const dev = currentDevice();
    const details = document.getElementById('details');

    if (!dev) {
        document.getElementById('dev-title').textContent = '--';
        document.getElementById('dev-model').textContent = '';
        chartsBox.innerHTML = '';
        details.innerHTML = "<div class='empty'>" + t('暂无数据', 'No data') + "</div>";
        return;
    }

    selected = dev.id;
    document.getElementById('dev-title').textContent = dev.title;
    document.getElementById('dev-model').textContent = dev.model || '';

    const sig = dev.id + '|' + dev.charts.map(c => c.cap + c.keys.join(',')).join(';');
    if (sig !== chartSignature) {
        chartSignature = sig;
        chartsBox.innerHTML = '';
        chartsBox.classList.toggle('grid', !!dev.grid);
        dev.charts.forEach(c => {
            const box = document.createElement('div');
            box.className = 'chart-box';
            box.style.height = c.h + 'px';
            box.innerHTML = "<div class='chart-cap'></div><div class='chart-max'></div><canvas></canvas>";
            box.querySelector('.chart-cap').textContent = c.cap;
            chartsBox.appendChild(box);
        });
    }

    dev.charts.forEach((c, i) => {
        const box = chartsBox.children[i];
        if (!box) return;
        const yMax = drawChart(box.querySelector('canvas'), dev, c);
        if (yMax !== undefined) box.querySelector('.chart-max').textContent = axisLabel(yMax, c);
    });

    let primHtml = '';
    dev.prim.forEach(p => {
        const v = p.v();
        if (v === null || v === undefined || v === '') return;
        primHtml += "<div class='pm'><div class='pm-l'>" + p.l + "</div><div class='pm-v'>" + v + "</div></div>";
    });

    let fieldsHtml = '';
    dev.fields.forEach(f => {
        const v = f[1]();
        if (v === null || v === undefined || v === '') return;
        fieldsHtml += "<div class='frow'><span class='fk'>" + f[0] + "</span><span class='fv'>" + v + "</span></div>";
    });

    details.innerHTML =
        (primHtml ? "<div class='prim'>" + primHtml + "</div>" : '') +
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

window.addEventListener('resize', () => { if (latest) renderAll(); });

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
