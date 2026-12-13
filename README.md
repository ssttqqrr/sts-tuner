<div align="center">

<img src="Assets/logo-256.png" width="110" alt="STS Tuner logo">

# STS Tuner

**One-click Windows tweaks for competitive gaming — high FPS at low settings, with automatic backups before every change.**

![Windows](https://img.shields.io/badge/Windows-10%2F11-555555?style=flat-square&logo=windows)
![Version](https://img.shields.io/badge/Version-1.0.0-2b7bbb?style=flat-square)
![.NET](https://img.shields.io/badge/.NET-8-512bd4?style=flat-square&logo=dotnet)
![License](https://img.shields.io/badge/License-MIT-success?style=flat-square)
![Languages](https://img.shields.io/badge/Languages-EN%20%7C%20DE%20%7C%20RU-e50914?style=flat-square)

Black-and-white animated GUI · PSU safety mode · AMD + NVIDIA guides · 32 game presets · English / German / Russian

</div>

<p align="center">
  <img src="docs/demo.gif" width="900" alt="STS Tuner demo — tour through Setup, Tweaks, Games, System, AMD Guide, Backups and language switching">
</p>

---

## 📸 Screenshots

<p align="center">
  <img src="docs/screenshots/setup.png" width="900" alt="Setup profile with auto-detect">
</p>
<p align="center"><em>Setup — auto-detect your PC, pick hardware/PSU/games once; everything else adapts.</em></p>

<p align="center">
  <img src="docs/screenshots/tweaks.png" width="900" alt="Tweaks page with switches and presets">
</p>
<p align="center"><em>Tweaks — presets (Safe / Balanced / Extreme) plus every switch explained.</em></p>

<p align="center">
  <img src="docs/screenshots/games.png" width="900" alt="Per-game plan with FPS caps">
</p>
<p align="center"><em>Your game plan — computed from your GPU tier, monitor Hz and PSU profile.</em></p>

<p align="center">
  <img src="docs/screenshots/nvidia.png" width="900" alt="NVIDIA guide page">
</p>
<p align="center"><em>Driver guides for both AMD and NVIDIA, including the safe undervolt/voltage curve.</em></p>

<p align="center">
  <img src="docs/screenshots/system.png" width="900" alt="System monitor with live sensors and upgrade tips">
</p>
<p align="center"><em>System — live temps/load/clocks plus upgrade tips computed from your selected hardware.</em></p>

---

## 🚀 Quick start (2 minutes)

> 🔒 **This is a private repository.** You need to be signed in to GitHub with access to this repo to download releases.

1. **Download** from the [latest release](releases/latest) (right side of this page → Releases): either **`STS-Tuner-Setup-*.exe`** (recommended installer: wizard in EN/DE/RU, Start Menu + optional Desktop shortcut, proper uninstall entry) or the portable **`STS Tuner.exe`** (same app, no installation — run from anywhere).
2. **Run it** and accept the Windows UAC prompt (the app needs Administrator rights for registry/power/service changes). The installer itself also asks for admin to install into `Program Files`.
3. **SmartScreen warning?** The exe is unsigned, so Windows may show *"Windows protected your PC"* → click **More info → Run anyway**. This is expected for unsigned tools.
4. Click **Detect my PC**, confirm your **PSU** (wattage + quality) — the app can't detect it.
5. Pick your **games**, then go to **Tweaks** and click **Apply Tweaks**.
6. **Accept twice:** first confirmation creates the backup, second one really applies. A progress bar shows each step with percent and estimated time left.
7. **Reboot once** when asked (activates HAGS), then launch your game.

That's it. Everything can be undone in one click from the **Backups** page.

**Uninstall:** If you used the installer, uninstall via *Windows Settings → Apps → STS Tuner* (removes the app and shortcuts; your backups/settings in `C:\ProgramData\STS Tuner` are kept so a reinstall can restore them — delete that folder manually if you want them gone too). The portable exe needs no uninstall — just delete the file.

---

## ✨ Features

| Area | What you get |
|---|---|
| **Setup wizard** | Auto-detect CPU/GPU/RAM/monitor; sorted dropdowns — CPUs: AMD → Intel Core → Ultra (64 chips), GPUs: AMD → NVIDIA → Intel Arc (62 cards, Ti and non-Ti separate), monitors up to **4K 240Hz**, PSUs grouped by quality tier |
| **PSU Safety Mode** | Estimates gaming wattage for your CPU+GPU combo; on weak/unknown PSUs it locks Extreme options and steers you to undervolting + FPS caps instead of power-limit increases |
| **Tweaks (13 groups)** | Ultimate Performance plan · HAGS · Game Mode + Game DVR off · MMCSS game priority · Latency pack (timer resolution, `Win32PrioritySeparation 0x26`, fast key-repeat) · Visual effects → Best performance · Raw mouse input · Services trim · Privacy/bloat trim · Widgets/Game Bar/background apps/Fast Startup · startup-app disabling · **optional**: fullscreen optimizations, Nagle, Search indexing, MPO fix |
| **Double confirmation** | Backup first (restore point + settings snapshot), then a second explicit accept — answering No leaves your PC untouched |
| **Progress bar** | Step text (restore point → backup → apply → verify → final snapshot), live percent and ≈ seconds remaining |
| **Backups & Restore** | Automatic snapshots before every change, untouched **Original Baseline** from first launch, one-click restore per backup, **Select all + Delete selected** for easy cleanup (Baseline always protected), Emergency Undo export that works even if the app won't open |
| **AMD + NVIDIA guides** | Global driver settings, G-SYNC/FreeSync setup, safe undervolt (AMD) / voltage curve (NVIDIA), BIOS checklist, per-game Reflex/Anti-Lag rules |
| **Game plan (32 titles)** | Valorant, CS2, Fortnite, Apex, COD, Roblox, DayZ, Rob Run, GTA V Enhanced/FiveM, Rainbow Six Siege X, Marvel Rivals, Delta Force, THE FINALS, ARC Raiders, Battlefield 6, Overwatch 2, Rocket League, PUBG, League of Legends, Dota 2, Halo Infinite, Street Fighter 6, Tekken 8, EA FC 26, WoW, TFT, Minecraft, Warframe, Monster Hunter Wilds, Borderlands 4, R.E.P.O., Grow a Garden — each with a competitive low-settings preset, computed FPS cap and 160+ likelihood badge |
| **System monitor** | Live CPU/GPU temperatures (incl. hotspot), load, clocks, VRAM, power and RAM load via LibreHardwareMonitor, updated every second; in-game FPS overlay instructions for AMD/NVIDIA/Steam. Sensors a platform can't provide show “—” instead of fake values |
| **Upgrade tips** | Verdict (Ready / OK with caveats / Upgrade soon) plus prioritized, profile-aware hints — PSU first on weak units, GPU/CPU/monitor/RAM bottlenecks for older hardware, with concrete upgrade classes |
| **Languages** | 🇬🇧 English · 🇩🇪 Deutsch · 🇷🇺 Русский — big buttons top-left; game-setting names stay in the game's own wording |
| **Design** | Black & white, animated glow background, Orbitron + Rajdhani fonts, embedded STS logo icon |

---

## 🛡️ Safety first (how the backups work)

STS Tuner **never changes anything without a way back**:

1. **Original Baseline** — captured untouched on first launch, never deletable by the app. *Restore to Original* = factory state in one click.
2. **Every Apply** — Windows restore point + full settings snapshot (registry `.reg` exports, service start types, power plan, your profile) are created **first**. If the backup fails, Apply aborts.
3. **Verify pass** — after applying, every value is read back; failures are offered an automatic rollback to the just-created backup.
4. **Backups page** — timeline of all snapshots with one-click restore (each restore itself takes a safety snapshot first, so even undo is undoable).
5. **Emergency Undo** — exports a standalone script + registry pack to the Desktop; works even if the app won't open.

Snapshots live in `C:\ProgramData\STS Tuner\Backups`. They are *settings* snapshots; the Windows restore point covers deeper system changes. Neither is a full-disk image.

**PSU Safety Mode** deserves a special mention: many "max FPS" tools blindly raise GPU power limits. STS Tuner estimates your load (e.g. Ryzen 7 5700X + RX 7800 XT ≈ 423W, recommending 650W+) and, on a 550W unknown/Bronze unit, locks those options and points you to an undervolt instead — same FPS, ~30–50W less, no tripping.

---

## 🎮 How to use it (30-second tour)

1. **Setup** — Detect my PC → confirm PSU → tap your games.
2. **Tweaks** — pick **Balanced** (recommended) or fine-tune switches → **Apply Tweaks** → accept → accept again → watch the progress bar → reboot if asked.
3. **Games** — copy each game's preset into its settings; caps are computed for your Hz + PSU (e.g. 237 FPS on 240Hz for heavy titles, 300 for esports).
4. **AMD / NVIDIA Guide** — follow the checklist once (global settings, undervolt/voltage curve, G-SYNC/FreeSync).
5. **Backups** — restore any point in time, create manual snapshots, or export Emergency Undo.

**Presets:** 🛡 *Safe* = power/Game Mode/visuals/mouse/startup only · ⚡ *Balanced* = Safe + HAGS, MMCSS, services, privacy, latency pack · 🔥 *Extreme* = Balanced + SysMain/Search-indexing fully off, Nagle, global fullscreen optimizations, MPO fix (**needs a strong, known PSU — locked otherwise**).

---

## ❓ FAQ

**Installer or portable exe?**
The installer (built with Inno Setup, ~49 MB) installs to `Program Files`, adds Start Menu/Desktop shortcuts and a proper uninstall entry. The portable exe (160 MB, self-contained .NET) is the identical app with no installation. Backups/settings live in the same `C:\ProgramData\STS Tuner` folder either way.

**Windows SmartScreen / antivirus warns about the exe?**
The release exe is unsigned and requests admin rights while editing registry/services — both are classic false-positive triggers. The full source is in this repo; build it yourself (below) if you prefer.

**Why does it need Administrator?**
Registry, services and power-plan changes require elevation. You'll get a standard UAC prompt.

**Why reboot after applying?**
HAGS (hardware-accelerated GPU scheduling) only activates after a reboot. The app will ask.

**My game still shows 60 FPS in Roblox?**
Honest answer: the stock Roblox client hard-caps at 60 FPS — no Windows/AMD tweak breaks that. Third-party "unlockers" exist but are unofficial (account/security risk); the app doesn't install them.

**The Widgets toggle did nothing?**
Some Windows builds block that registry value. The app logs it and tells you the manual path (Settings → Personalization → Taskbar → Widgets).

**Something went wrong after applying?**
Backups page → **Restore to Original**. If the app won't open, run the Emergency Undo export from your Desktop. The Windows restore point named *STS Tuner* is your second safety net (Windows allows ~1/day, so a same-day second restore point may be skipped — your settings snapshots still protect you).

**Black screen / driver crash after undervolting?**
That's the undervolt, not your PSU: raise voltage one step (AMD 1100→1125 mV; NVIDIA curve +one step). Whole-PC restarts instead = PSU tripping: lower the power limit, cap FPS, and upgrade the PSU.

---

## 🔧 Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```powershell
# run directly
dotnet run --project FPS160Tuner.csproj -c Release

# publish the single-file exe (same build as the Release asset)
dotnet publish FPS160Tuner.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## 📁 Project structure

```
FPS-Tuner-App/
├─ MainWindow.xaml(.cs)   UI + tweak engine + backups + localization
├─ App.xaml               Black & white theme, fonts, glow styles
├─ Assets/STS.ico         App icon (same logo as the GUI)
├─ Fonts/                 Orbitron + Rajdhani (embedded, OFL)
└─ docs/screenshots/      README screenshots
```

## 🔒 Privacy & network

- **No accounts, analytics, telemetry, or ads.** The app does not collect or upload usage data.
- **Only network call:** the update checker. On startup (toggleable in the System page) and when you click **Check updates**, the app fetches a small public version-manifest gist via `api.github.com` (User-Agent `STS-Tuner-Updater`) and compares versions. Besides standard GitHub request metadata (IP, user agent `STS-Tuner-Updater`), nothing is sent. If you accept an update, the app downloads the matching release asset **in-app**, verifies its SHA-256 against the manifest, and restarts to install it — no browser download needed. You can turn the startup check off in the System page.
- **Hardware sensors** (System page) are read locally via the LibreHardwareMonitor driver; nothing is uploaded.
- **Stored locally only:** backups/snapshots and your settings/language live in `C:\ProgramData\STS Tuner`. Uninstalling the app (installer) keeps that folder by design so a reinstall can restore your backups — delete it manually if you want everything gone.

## 📄 License

MIT — see [`LICENSE`](LICENSE). Fonts under SIL OFL 1.1 — see [`Fonts/LICENSE-OFL.txt`](Fonts/LICENSE-OFL.txt). The published exe bundles the .NET runtime under Microsoft's license terms.
