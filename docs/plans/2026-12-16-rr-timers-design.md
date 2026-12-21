# RR Timers — design

**Date:** 2026-12-16 · **Status:** approved (user, 2026-12-16)
**Later (2026-12-17+):** the design held except one line — the Server wipe dialog
added a single optional network call (a GET to metaforge.app when you press Fetch).
The README's "What it doesn't do" section is the current truth.

A tiny always-on-top Windows timer box for ROB RUN stations. Click-only (it lives on a
second monitor), no mic, no hotkeys, no network, no game access. The rob-run-timers
shape: one C# file, compiled by the csc.exe that ships with Windows via build.ps1.

## Rows

| Row        | Base    | Upgraded |
|------------|---------|----------|
| Workbench  | 30 min  | toggle → 24 min |
| Freezer    | 45 min  | — |
| Meth cook  | 60 min  | — |

- Start with one of each; right-click anywhere → Add Workbench / Add Freezer / Add
  Meth / Reset all. Right-click a row → Start/Restart · Stop · Upgraded ✓ (workbench
  only) · Remove. Any number of rows, each with its own countdown.
- Click an idle or READY row starts it. A running row ignores a stray single click
  (status hint "double-click to restart"); double-click restarts. Clicking a READY row
  restarts it (acknowledges + starts the next cycle).
- The Upgraded toggle takes effect at the next start.

## Alerts (full)

Chime (WAV generated in memory) + row flashes READY + Windows voice (SAPI
SpeechSynthesizer) says "<name> is ready" + tray balloon. Repeats every
`remind_every_seconds` (default 120, 0 = once) until the row is restarted or stopped.

## The box

Borderless dark card, always-on-top (toggle), drag to move, position + bounds
remembered per monitor validity; opacity 30–100; volume 0–100; tray icon (left-click
show/hide, right-click menu). Rows: name, big countdown, "ready at h:mm tt" sub-line,
progress bar. READY rows flash in the row's colour.

## Persistence

- `RRTimers.ini` beside the exe (%APPDATA%\RRTimers fallback, probe write first):
  `[settings]` volume, voice, remind_every_seconds, opacity, always_on_top,
  upgraded_default; `[timer]` blocks: type, name, minutes (base), upgraded.
  Editable in Notepad; "Reload settings" re-reads it. Created from a default on first
  run. INI wins over defaults; rows come from the INI.
- `RRTimers.state`: window position + running/ready end-times (UTC ticks) so timers
  survive closing the app or the PC.

## Guarantees

No network code. No microphone. No hotkey registration. No game process, file,
memory or input access. No admin rights. Single-instance mutex. MIT.

## Naming / layout

`RRTimers.exe` ("RR Timers") — distinct from ThisIsShran's RobRunTimers.exe. Repo:
`~/robrun-timers/` (standalone git repo). Files: `src/RRTimers.cs` (whole app),
`build.ps1` (logoless: system icon, compiles with Framework csc + System.Speech),
`README.md`, `.gitignore`.

## Verification

No mono/dotnet in WSL at design time — install Mono (mcs + winforms + libgdiplus),
compile the exact file, and run a headless `--selftest <folder>`:
- config parser round-trip (defaults → INI text → parse → same rows/values; junk
  lines ignored; bad numbers fall back),
- render the box in sample states (running/ready/idle, upgraded on) to PNGs,
- print a report (row count, state transitions, alert scheduling).
Windows build by the user: copy folder, `powershell -NoProfile -ExecutionPolicy
Bypass -File build.ps1` → `dist\RRTimers.exe`.
