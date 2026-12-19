# LiteMonitor Plugin Development Guide (v1.0)

Welcome to the LiteMonitor Plugin System!

This guide is designed for beginners and helps you create your own monitoring plugins from scratch. No programming experience is required — just basic familiarity with JSON.

---

## 📚 Table of Contents

1. [What Is a Plugin?](#1-what-is-a-plugin)
2. [Quick Start: Your First Plugin](#2-quick-start-your-first-plugin)
3. [Core Concept: How Data Flows](#3-core-concept-how-data-flows)
4. [Configuration Reference](#4-configuration-reference)
   * [4.1 Meta (Basic Information)](#41-meta-basic-information)
   * [4.2 Inputs (User Configuration)](#42-inputs-user-configuration)
   * [4.3 Execution (Fetching Data)](#43-execution-fetching-data)
   * [4.4 Extract (Parsing Data)](#44-extract-parsing-data)
   * [4.5 Process (Transforming Data)](#45-process-transforming-data)
   * [4.6 Outputs (Displaying Results)](#46-outputs-displaying-results)
5. [Practical Examples](#5-practical-examples)
6. [FAQ](#6-faq)

---

## 1. What Is a Plugin?

A LiteMonitor plugin is a plain **`.json` text file** stored in the `resources/plugins/` directory.
It tells LiteMonitor:
1. **Where to fetch data** (e.g., querying a REST API)
2. **How to process data** (e.g., formatting numbers or mapping status colors)
3. **How to display data** (e.g., showing `"NYC 25°C"` on the panel or taskbar)

> **Note on Built-in Plugins:** Built-in global plugins (`Crypto`, `Exchange`, `GitHub`, `ProxyLatency`, `UniversalAPI`) work globally out of the box, while region-specific plugins (`Bilibili`, `Hitokoto`, `Holiday`, `PublicIP`, `Stock`, `Weather`, `WeiboHot`) query upstream Chinese APIs.

---

## 2. Quick Start: Your First Plugin

Let's write the simplest possible plugin: **displaying static text**.

**Steps:**
1. Create a new file `Hello.json` inside `resources/plugins/`.
2. Paste the following content and save:

```json
{
  "id": "hello_world",
  "meta": {
    "name": "Hello World",
    "version": "1.0",
    "author": "Me",
    "description": "My first plugin"
  },
  "execution": {
    "type": "chain",
    "interval": 60,
    "steps": []
  },
  "outputs": [
    {
      "key": "msg",
      "label": "Demo",
      "format_val": "Hello World!",
      "unit": ""
    }
  ]
}
```
*(Note: Standard JSON does not allow comments; omit `//` comments in actual plugin files.)*

3. Restart LiteMonitor.
4. Open **Settings → Plugins**, enable **Hello World**, and click **Apply/OK** — `"Hello World!"` will appear in your monitor panel.

---

## 3. Core Concept: How Data Flows

Understanding the **Context (variable pool)** is the key to building plugins. Think of it as a shopping basket passed from step to step:

1. **Inputs**: Settings entered by the user (e.g., `city`) are placed into the basket first:
   * Basket: `{ "city": "Seattle" }`
2. **Execution & Extract**: The plugin fetches an API response and extracts fields such as `temp`:
   * Basket: `{ "city": "Seattle", "temp": "25" }`
3. **Process**: Transforms format or enrich variables (e.g., generating `temp_display`):
   * Basket: `{ "city": "Seattle", "temp": "25", "temp_display": "25°C" }`
4. **Outputs**: Finally, LiteMonitor reads `temp_display` from the basket and renders it on screen.

---

## 4. Configuration Reference

### 4.1 Meta (Basic Information)
Describes the plugin in the Settings UI.

```json
"meta": {
  "name": "Weather Monitor",
  "version": "1.0",
  "author": "Your Name",
  "description": "Fetches live weather from WeatherAPI"
}
```

### 4.2 Inputs (User Configuration)
Defines configurable fields shown in the plugin settings card.

```json
"inputs": [
  {
    "key": "city",
    "label": "City Name",
    "type": "text",
    "default": "Seattle",
    "placeholder": "Enter city name",
    "scope": "target"
  }
]
```

**About `scope`:**
* `"target"` (**Recommended**): Configured independently per target entry. For example, you can add two targets — one for New York and one for San Francisco.
* `"global"`: Shared across the entire plugin instance (ideal for shared API keys).

### 4.3 Execution (Fetching Data)
Defines how data is fetched.

**1. `api_json` (Single Request)**
Fetches a single URL and parses JSON.

```json
"execution": {
  "type": "api_json",
  "url": "https://api.weather.com/v1/current",
  "method": "GET"
}
```

**2. `chain` (Multi-Step Pipeline / Advanced)**
Supports sequential steps, proxies, caching, conditional skipping, and fallback steps.

```json
"execution": {
  "type": "chain",
  "interval": 60,
  "steps": [
    {
      "id": "step1",
      "url": "https://www.gstatic.com/generate_204",
      "proxy": "{{proxy_server}}",
      "cache_minutes": 0
    }
  ]
}
```

**Fallback Steps on Primary Failure**

A step can set `"continue_on_error": true` so execution continues to subsequent steps if the request fails, times out, or extracts invalid fields (`❓` / `❌`). By default (`false`), an error aborts the chain. When `continue_on_error` is enabled, any partial extractions or transforms from the failed step are discarded so prior context variables remain clean; user cancellation never triggers fallback.

A fallback step can set `"skip_if_set": "rest"`: if the primary step already populated a non-empty `rest` (including `"0"`), the fallback step is skipped. Keep `"continue_on_error": false` on the final fallback step so an error is still surfaced if every source fails.

The built-in `Holiday.json` uses this pattern: it queries the holiday API first and falls back to `native://newyear` if no data is available, returning `name`, `date` (ISO Gregorian `yyyy-MM-dd`), and `rest` (calendar days until New Year's Day). Avoid long cross-day caching on fallback steps.

### 4.4 Extract (Parsing Data)
Extracts values from the API response into context variables.

Suppose the API returns:
```json
{
  "location": { "name": "Seattle" },
  "data": {
    "current": { "temp_c": 25.5 },
    "forecast": [ { "day": "Mon" }, { "day": "Tue" } ]
  },
  "rates": { "USD": 1.08 }
}
```

**Path Syntax:**

| Target Variable | JSON Path | Description |
| :--- | :--- | :--- |
| `"city_name"` | `"location.name"` | Object property |
| `"temperature"` | `"data.current.temp_c"` | Nested property |
| `"tomorrow"` | `"data.forecast[1].day"` | Array index (0-based) |
| `"my_rate"` | `"rates.{{currency}}"` | **Dynamic path**: resolves `{{currency}}` at runtime |
| `"raw_html"` | `"$"` | **Full body**: when `response_format` is `"text"` |

```json
"extract": {
  "temp": "data.current.temp_c",
  "city_name": "location.name"
}
```

### 4.5 Process (Transforming Data)
An ordered list of transforms executed sequentially after extraction.

#### Built-in Functions:

**1. `regex_replace`**
Replaces text matching a regular expression. The `to` field supports `{{variable}}` placeholders.

```json
{
  "var": "temp_fixed",
  "source": "temp",
  "function": "regex_replace",
  "pattern": "(\\d+\\.\\d).*",
  "to": "$1"
}
```

**2. `regex_match`**
Extracts a capture group from text (commonly used with `"response_format": "text"`).

```json
{
  "var": "ip",
  "source": "raw_html",
  "function": "regex_match",
  "pattern": "Current IP Address: (\\d+\\.\\d+\\.\\d+\\.\\d+)",
  "to": "1"
}
```

**3. `threshold_switch`**
Maps numeric values to status strings (commonly used for color states: `"0"` = Green/Safe, `"1"` = Yellow/Warn, `"2"` = Red/Crit).

```json
{
  "var": "color_state",
  "source": "cpu_usage",
  "function": "threshold_switch",
  "value_map": {
    "0": "0",
    "80": "1",
    "90": "2"
  }
}
```

**4. `map`**
Maps exact keys to display strings or icons.

```json
{
  "var": "weather_icon",
  "source": "condition",
  "function": "map",
  "map": {
    "sunny": "☀️",
    "cloudy": "☁️",
    "rainy": "🌧️"
  }
}
```

**5. `resolve_template`**
Resolves a template string stored in `source` using the current context.

```json
{
  "var": "full_text",
  "source": "display_template",
  "function": "resolve_template"
}
```

### 4.6 Outputs (Displaying Results)
Defines what LiteMonitor displays in the Panel, Taskbar, and Web UI.

```json
"outputs": [
  {
    "key": "main",
    "label": "{{city_name}}",
    "short_label": "W",
    "format_val": "{{temp}}",
    "unit": "°C",
    "color": "{{color_state}}"
  }
]
```

**💡 Advanced Template Syntax:**

1. **Fallback (`??`)**: Uses the first non-empty variable or quoted literal:
   * `{{city_name ?? city ?? 'Loading...'}}`
   * `{{target_url ?? 'https://example.com'}}`

2. **Ternary (`? :`)**: Chooses between two values based on whether a variable is non-empty:
   * `{{is_running ? 'Running' : 'Stopped'}}`
   * `{{proxy ? proxy_ip : 'Direct'}}`

3. **Built-in Variables**:
   * `__latency__`: Round-trip HTTP request latency in milliseconds (`ms`).

> **Tip:** Wrap string literals inside `{{...}}` in single quotes `'...'`.

---

## 5. Practical Examples

### Example 1: Simple Public IP Lookup (Standard JSON)

```json
{
  "id": "public_ip",
  "meta": { "name": "Public IP", "version": "1.0", "author": "Demo" },
  "execution": {
    "type": "chain",
    "interval": 300,
    "steps": [
      {
        "id": "get_ip",
        "url": "https://api.ipify.org?format=json",
        "extract": { "ip": "ip" }
      }
    ]
  },
  "outputs": [
    { "key": "ip", "label": "Public IP", "format_val": "{{ip}}" }
  ]
}
```

### Example 2: Auto-Located Weather (Chained Steps + Caching + Skip Condition)

```json
{
  "id": "auto_weather",
  "meta": { "name": "Auto Weather", "version": "1.0", "author": "Demo" },
  "inputs": [
    { "key": "manual_city", "label": "City (Optional)", "type": "text", "placeholder": "Leave blank to auto-locate" }
  ],
  "execution": {
    "type": "chain",
    "interval": 600,
    "steps": [
      {
        "id": "locate",
        "url": "http://ip-api.com/json",
        "skip_if_set": "manual_city",
        "cache_minutes": 60,
        "extract": { "city": "city" }
      },
      {
        "id": "weather",
        "url": "https://wttr.in/{{manual_city ?? city}}?format=j1",
        "extract": {
          "temp": "current_condition[0].temp_C",
          "desc": "current_condition[0].weatherDesc[0].value"
        }
      }
    ]
  },
  "outputs": [
    {
      "key": "main",
      "label": "{{manual_city ?? city}}",
      "format_val": "{{temp}}°C {{desc}}"
    }
  ]
}
```

### Example 3: Exchange Rate Monitor (Dynamic JSON Path)

```json
{
  "id": "exchange_rate",
  "meta": { "name": "Exchange Rate", "version": "1.0", "author": "Demo" },
  "inputs": [
    { "key": "target", "label": "Target Currency", "default": "USD", "scope": "target" }
  ],
  "execution": {
    "type": "chain",
    "interval": 60,
    "steps": [
      {
        "id": "fetch",
        "url": "https://api.frankfurter.app/latest?to={{target}}",
        "extract": {
          "rate": "rates.{{target}}"
        }
      }
    ]
  },
  "outputs": [
    { "key": "rate", "label": "EUR/{{target}}", "format_val": "{{rate}}" }
  ]
}
```

---

## 6. FAQ

**Q: Why does it show `❌` (Error)?**  
A: Usually the HTTP request failed or timed out. Verify the URL, network connectivity, and proxy settings.

**Q: Why does it show `❓` (Unknown)?**  
A: JSON extraction failed. Check that your `extract` path matches the API's JSON response structure.

**Q: Why does it show `⛔` (Empty)?**  
A: Extraction succeeded, but the field value was empty or null.

**Q: My edits to a plugin JSON did not take effect.**  
A: Toggle the plugin off → Apply → toggle back on → Apply in Settings, or restart LiteMonitor.
