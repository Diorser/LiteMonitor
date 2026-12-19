# LiteMonitor 1.3.7 Release Notes

1. Fixed the Holiday Countdown plugin showing an error when the remote API returns no data; automatically falls back to a local New Year's Day countdown when the endpoint is unavailable.
2. Added explicit fallback step support (`continue_on_error` / `skip_if_set`) to the plugin execution engine, and fixed error HTML caching and status overwrite issues when tasks are canceled.
3. Fixed ticker symbol sanitization for indices such as NASDAQ-100 (`Stock.json`) and updated the Exchange Rate plugin default short label to display the full currency pair (`{{from}}/{{to}}`).
4. Fixed RAM/VRAM capacity vs. percentage unit mismatches and unified formatting across the desktop panel, taskbar, and web view.
5. Fixed custom group aliases being lost when saving monitor settings multiple times.
6. Improved GPU sensor initialization, automatic GPU selection, fan mapping, and periodic cache synchronization; fixed concurrency boundaries during map rebuilds.
7. Improved CPU clock speed reading and fallback calculation, filtering out anomalous frequency samples.
8. Improved WebSocket header compatibility for the Web UI, fixed authentication for passwords containing special characters, and enforced connection limits on slow or incomplete requests.
9. Restored strict system HTTPS certificate validation for update checks, update package downloads, and all HTTP clients, rejecting untrusted server certificates.

## Release Checklist Note
- Both the main executable and updated plugin JSON files must be deployed together; replacing `Holiday.json` alone does not include the new engine fallback capabilities.
- Upload and verify the 1.3.7 release archive before updating `resources/version.json` and online update manifests.
