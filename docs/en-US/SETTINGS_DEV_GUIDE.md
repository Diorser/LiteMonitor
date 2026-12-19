# LiteMonitor Settings Module Developer Guide

> **Important:** Read and follow these conventions before modifying any code in the Settings module.

---

## 1. Architecture Overview

The Settings module follows a **Draft-Commit** architecture to guarantee thread safety and atomic updates:

- **Live Settings (`Settings.Load()`)**: The global singleton read by the running application. **Never mutate this object directly from UI page code.**
- **Draft Settings (`_draftCfg`)**: A deep clone created when `SettingsForm` opens. All UI controls bind exclusively to this draft copy.
- **Commit Phase**: When the user clicks **OK** or **Apply**, `SettingsChanger.Merge` commits draft changes back into the live settings and triggers side effects via `AppActions`.

**Core Principles:**
* **Isolation**: UI edits are isolated from live background polling until committed.
* **Atomicity**: Changes either apply together on Apply/OK or are discarded cleanly on Cancel.

---

## 2. Adding a New Setting

### Step 1: Define the Property in `Settings.cs`
Add a standard C# auto-property with a sensible default value:
```csharp
public bool ShowSeconds { get; set; } = false;
```

### Step 2: Bind It in a Settings Page (e.g., `TaskbarPage.cs`)
Bind the control directly to `Config` (which points to `_draftCfg`).
**Do not** create custom setter helper methods in `SettingsChanger`.

```csharp
// ✅ Correct (bind directly to Draft Config)
group.AddToggle(this, "Menu.ShowSeconds",
    () => Config.ShowSeconds,
    v => Config.ShowSeconds = v);

// ❌ Incorrect (avoid boilerplate setters)
// SettingsChanger.SetShowSeconds(Config, v);
```

### Step 3: Guard Runtime-Updated Properties (Optional)
If the new property is updated at runtime by background threads (e.g., `RecordedMaxCpuPower`):
1. Open `src/Core/Actions/SettingsChanger.cs`.
2. Add the property name to the `runtimeProps` exclusion set in `Merge`.
3. **Why**: Prevents stale draft snapshots from overwriting fresher values recorded while the Settings window was open.

---

## 3. Coding Rules

### ✅ DOs
* **Rely on `SettingsChanger.Merge`**: Reflection automatically merges standard scalar properties.
* **Use `SettingsChanger.UpdateMonitorList`**: Preserve dynamic plugin properties when updating `MonitorItems`.
* **Update `AppActions`**: If changing the setting requires immediate side effects (restarting timers, reloading themes, etc.), wire them into `AppActions.ApplyAllSettings`.

### ❌ DON'Ts
* **Never** call `Settings.Save()` inside individual settings pages (such as `PluginPage`). Saving is atomic and owned by `SettingsForm`.
* **Never** modify live `Settings.Load()` from UI pages. Always use the `Config` property on `SettingsPageBase`.
* **Never** add side-effect calls (such as `SyncToLanguage`) inside `SettingsChanger`; keep it purely data-focused.

---

## 4. Best Practices

### Null Safety
Always guard `Config` against `null` inside lambdas and event handlers, because controls are initialized before `SetContext` injects `Config`:
```csharp
v => { if (Config != null) Config.SomeProp = v; }
```

### UI Components
Use `LiteSettingsGroup` and `SettingsUIBuilder` extension methods (`AddToggle`, `AddCombo`, `AddComboPair`, etc.) rather than instantiating raw WinForms controls manually.

### Localization
* Never hardcode user-facing strings. Use `LanguageManager.T("Key")`.
* When adding new keys, ensure they exist in `resources/lang/en.json`, `resources/lang/pt-br.json`, and `resources/lang/zh.json`.

---

## 5. Troubleshooting

* **Q: My setting resets after clicking Apply/OK.**  
  * A: Check if the property was mistakenly added to `runtimeProps` in `SettingsChanger.cs`, or if `Merge` skips it.

* **Q: The setting saves to JSON, but the UI does not update.**  
  * A: Wire the runtime refresh logic into `AppActions.ApplyAllSettings`.

* **Q: Opening Settings throws a `NullReferenceException`.**  
  * A: Check if `Config` is accessed in the page constructor. `Config` is `null` during construction and injected later in `SetContext` / `OnShow`. Move dependent logic into `OnShow` or lazy lambdas.
