# STS Tuner

One-click Windows tweaks for competitive gaming: high FPS at low settings,
with automatic backups before every change. Black-and-white animated GUI,
English / German / Russian interface.

## Features

- **Setup wizard** — auto-detect your CPU/GPU/RAM/monitor, or pick from
  sorted lists (AMD → Intel for CPUs, AMD → NVIDIA → Intel Arc for GPUs,
  monitors up to 4K 240Hz, PSUs by quality tier + wattage)
- **PSU safety mode** — estimates your gaming load; on weak/unknown PSUs it
  locks Extreme options and steers you to undervolting + FPS caps instead
- **Tweaks** — Ultimate Performance plan, HAGS, Game Mode + Game DVR off,
  MMCSS game priority, latency pack (timer resolution, Win32PrioritySeparation,
  keyboard repeat), visual effects, raw mouse input, services trim,
  privacy/bloat trim, Widgets/Game Bar/background apps/Fast Startup,
  startup-app disabling — plus optional fullscreen-optimizations, Nagle,
  Search indexing and MPO fix
- **Double confirmation** — Apply asks twice, and only applies after the
  backup was created successfully
- **Progress bar** with step text, percent and estimated time remaining
- **Backups & Restore** — Windows restore point + full settings snapshot
  (registry `.reg` exports, services, power plan) before every change;
  untouched **Original Baseline** from first launch; one-click restore;
  Emergency Undo export that works even if the app won't open
- **AMD + NVIDIA guides** — global driver settings, G-SYNC/FreeSync setup,
  safe undervolt (AMD) / voltage curve (NVIDIA), BIOS checklist
- **Game plan for 32 titles** — sorted by category, each with a competitive
  low-settings preset, FPS cap computed from your Hz/PSU, and a 160+ FPS
  likelihood badge based on your GPU tier

## Requirements

- Windows 10/11 64-bit
- Administrator rights (the app asks via UAC)
- One reboot after applying (HAGS)

## Build

Requires the .NET 8 SDK:

```powershell
dotnet publish FPS160Tuner.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## Safety notes

- The release `.exe` is **unsigned**: Windows SmartScreen will warn on first
  run ("More info → Run anyway"). A tool that edits registry/services and
  requests admin rights can also trigger antivirus false positives —
  the full source is here for transparency.
- Every Apply creates a restore point + settings snapshot first, verifies
  every value afterwards, and offers rollback on failure.
- Settings snapshots are not full-disk images; the Windows restore point
  covers deeper system changes.

## License

MIT (see `LICENSE`). Fonts Orbitron/Rajdhani under SIL OFL 1.1
(see `Fonts/LICENSE-OFL.txt`).
