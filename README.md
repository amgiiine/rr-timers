# RR Timers

A tiny always-on-top Windows box of station timers for ROB RUN. Click a row, wait for
the chime. Built for a second monitor: no hotkeys, no microphone, no clicking into the
game — just the box.

| Row | Base | Upgraded |
|---|---|---|
| Workbench | 30 min | **24 min** (toggle) |
| Contrabench | 30 min | **26 min** (toggle) |
| Freezer | 45 min per load* | — |
| Meth cook | 60 min | — |
| Custom | your choice | — |

Add one Freezer row per slot you run — a tier-1 freezer has 4 slots, tier 2 has 6,
tier 3 has 8 — and each slot gets its own 45-minute countdown.

*Community wikis claim 30 min per load but flag it unmeasured; play-measured batches ran longer, so the
default is 45. Time one of your loads (Set remaining makes re-syncing easy) and set Minutes to match.

**Custom timers:** right-click anywhere → **Add Custom timer** for anything else, then
right-click the row → **Minutes** to set its length (the INI takes odd values like 17.5
too). Every row's right-click menu has the same Minutes picker.

**Re-syncing with the game:** the game keeps its station timers even when this app is
closed. If a row's countdown drifts from reality, right-click the running row →
**Set remaining…** and type what the game really has left — `10:01`, plain minutes
(`90`), or `1:23:45`.

Add as many rows as you run benches/houses — each keeps its own countdown.

## Build it (Windows 10 / 11)

You don't need to install anything. The build uses the C# compiler that ships with
Windows.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

That produces `dist\RRTimers.exe`. Double-click it. Before you trust it, you can make
it prove itself:

```powershell
dist\RRTimers.exe --selftest .
```

That runs its own checks (config round-trips, the timer engine against a hand-turned
clock) and renders the box to PNGs in the folder, then prints `SELFTEST OK`.
Delete the PNGs and `selftest.txt` afterwards if you like.

## Using it

- **Click an idle or READY row** — starts it. A READY row restarting also silences its
  alert.
- **Running row** — a stray single click does nothing (the status line tells you);
  **double-click** restarts.
- **Right-click a row** — Start/Restart · Stop · **Upgraded (24 min)** (workbench rows)
  · Remove. The upgrade applies at the *next* start, never mid-cycle.
- **Right-click elsewhere** — Add Workbench / Add Freezer / Add Meth cook · Reset all ·
  Always on top · Voice alerts · Remind every · Opacity · Edit settings · Reload · Exit.
- **Drag the box** to wherever you want it (that's on the game's screen or your second
  monitor — it never steals focus from the game either way).
- **Tray icon** — left-click shows/hides the box, right-click has the same menu.
- Exclusive fullscreen hides any overlay; use borderless or windowed.

When a timer finishes: chime + the row flashes READY + a voice says
"Workbench is ready" + a tray balloon, repeating every 2 minutes until you restart or
stop that row (all of that is configurable).

## Settings

Right-click the box → **Edit settings** opens `RRTimers.ini` in Notepad. It is created
on first run next to the exe (or in `%AppData%\RRTimers` if that folder isn't
writable). Save, then **Reload settings**.

```ini
[settings]
volume=100               ; 0 to 100
voice=on                 ; say the alert out loud when a timer finishes
remind_every_seconds=120 ; repeat the alert while a timer sits finished. 0 = alert once
opacity=92               ; 30 to 100
always_on_top=on
upgraded_default=off     ; new workbench rows start upgraded

[timer]
type=workbench           ; workbench | freezer | meth
name=Workbench
minutes=30               ; base minutes, before the upgrade cut
upgraded=off             ; workbench rows only: 30 min becomes 24
```

Keep your own notes in `[settings]` — the app rewrites the `[timer]` blocks when you
add or remove rows. Timers survive closing the app or the PC (`RRTimers.state`, beside
the INI); a finished timer older than 6 hours is not resurrected as READY.

## What it doesn't do

- No network code. Nothing is sent or fetched, ever.
- No microphone, no listening, no hotkeys.
- It never opens, reads, injects into or changes the game process, its files, its
  memory or its network traffic.
- No admin rights. Uninstall = delete the folder.

## For developers

- `src\RRTimers.cs` — the whole app in one file (C# 5, so the in-box compiler builds it).
- `build.ps1` — the build.
- `verify\RRTimers.verify.csproj` — optional Linux-side compile check against the
  .NET Framework 4.8 reference assemblies with `LangVersion 5` pinned:
  `dotnet build verify/RRTimers.verify.csproj` (needs the .NET SDK; it downloads the
  reference pack from NuGet).
- `--selftest <folder>` — headless check run (also works under `xvfb-run` + Mono).

Shape borrowed with thanks from [ThisIsShran/rob-run-timers](https://github.com/ThisIsShran/rob-run-timers) (MIT) —
the audit of that repo is what made this one quick to write.

## License

MIT. Use it, change it and share it. Unofficial fan tool, not affiliated with ROB
RUN's developer; only they can say whether overlays are allowed.
