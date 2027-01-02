# RR Timers — the player's guide

A little always-on-top box of station timers for ROB RUN. It lives on your second
monitor, you click it, it tells you when things are done. That's the whole job.

- Install: run **RRTimers-Setup.exe** (from the releases page) — no admin rights, it
  installs to its own folder and adds a desktop shortcut. Or grab the portable zip,
  unzip it anywhere and double-click **RRTimers.exe**. Uninstall = delete the folder
  and the shortcut; nothing else is left behind.
- No microphone, no hotkeys, and it never touches the game — not its process, files,
  memory or traffic. Its one network call is the server-wipe lookup below.
- Closing it (or rebooting) does not lose your timers — running rows come back
  exactly where they were when you open it again.

## The rows

Add rows from the right-click menu — as many as you run stations. Rows stay
grouped by type. Every number below is either read from the game's own data or
measured in game (details in the README's provenance notes).

| Row | Base | With mods | Notes |
|---|---|---|---|
| Workbench | 30 min | 24 → **10:30** | tick your tools in the row's Mods menu |
| Contrabench | 30 min | **25:30** / **22:30** | Label Printer grades — one slot, ticking the better one replaces the first |
| Freezer | 60 min | **45:11** / **48** / **33:11** | game data: 10 charge points × 6-min tick; one row per slot (tier 1 = 4 slots, 2 = 6, 3 = 8); both modules → 45:11; **Lab settlement +20%** → 48 (with both modules 33:11) |
| Meth cook | 60 min | **tier picker + Lab +20%** | a tray pops each tick; right-click → Reactor tier: t2 = 53 min (tray/8:50), t3 = 44:56 (tray/5:37); tick **Lab settlement +20%** in Mods if your settlement borders the Laboratory building — 60 → 48 (tray/12:00), t2 → 42:24 (tray/7:04), t3 → 35:57 (tray/4:30), the tray ticks shrink with the cycle |
| Grow table | 60 min | → **30** | tick Fan / Pump / UV — all three is the measured 30 |
| Crate open | 15 min | → **5:15** | Collection Crate at the cargo workbench; same three tools as the workbench |
| Safe open | 60 min | → **21** | safes take an hour where most cargo takes 30; same three tools |
| Looty Bay | 35 min | — | the city clock is 40 min and only warns in the last 5 — this chimes when it's time to leave |
| Tax batch | 60 min | — | community number; recalibrate to your own van |
| Wipe raid | 7 days | — | start it when the server opens; chimes at the raid |
| Reagents | counter | — | click **+1** when you stock up, right-click **−1** when you use one — at zero it says *time to pick some up* |
| Grow table card | 6 tables | — | one card: click to plant, at 6/6 one more click rolls to the next table (`Grow table 2 1/6`); right-click un-winds; 6 tables of 6 |
| Custom | your choice | — | Minutes → Other… takes any value (52.8, 10080, …) |

## The click language

One click always advances the row one step:

1. **Idle → click → running.** The row counts down, shows "ready at 3:15 AM",
   and a thin progress bar creeps along the bottom.
2. **Timer fires** — chime + a voice ("Grow table is ready") + a tray balloon,
   repeating every 2 minutes until you acknowledge. The row blinks bright READY.
3. **READY → first click → silenced.** The sound stops, the blink settles, but
   the row STAYS READY — the tray is still done and waiting for you. Go finish
   your hand.
4. **Silenced → click → stopped** (idle). **Idle → click → running.** So a full
   collect-and-restart is: silence, collect, stop, start.

A **running** row ignores a stray single click (the status line will tell you to
double-click); **double-click restarts** it. That guard is so a mis-click in a
fight never resets a cook.

**Counter rows** (Reagents, the Grow table card) don't run down — they count:
**click = +1**, **right-click = −1**. Because right-click is the minus, their menu
(Reset count, Remove) lives behind **Shift + right-click** — or a plain right-click
once the counter is at zero, when there's nothing left to subtract. Counts live in
the INI with everything else.

## Right-click menus

- **On a row**: Start/Restart · Stop · Set remaining… · **Mods** (tick the speedup
  items installed on that station — Locksmith Tools, Cargo Saw, Plasma Cutter,
  Label Printer, Evaporator, Refrigerant, Lab settlement (meth/freezer), Fan, Pump,
  UV — the row's time follows,
  applied at the next start) · Reactor tier (meth) · Minutes (a list, plus
  **Other…** for any value) · **Duplicate** (a copy with the same Mods and Minutes
  already ticked — runs 60→24 for a second tooled workbench, 48:00 for a second
  lab-settlement freezer — named e.g. Freezer 2, starts idle) · Remove.
- **Anywhere else**: Add Workbench / Contrabench / Grow table ·
  **Add more ▸** (Freezer, Meth cook, Crate open, Safe open, Looty Bay, Tax batch,
  Wipe raid, Reagent counter, Grow table tracker) · Add Custom timer · Reset all timers ·
  Always on top · Voice alerts · Remind every · Opacity · Edit settings · Server
  wipe… · Reload settings · Hide · Exit.

**Set remaining…** is the re-sync tool: the game keeps its own station timers
even when this app is closed. If a row's countdown has drifted from what the
game really shows, type the true time left — `10:01`, plain minutes (`90`),
`1:23:45`, or `6d 23h` — and the row moves to it.

**Your server's real raid — Server wipe…** — a clicked wipe row counts 7 days
from *your click*, but the raid is 7 days from when the *server opened*. Join a
server that's been up two days and the click lies by two days. Right-click →
**Server wipe…**, pick region, type (Veterans / First-timers) and your server's
4-digit ID, Fetch, then "Set wipe row" — the app reads your server's open time
from metaforge.app and anchors the row to the actual raid. One Fetch per server
hop; it remembers your server. This is the app's only network call: one GET to
metaforge.app when you press Fetch, nothing else.

## Making it yours

- **Drag** the box anywhere — the game's screen or the second monitor. It never
  steals focus from the game.
- **Opacity / Always on top** are in the right-click menu.
- **Remind every** changes the repeat: 2 min default, or once-only.
- **Edit settings** opens `RRTimers.ini` in Notepad — the `[settings]` block is
  yours to keep notes in; the `[timer]` blocks are rewritten by the app when you
  add or remove rows (odd values like `17.5` are fine in `minutes=`).
- Tray icon: left-click shows/hides the box; right-click has the same menu.
- Exclusive fullscreen hides any overlay — use borderless or windowed.

## Timer went off but the tray wasn't ready?

The game is always the truth; this box is a mirror with a loud voice. Right-click
the row → **Minutes → Other…** and set what your station actually takes
(one careful timing run is worth more than any wiki). `Set remaining…` fixes a
running row without restarting it.

## Where things live

Everything is in the folder next to the exe: `RRTimers.ini` (your rows and
settings) and `RRTimers.state` (running countdowns, written as they change).
Back up the folder, back up everything.

Unofficial fan tool, not affiliated with ROB RUN's developer — only they can say
whether overlays are allowed on their servers.
