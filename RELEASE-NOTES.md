## STS Tuner 1.1.0

Update release — adds the System page with live monitoring and upgrade tips.

### ✨ New in 1.1.0
- **📊 System page** — live CPU/GPU temperatures (incl. GPU hotspot), load, clocks, VRAM usage, power draw and RAM load (LibreHardwareMonitor), refreshed every second; app render FPS counter; how-to-see-FPS-in-game card (AMD Ctrl+Shift+O, NVIDIA Alt+R, Steam overlay). Sensors a platform can't provide show "—" instead of fake values.
- **🔼 Upgrade tips** — verdict (Ready / OK with caveats / Upgrade soon) plus prioritized hints computed from your selected hardware: PSU first on weak units, GPU/CPU/monitor/RAM bottlenecks for older hardware, with concrete upgrade classes (e.g. 7800X3D/9800X3D, RX 7800 XT / RTX 5070, 750W Gold ATX 3.0).
- Language buttons (EN/DE/RU) moved to a bigger utility strip at the top-left; nav reordered to Setup → Tweaks → Games → System → AMD Guide → NVIDIA Guide → Backups, with a subtle glow on hover.

### ⬇️ Install
Download `STS Tuner.exe` below and run as Administrator (unsigned → SmartScreen "More info → Run anyway"). Windows 10/11 64-bit, one reboot after applying tweaks.

### 🛡️ Safety
Unchanged: restore point + settings snapshot before every Apply, double confirmation, verify-after-apply with rollback, Original Baseline one-click undo.
