# RR Timers Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (inline, single-file app) to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A click-only always-on-top Windows timer box for ROB RUN stations (workbench 30→24 upgraded, freezer 45, meth cook 60), add/remove rows, full alerts, INI+state persistence, built by Windows' own csc via build.ps1.

**Architecture:** One C# file `src/RRTimers.cs` (WinForms, .NET Framework 4): `Row` model + `Config` INI parser + `OverlayForm` (render/click/menus/tray) + `Sounds` (in-memory WAV) + `Program` (single-instance, `--selftest`). Deterministic clock hook for tests.

**Tech Stack:** C# / .NET Framework 4 (WinForms, System.Speech synth, System.Drawing). Build: `build.ps1` with Framework csc. Verification on this box: Mono (`mcs` + `libgdiplus` + System.Speech) compile + headless `--selftest`.

**Spec:** `docs/plans/2026-12-16-rr-timers-design.md`

## Global Constraints

- No network code. No microphone/listener. No hotkey registration. No game process/file/memory/input access. No admin rights. (Spec: Guarantees)
- Row defaults verbatim: Workbench 30 min (upgrade → 24, factor 0.8, workbench rows only), Freezer 45, Meth cook 60.
- Click-only: no global shortcuts; everything on the box or its right-click menus.
- `RRTimers.exe` / "RR Timers"; INI `RRTimers.ini`; state `RRTimers.state`; `%APPDATA%\RRTimers` fallback after a probe-write failure.
- Alert repeats every `remind_every_seconds` (default 120; 0 = once; floor 15 between repeats).
- MIT license header; comments match rob-run-timers' density/idiom (plain sentences, explain the why).

## Interfaces (the contract every task codes against)

```csharp
static Func<DateTime> UtcNow = () => DateTime.UtcNow;      // selftest overrides for determinism

class Row {
    string Type;    // "workbench" | "freezer" | "meth"
    string Name; double Minutes; bool Upgraded;
    bool Running, Ready;
    DateTime EndsUtc, NextRemindUtc, LastStartUtc;
    double EffectiveMinutes;  // Upgraded && workbench ? max(1, round(Minutes*0.8)) : Minutes
    int TotalSeconds;         // max(1, round(EffectiveMinutes*60))
}

class Config {
    bool Voice; int Volume;   // 0..100
    int RemindSeconds;        // >=0
    int Opacity;              // 30..100
    bool TopMost; bool UpgradedDefault;
    List<Row> Rows; string Path;
    static Config Load(string path);           // creates INI from DefaultText if missing
    static Config Parse(string text);          // zero rows -> default rows
    string BuildIni();                          // serialize rows+settings back
}

class OverlayForm : Form {
    void StartRow(int idx);                   // click/restart: sets EndsUtc = UtcNow()+TotalSeconds
    void StopRow(int idx);
    void FireAlert(int idx, bool first);      // chime + speak "<Name> is ready" + balloon (first only)
    void OnTick();                            // 500 ms: end detection, remind scheduling, repaint key
}
```

**INI grammar** (created from `DefaultText` on first run):

```
[settings]
volume=100
voice=on
remind_every_seconds=120
opacity=92
always_on_top=on
upgraded_default=off

[timer]
type=workbench        ; workbench | freezer | meth
name=Workbench
minutes=30            ; base minutes, before the upgrade cut
upgraded=off          ; workbench rows only
```

Notes/` ;` comments stripped like rob-run-timers (`StripNote`). Unknown types, bad
numbers, missing fields fall back to that type's defaults; `[timer]` with no type is
a workbench. Parsing never throws.

**State file** (`RRTimers.state`): `pos=x,y` then one `end.<i>.<type>=<utc ticks>` per
non-idle row (ordinal i). Load: apply by index when the stored type matches the row's
type; `ends > now` → Running, else `now - ends < 6 h` → Ready (silent, no remind spam).

**Click semantics:** hit test `RowAt(y)`; single click idle/ready → Start (READY row:
restart = acknowledge); running row single click → status hint "double-click to
restart <name>"; double-click running → restart. Right-click on a row → row menu
(Start/Restart · Stop · Upgraded ✓ workbench-only · Remove); right-click elsewhere →
main menu (Add Workbench / Add Freezer / Add Meth · Reset all · Always on top ✓ ·
Voice ✓ · Remind every → · Opacity → · Edit settings · Reload settings · Exit).
Row changes rewrite the INI's `[timer]` blocks (settings keys preserved).

---

### Task 1: Scaffold, Config model, selftest harness, build loop

**Files:** Create `src/RRTimers.cs` (Config + Row + DefaultText + Program skeleton +
`--selftest <dir>`), `build.ps1`, `.gitignore` (`dist/`, `*.exe`).

- [ ] Install Mono toolchain (compile host): `sudo apt-get install -y mono-devel libgdiplus`; verify `mcs --version` and `/usr/lib/mono/4.5/System.Speech.dll` exists (else `apt-get install -y libmono-system-speech4.0-cli` or nearest name).
- [ ] Write Config/Row/DefaultText/Parse/BuildIni/Load + Program.Main `--selftest` skeleton (checks runner: `Check(name, cond)` accumulates, report text + exit 1 on any fail).
- [ ] Selftest checks (write BEFORE the parser, red first): defaults parse to exactly workbench 30 / freezer 45 / meth 60; `BuildIni→Parse` round-trip preserves settings + rows; junk INI (bad number, unknown type, `[timer]` with no type, empty text) falls back without throwing; EffectiveMinutes: workbench upgraded 30→24, freezer upgrade flag ignored.
- [ ] Compile + run: `mcs -out:/tmp/rrt.exe -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Speech.dll src/RRTimers.cs && mono /tmp/rrt.exe --selftest /tmp/rrt-self` → exit 0, `SELFTEST OK`.
- [ ] Commit `feat: config model + ini parser + selftest harness`.

### Task 2: Overlay window, rendering, click semantics

**Files:** Modify `src/RRTimers.cs` (add `OverlayForm`).

- [ ] Form: borderless, `WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW`, DPI-aware, always-on-top, tray icon, drag-to-move with saved bounds, opacity, 500 ms tick repaint key.
- [ ] Render: per-row name / big countdown (`m:ss` / `h:mm:ss`) / `ready at h:mm tt` sub / progress bar; READY rows flash in row colour; idle shows base vs upgraded minutes ("30 min" or "24 min · upgraded"). Status line under rows.
- [ ] Click semantics + hit tests exactly as the contract; row and main context menus (menus exist and act; Add/Remove rewrite INI rows).
- [ ] Selftest adds: render three sample states to PNGs in the selftest dir (`overlay_ready.png`, `overlay_running.png`, `overlay_idle_upgraded.png`); assert `RowAt` boundaries and that PaintKey differs between running/ready/idle.
- [ ] Compile + selftest green; **Read one PNG** to eyeball layout. Commit `feat: overlay window, render, click + menus`.

### Task 3: Timer engine + alerts

**Files:** Modify `src/RRTimers.cs` (OnTick, FireAlert, Sounds, PlayAsync, tray balloon).

- [ ] `Sounds.Tone/Alert/Blip` (in-memory RIFF WAV, rob-run-timers idiom), `PlayAsync(wav, say)` on a worker with a busy flag; `SpeechSynthesizer` constructed in try/catch (mono may lack voices — alert still chimes).
- [ ] OnTick via `UtcNow()`: end → Ready + first alert + `NextRemind = now + RemindSeconds` (0 → MaxValue); Ready past NextRemind → repeat alert, `NextRemind += max(15, RemindSeconds)`.
- [ ] Selftest adds (clock overridden, no real audio — synth off via `voice=off` toggle for headless): start at T, advance 24 min → workbench-upgraded row is Ready; remind counter fires exactly twice across +250 s at remind=120; freezer unaffected by upgrade flag; state save/load round-trip keeps EndsUtc.
- [ ] Compile + selftest green. Commit `feat: timer engine, alerts, persistence`.

### Task 4: Docs + final verification + hand-off

**Files:** Create `README.md`; final pass on all.

- [ ] README: what it is, Windows build (copy folder, `build.ps1`), usage (clicks, menus), INI reference, guarantees, MIT; credit rob-run-timers' shape.
- [ ] Full selftest run clean; PNGs re-checked; `git status` clean; commit `docs: readme`.
- [ ] Hand-off message: \\wsl.localhost copy path, the one-line Windows build command, SmartScreen note.

## Self-review

- Spec coverage: rows/upgraded ① Task 1+2, alerts ③ Task 3, box/drag/opacity ② Task 2, persistence ①+③, menus ②, verification ①–③, Windows build ④. Guarantees: no net/mic/hotkey code is ever written (grep-checked at Task 4).
- No placeholders: INI grammar, signatures, click rules, assertion lists are pinned above; task steps reference them, not "TBD".
- Type consistency: names above are the single source (`Row.EffectiveMinutes`, `Config.BuildIni`, `UtcNow`, `StartRow/StopRow/FireAlert/OnTick`).
