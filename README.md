# RR Timers

A tiny always-on-top Windows box of station timers for ROB RUN. Click a row, wait for
the chime. Built for a second monitor: no hotkeys, no microphone, no clicking into the
game — just the box.

![RR Timers over the game](assets/screenshot.png)

**Install:** grab `RRTimers-Setup.exe` from [the latest release](../../releases) and
run it — no admin, installs to your own folder, adds a desktop shortcut. Prefer no
installer? The portable zip unzips anywhere and runs.

**Just want to use it?** Read **[GUIDE.md](GUIDE.md)** — the player's guide. The rest
of this file is the build/developer story.

| Row | Base | With mods |
|---|---|---|
| Workbench | 30 min | 24 (one tool) → **10:30** (full kit) |
| Contrabench | 30 min | **25:30** / **22:30** (printer grades) |
| Freezer | 60 min per load | **45:11** (both modules) |
| Meth cook | 60 min | — |
| Grow table | 60 min | —† |
| Crate open | 15 min | — |
| Safe open | 60 min | — |
| Looty Bay | 35 min | — |
| Tax batch | 60 min | — |
| Wipe raid | 7 days | — |
| Reagents | counter | — | click +1, right-click −1 — the backlog at a glance |
| Grow table card | 6 tables | — | one card fills table by table: 6/6, then one more click starts the next; right-click un-winds |
| Custom | your choice | — |

Add one Freezer row per slot you run — a tier-1 freezer has 4 slots, tier 2 has 6,
tier 3 has 8 — and each slot gets its own countdown.

**Freezer = 60 min, from the game's own data** (settled 2026-12-16). The startup
balance table `cargoChargeWorkbenches` gives every freezer tier a 6-minute charge
tick, and `cumulativeCargos` gives a Crystalline Concentrate 10 points to freeze —
10 × 6 min = **60 min**. The same capture calibrates itself three ways: the grow
table's 36-second tick × 100 points = the 60-min grow every source measured, the
powder bag's 30-min open timer is the workbench 30 we all know, and the speedup
bonuses (evaporator +11.7%, refrigerant +13%) match the community numbers exactly.
The "30 min per load" the wikis quote was never measured — it was a guess that
propagated (the helper app ships it flagged "not measured by us yet"). The
**Mods** checkbox for both freezer modules = **45:11** by the subtractive model —
the same formula that predicted both measured grow-table timings to the minute; if
your modded freezer finishes elsewhere, set the real time with Minutes → Other….

The six researched rows (added 2026-12-16, from the timers report — every number
community-verified, the crate's 900-second open timer read straight from game data):

- **Grow table — 60 min** for every rarity, agreed everywhere. †The booster math forks
  (fan +12% / pump +14% / UV +24%: all three = 40 min by one formula, 30 min by the
  other, and the only in-game timing says 30), so **tick the boosters you actually
  installed** — all three = 30, exactly what the one real timing measured.
- **Crate open — 15 min** for a Collection Crate at the cargo workbench (most cargo is
  30; the crate is half).
- **Safe open — 60 min** — safes take an hour where suitcases and crates take 30.
- **Looty Bay — 35 min** — the city clock is 40 min and the game only warns in the
  last 5, so this row chimes when it's time to leave, not when the gear is gone.
- **Tax batch — 60 min** — the only measurement out there is one player's 59 minutes;
  recalibrate against your own van.
- **Wipe raid — 7 days** (10,080 min) — the raid lands 7 days after a server opens
  (servers are said to close at 6 d 23 h; set 10020 if you want the earlier mark).

**The speedup items** (researched 2026-12-17 from the game's own balance tables).
Stacking is subtractive — `time × (1 − sum of bonuses)` — confirmed by four
independent points (both measured grow timings, and the play-observed 30→24 and
30→26 below):

- **Cargo open workbench** (workbench / crate / safe rows): Locksmith Tools +20%,
  Cargo Saw +20%, Plasma Cargo Cutter +25% — three separate slots, so a bench can
  hold all three — and they're all in the row's **Mods** menu now, so ticking what
you installed does the math: one 0.2 tool → 24, full kit → 10:30, safe 60 → 21,
crate 15 → 5:15.
- **Contraband Workbench**: Label Printer, two grades — +15% (30 → **25:30**,
  play-measured) and +25% (30 → **22:30**).
- **Freezer**: Evaporator +11.7% and Refrigerant +13% — both → 45 (in the Mods menu).
  If your settlement borders the Global Map's **Laboratory** building, tick **Lab
  settlement +20%** too: 60 → 48, with both modules 33:11.
- **Meth cook**: the reactor's mod slots (engine / thermometer / converter) improve
  *quality odds*, not speed — the only speedup is the reactor tier, and meth rows
  have a **Reactor tier** picker: tier 1 = 60 min (4 trays, one per 15:00), tier 2
  = 53 min (6 per 8:50), tier 3 = 44:56 (8 per 5:37) — game data, exact to the
  second (the community's "3600/3180/2696 per reagent" were these totals mislabeled).
  The **Laboratory** settlement building ("whole cooking cycle 20% faster — reactor,
  freezer, lab table") is the one location bonus that touches timers, and it lives in
  the same Mods menu as **Lab settlement +20%**: tier 1 → 48 min (tray every 12:00),
  tier 2 → 42:24 (tray every 7:04), tier 3 → 35:57 (tray every 4:30). The tray ticks
  ride along because they are the cycle cut by its tick count; stacking with station
  mods stays subtractive like everywhere else in the app (uncalibrated against play —
  if the game ever disagrees, right-click → **Set remaining…** re-syncs).
- **Looty Bay, tax, wipe**: no speedups exist — the city clock config has no
  modifier fields, and the raid is the server's lifecycle. The settlement buildings
  on the Global Map are mostly not timers: Reservoir = +50% chance of an extra
  harvest (yield, not time — which is why grow rows have no settlement mod), Black
  Market = better repack pay, Arms/Gear Factories = vendor discounts, Bunker =
  defense, Checkpoint = layout. The Laboratory's 20% cooking bonus is the one
  exception, handled above.

**Custom timers:** right-click anywhere → **Add Custom timer** for anything else, then
right-click the row → **Minutes** to set its length. Every row's right-click menu has
the same Minutes picker, **Other…** for any value the list doesn't hold (52.8 for a
boosted grow table, 10080 for a week), and the INI takes odd values like 17.5 too.

**Re-syncing with the game:** the game keeps its station timers even when this app is
closed. If a row's countdown drifts from reality, right-click the running row →
**Set remaining…** and type what the game really has left — `10:01`, plain minutes
(`90`), `1:23:45`, or `6d 23h`.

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

- **Click an idle row** — starts it.
- **READY row (alarm going)** — the first click **silences** it: the chime/voice
  stops repeating but the row stays READY so you remember to collect. The next
  click stops it, and the one after starts it again — silence → stop → start.
- **Running row** — a stray single click does nothing (the status line tells you);
  **double-click** restarts.
- **Meth cook rows** — a tray pops each quarter of the run, and the row shows it
  between the name and the countdown: `(1x tray ready)` at 45 min left, `(2x)` at
  30, `(3x)` at 15 — the fourth tray is the cook finishing (the READY chime).
- **Right-click a row** — Start/Restart · Stop · **Mods** (tick the speedup items
  installed on that station — the row's time follows, applied at the *next* start,
  never mid-cycle) · Reactor tier (meth) · Minutes · **Duplicate** (a copy of the
  row with the same mods and minutes — a second freezer with everything already
  ticked; the copy starts idle under the original) · Remove.
- **Right-click elsewhere** — Add Workbench / Add Contrabench / Add Grow table ·
  **Add more** (Freezer, Meth cook, Crate open, Safe open, Looty Bay, Tax batch,
  Wipe raid, Reagent counter, Grow table tracker) · Add Custom timer · Reset all · Always on top · Voice alerts · Remind every ·
  Opacity · Edit settings · Reload · Exit.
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
upgraded_default=off     ; retired (mods replaced it); dropped on the next rewrite

[timer]
type=workbench           ; workbench | contrabench | freezer | meth | grow | crate | safe | city | tax | wipe | custom
name=Workbench
minutes=30               ; base minutes, before any mods
mods=locksmith           ; speedup items installed on this station:
                         ;   locksmith/saw/plasma (workbench, crate, safe rows)
                         ;   printer15 or printer25 (contrabench - one slot)
                         ;   evaporator/refrigerant (freezer), fan/pump/uv (grow)
                         ; stacking is subtractive: time x (1 - sum of bonuses)
```

Keep your own notes in `[settings]` — the app rewrites the `[timer]` blocks when you
add or remove rows. Timers survive closing the app or the PC (`RRTimers.state`, beside
the INI); a finished timer older than 6 hours is not resurrected as READY.

**Server wipe (the true anchor):** a hand-clicked wipe row counts 7 days from your
click. Right-click the box → **Server wipe…**, pick your region, server type and
4-digit server ID, and Fetch — the app reads your server's actual open time from
metaforge.app's public server list and aims the wipe row at the real raid moment
(open + 7 days). It remembers your server; one Fetch per server hop is all it
takes. This is the app's only network call — see below.

## What it doesn't do

- **One** outbound call exists: the Server wipe… dialog GETs
  `metaforge.app/api/rob-run/servers` when you press Fetch — the region and type
  you picked are the whole request. No other network, no telemetry, nothing
  tracked or sent.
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
