[Русский](README.md) | English

# DerrtyOptimizer v3.0

[![CI](https://github.com/derrty1337/DerrtyOptimizer/actions/workflows/ci.yml/badge.svg)](https://github.com/derrty1337/DerrtyOptimizer/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/derrty1337/DerrtyOptimizer)](https://github.com/derrty1337/DerrtyOptimizer/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20.NET%204.8-0078D6.svg)

A console utility for configuring, diagnosing, and benchmarking Windows 10/11 (x64). Written in plain **C# 5 (.NET Framework 4.8)** with zero third-party dependencies, no installer, no background services, and no telemetry — compiled into a single standalone `Optimizer.exe` using the built-in Windows compiler `csc.exe`.

> **UI Language Note:** the interactive TUI inside `Optimizer.exe`, prompts, exported reports, and session logs are **in Russian only**.
>
> **Project Status:** **v3.0 is the final release**. The project is in maintenance mode (critical bug fixes only; no new features planned).

---

## Table of Contents

- [System Requirements](#system-requirements)
- [Feature and Menu Map](#feature-and-menu-map)
  - [START HUB](#start-hub)
  - [Main Menu (1–10)](#main-menu)
  - [Benchmark Hub (1–5)](#benchmark-hub)
- [Data Paths and Files](#data-paths-and-files)
- [Security and Reliability](#security-and-reliability)
- [Quick Start](#quick-start)
- [Building from Source](#building-from-source)
- [Controls and Hotkeys](#controls-and-hotkeys)
- [Antivirus False-Positive Notice](#antivirus-false-positive-notice)
- [Releases and License](#releases-and-license)

---

## System Requirements

- **OS:** Windows 10 or Windows 11, **64-bit (x64)**. Running a 32-bit build under WOW64 on 64-bit Windows is explicitly blocked at startup.
- **Privileges:** **Administrator** rights (embedded UAC manifest [`src/app.manifest`](src/app.manifest) with `requireAdministrator` plus a runtime elevation check).
- **Runtime:** built-in **.NET Framework 4.8** (included in Windows 10 1903+ and Windows 11; no extra downloads required).
- **Console Window:** automatically targets **94×34** (in Windows Terminal, preserves larger window dimensions) with a scrollback buffer height of at least 300 rows. The UI frame is **84 columns** wide and renders cleanly starting at 84 columns (drop shadows appear at width ≥ 87 columns). Supports 24-bit TrueColor ANSI with automatic fallback to standard console colors when Virtual Terminal processing is unavailable.

---

## Feature and Menu Map

### START HUB

On startup, the tool detects the hardware form factor (via WMI: chassis type, `PCSystemType`, and battery presence while ignoring UPS units) and checks **Modern Standby (S0ix)** support directly via `powrprof.dll!CallNtPowerInformation` (falling back to `powercfg /a`), highlighting the recommended profile. The live HUD header shows a short hardware summary, RAM usage bar, clock, and `S0ix` badge.

- **`[1]` DESKTOP** — desktop PC profile. If a laptop is detected, displays a warning and asks for confirmation before lifting laptop protections (USB selective suspend, PCIe ASPM, Fast Startup).
- **`[2]` LAPTOP** — laptop profile protecting Modern Standby (`S0ix`) and DC battery settings. USB suspend, PCIe ASPM, and DC power settings remain untouched; instead, CPU Turbo Boost controls are unhidden for use in section `[9]`.
- **`[3]` BENCHMARK HUB** — built-in network, CPU, RAM, disk, and GPU sensor tools that make **no OS changes**.
- **`[0]` Exit** — clean shutdown that closes the session log and restores original console modes.

---

### Main Menu

#### `[1]` OS Optimization (2 Profiles)
Audits system settings, displays a score bar and exact planned changes, verifies/creates a protected backup before applying tweaks, then re-audits and prints an operation summary (`Succeeded / Skipped / Errors`) along with any failed steps. Windows system services are never disabled and HAGS is not forced.

- **Baseline** (5 checks):
  - AC hard disk turn-off timeout → Never (`0`);
  - disable Xbox GameDVR background capture (`GameDVR_Enabled=0`, `AppCaptureEnabled=0`);
  - disable Windows transparency effects (`EnableTransparency=0`, applied immediately via `ImmersiveColorSet`);
  - disable Windows ads and suggestions (`ContentDeliveryManager`);
  - disable Advertising ID and tailored diagnostic experiences.
  - After Baseline completes, runs a quick Temp dry-run scan and offers to clean old files if any are found.
- **Pro Gaming**:
  - checks extra diagnostics: third-party `bcdedit` timer flags (`useplatformclock`, `disabledynamictick`, `useplatformtick`, `tscsyncpolicy`) and active Core Isolation (`VBS/HVCI`, informational only);
  - enables native Windows Game Mode (`AutoGameModeEnabled=1`), disables GameDVR, transparency, Windows ads/suggestions/Advertising ID, and sets AC disk turn-off timeout to Never;
  - **on Desktop without S0ix**: disables USB selective suspend (`AC`), PCIe Link State Power Management / ASPM (`AC`), and Fast Startup (`HiberbootEnabled=0`);
  - **on Laptop** (or systems with **S0ix**): skips USB suspend and PCIe ASPM; in Laptop mode leaves Fast Startup untouched and unhides the CPU Turbo Boost power setting (via `PowerWriteSettingAttributes` with `POWER_ATTRIBUTE_SHOW_AOAC`) so it can be tuned in `[9]`.

#### `[2]` Disks, Free Space & Color SMART
- Displays free and total space for fixed logical drives (warns below `15%` free).
- Displays NTFS TRIM status (`NtfsDisableDeleteNotify`).
- Renders a color-coded SMART table via PowerShell (`Get-PhysicalDisk` and `Get-StorageReliabilityCounter`): `ID`, model, media type, health status (`Healthy` / `Warning` / critical), temperature (`≥ 55 °C` warning, `≥ 65 °C` critical), wear (`≥ 70%` / `≥ 90%`), power-on hours, and uncorrected Read/Write errors (`> 0` critical). Missing sensors shown as `-` are treated as unsupported by the controller rather than failures.

#### `[3]` System Info & `.txt` Report Export
- Displays Windows version/build, CPU (cores/threads, base clock), motherboard, GPUs with driver version and display mode (tips if `≤ 60 Hz`), RAM, uptime (tips if `≥ 3 days`), battery status (if present), plus read-only HAGS and `S0ix` status.
- **`[1]` Export full `.txt` report** — writes `DERRTY_PC_Report_YYYY-MM-DD_HH-mm-ss.txt` to the Desktop (or the executable directory if Desktop is unavailable). Covers 10 sections: OS & pending-reboot flags, hardware (CPU, board, BIOS, RAM DIMMs, GPU), storage/SMART/TRIM/PageFile, Baseline & Pro Gaming audit results, `bcdedit /enum {current}`, read-only graphics/mouse registry snapshot, power plan & Turbo Boost status, PCI MSI/DevicePriority overview, network adapters / `netsh int tcp show global` / VBS / Defender / selected services status, `Run` startup keys, and Top-15 processes by RAM.

#### `[4]` System File Integrity (`DISM` / `SFC`)
After confirmation, interactively runs:
1. `DISM /Online /Cleanup-Image /RestoreHealth`
2. `sfc /scannow`

`Ctrl+C` is blocked during execution to avoid interrupted repairs, and both exit codes are recorded in the session log.

#### `[5]` Temporary Files Cleaner
- Strictly limited to **`%LOCALAPPDATA%\Temp`** and **`%WINDIR%\Temp`** (does not touch browser caches, shader caches, Prefetch, or any third-party folders).
- Deletes only files **older than 24 hours** according to both `CreationTimeUtc` and `LastWriteTimeUtc`, then removes empty subdirectories.
- Always runs a **dry-run preview** before asking for confirmation, reporting candidate count, total size, and skipped counters (fresh `≤ 24h`, `ReparsePoint`, in-use files, access errors).
- **`ReparsePoint` / Junction protection:** validates the root path and every traversed directory and file (max recursion depth 64), refusing to follow or delete symlinks and junctions.

#### `[6]` Network, Ping, DNS & NIC/TCP Tuning
Targets only active physical Ethernet and Wi-Fi adapters (`OperationalStatus.Up`); automatically filters out virtual, VPN, loopback, tunnel, Hyper-V, VMware, VirtualBox, WireGuard, Tailscale, ZeroTier, TAP/TUN, Bluetooth, WAN Miniport, and Npcap interfaces.

- **`[1]` Ping diagnostics** — sends 8 ICMP packets to `1.1.1.1` (`Min / Avg / Max`, jitter, loss) and offers a DNS cache flush afterward.
- **`[2]` Quick DNS flush** — runs `ipconfig /flushdns`.
- **`[3]` NIC Advanced + TCP Nagle tuning** (backed up before changes; the adapter is not forcefully reset mid-session so active connections are not dropped):
  - **Group A (NIC power saving preset):** verifies that each parameter actually exists under driver `Ndi\params` and supports `"0"` in its `enum` before disabling `*EEE`, `EEELinkAdvertisement`, `AdvancedEEE`, `EnableGreenEthernet`, `GigaLite`, `PowerSavingMode`.
  - **Group B (`*InterruptModeration`):** toggles `"0"` / `"1"` when supported by the driver (warns against disabling on Wi-Fi).
  - **TCP Nagle:** toggles `TcpAckFrequency=1` and `TCPNoDelay=1` (`REG_DWORD`) under the adapter's `Tcpip\Parameters\Interfaces\{GUID}` key or restores original/default state.
  - When multiple active physical NICs exist, **`[4]`** switches the selected adapter.

#### `[7]` Startup Manager & Game Watchdog (`[W]`)
- **Top-10 processes by RAM** (`WorkingSet64`) in a two-column summary card.
- **Startup Manager (`StartupApproved`):** enumerates `HKCU\...\Run`, `HKLM\...\Run`, `WOW6432Node\...\Run`, and user/common Startup folders. Enables/disables items strictly via native `StartupApproved` binary keys (stays in sync with Windows Task Manager without deleting `Run` entries or shortcuts). Supports batch toggling (`2, 5`), pre-change backup, operation summary, and extra confirmation prompts for entries tagged `[СИСТЕМА]` (security, audio, GPU, touchpad).
- **`[W]` Game Watchdog & FSO:**
  - Stores the game `.exe` list and `#AFFINITY_SKIP_CORE0` toggle in ACL-protected `%ProgramData%\DerrtyOptimizer\games.txt` (critical Windows system processes are blocked from being added).
  - **`[1]` Live Watchdog mode:** runs **only while this screen is open** (polls every 2 seconds; no background services). Sets listed game processes to `High` priority (never `RealTime`), optionally excludes Physical Core 0 (`C1..Cn`, available on CPUs with `≥ 4` physical cores and `≤ 64` logical threads), and marks anti-cheat-protected processes cleanly without errors. Exit with `Esc`, `Q`, or Cyrillic `Й`.
  - **`[2]` / `[3]` / `[4]`** — add games (manually or from running processes), remove games, toggle Core 0 avoidance.
  - **`[5]` Per-game FSO (`DisableFullscreenOptimizations`):** adds or removes `DISABLEDXMAXIMIZEDWINDOWEDMODE` in `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` while preserving any other compatibility tokens and backing up the prior value (works on running listed games or any custom `.exe` path via `[P]`).

#### `[8]` Interrupt Mode (`MSI Mode`), Priority & CPU Affinity
Lists active PCI devices (`PCI\VEN_*`) across **GPU**, **Network**, **USB**, **NVMe / SATA / Storage**, and **Audio**, along with detected physical/logical CPU topology (`GetLogicalProcessorInformation`, SMT/Hybrid layout, Core 0 thread indices).

- **Toggle MSI (`MSISupported`):** enter an index or comma/space-separated list (`1, 3`) with batch summary; disabling MSI on critical controllers (`NVMe`, `SATA`, `USB xHCI`) requires explicit confirmation.
- **Interrupt priority (`p N`, also Cyrillic `п`/`з`):** sets `DevicePriority` (`0` Default / `1` Low / `2` Normal / `3` High).
- **CPU Affinity (`a N`, also Cyrillic `а`/`ф`):** writes `DevicePolicy=4` and a binary `AssignmentSetOverride` mask targeting the primary thread of a chosen physical core, or `[0]` to reset to Auto (auto-topology supports up to 64 logical threads; pinning storage controllers or choosing Core 0 requires confirmation).
- Every change first writes a typed backup of original `MSISupported`, `DevicePriority`, `DevicePolicy`, and `AssignmentSetOverride`. Changes take effect after a reboot.

#### `[9]` Power, CPU Turbo Boost, Timer & Standby List
Displays the active power scheme, AC power settings summary, current Turbo Boost state, NT system timer resolution (`NtQueryTimerResolution`: current, min, max), and current Standby List size in MB.

- **`[1]`–`[3]` CPU Turbo Boost (AC):** unhides the setting via `powrprof.dll` and writes the chosen AC mode after backup — **Aggressive** (`2`), **Enabled / Moderate** (`1`), or **Disabled** (`0`, useful for thermal control on hot laptops).
- **`[4]` OS Timer & Scheduler Jitter Test:** read-only diagnostic (makes no OS/registry changes). Queries `NtQueryTimerResolution` and runs 150 samples of `Thread.Sleep(1)` timed via `Stopwatch.GetTimestamp()`, reporting `Avg`, `P95`, `Max`, jitter (standard deviation), and a stability verdict.
- **`[5]` Standby List Purge:** temporarily enables `SeProfileSingleProcessPrivilege` (reverted immediately in `finally`) and invokes `ntdll.dll!NtSetSystemInformation` (`MemoryPurgeStandbyList`), showing Standby cache size before and after. Does not alter registry or running applications.

#### `[10]` Backup, Rollback, Restore Point & ACL Repair
- **`[1]` Roll back optimizer settings:** validates path/ACL security and the SHA-256 checksum of `derrty_backup.txt`, then restores original power, registry (including NIC/TCP, `StartupApproved`, FSO), and PCI MSI/Priority/Affinity values after confirmation (absent PCI devices are safely skipped), displaying an operation summary (`Succeeded / Skipped / Errors`).
- **`[2]` Create Windows System Restore Point:** enables System Protection on the OS drive if disabled and runs `Enable-ComputerRestore` + `Checkpoint-Computer` (gracefully handling Windows' 24-hour restore point cooldown).
- **`[3]` Repair ACL:** dynamically appears if the backup directory or file fails ACL verification while still owned by `Administrators`/`SYSTEM` and free of `ReparsePoint`. Resets DACLs on the folder, `derrty_backup.txt`, and `games.txt` strictly to `Administrators` and `SYSTEM`.

---

### Benchmark Hub

All five Benchmark Hub modules are read-only with respect to OS configuration and support clean cancellation via **`Ctrl+C`**:

1. **`[1]` Internet Speed:** 6 pings to `1.1.1.1` (Avg / Min / jitter / loss) + 4-stream HTTPS download test for 8 seconds (excluding the first 1 second of TCP ramp-up, capped at 400 MB) with automatic server fallback (`Selectel (RU)` → `Cloudflare CDN` → `OVH Europe`).
2. **`[2]` CPU Benchmark:** 400 ms JIT/clock warmup followed by Single-Core (2 s) and Multi-Core across all logical threads (2 s), outputting internal DERRTY Bench scores and multi-thread scaling ratio (`xN.NN`) for before/after comparisons.
3. **`[3]` RAM Benchmark:** requires at least 768 MB free RAM; allocates 128 MB buffers (exceeding L3 cache) for multi-threaded `Write`, `Read`, and STREAM `Copy` throughput (GB/s) plus a pointer-chasing latency estimate (~ns in `.NET`) and WMI DIMM configuration hints.
4. **`[4]` Disk / SSD Benchmark:** verifies ≥ 1 GB free space on the OS drive, creates a temporary 256 MB file (`FileOptions.WriteThrough | DeleteOnClose`) in the user Temp folder for sequential write, then performs unbuffered sequential read via Win32 `CreateFile`/`ReadFile` with `FILE_FLAG_NO_BUFFERING` and a `VirtualAlloc`-aligned buffer (falling back to cached sequential read if `NoBuffering` is unsupported).
5. **`[5]` GPU Monitor:** lists PCI display adapters, driver versions, and display modes via WMI. When `nvidia-smi.exe` is available, captures 5 live sensor snapshots at 1-second intervals (temperature, utilization, VRAM used/total, core/memory clocks, power draw, fan speed). AMD/Intel sensors and 3D shader stress testing require dedicated tools (e.g., HWiNFO64 / Unigine Superposition).

---

## Data Paths and Files

All persistent data lives under `%ProgramData%\DerrtyOptimizer\`:

| Path | Purpose |
| --- | --- |
| `%ProgramData%\DerrtyOptimizer\derrty_backup.txt` | Unified backup of original power, registry, and PCI MSI/Priority/Affinity values with SHA-256 checksum. |
| `%ProgramData%\DerrtyOptimizer\games.txt` | Game `.exe` list and `#AFFINITY_SKIP_CORE0` setting for Game Watchdog. |
| `%ProgramData%\DerrtyOptimizer\logs\session_YYYYMMDD_HHmmss.log` | Session logs (UTF-8 without BOM), automatically rotated to keep the latest 10 files. |

Full diagnostic reports exported from `[3]` (`DERRTY_PC_Report_*.txt`) are written to the user's Desktop (or the application directory if Desktop is unavailable).

---

## Security and Reliability

- **SHA-256 & strict ACL enforcement:** `%ProgramData%\DerrtyOptimizer\`, its `logs\` subfolder, `derrty_backup.txt`, `games.txt`, and `session_*.log` are locked down to `Administrators` and `SYSTEM` FullControl with ACL inheritance disabled. Before reading or writing, the tool verifies privileged ownership (`BuiltinAdministratorsSid` / `LocalSystemSid`), rejects non-admin write ACEs, and blocks any `ReparsePoint` in the path. Backups are additionally verified by entry count and **SHA-256** hash.
- **Atomic file writes:** `derrty_backup.txt` and `games.txt` are written to a random temp file (`FileMode.CreateNew`), flushed to disk (`Flush(true)`), secured with admin-only ACLs, and swapped in via `File.Replace` / `File.Move`.
- **Whitelists & backward backup compatibility:** backup and rollback strictly enforce allowlists for power GUIDs, fixed managed registry keys, verified physical NIC class indices, `Tcpip` interface GUIDs, `StartupApproved` keys, validated `.exe` paths under `AppCompatFlags\Layers`, and validated `PCI\*` instance IDs. `HKCU` entries include the user SID (`HKCU:<SID>`). Backups from **0.7v–2.1v** (with mandatory SHA-256) remain compatible with **v3.0**, and legacy 4-field `PWR` and `MSI` records are upgraded seamlessly during merge.
- **Critical-section `Ctrl+C` guard (`CriticalWorkRunning`):** blocks `Ctrl+C` termination while saving backups/configs, applying optimization profiles, modifying registry/power/NIC/Startup/FSO/MSI state, performing rollback, or running `DISM`/`SFC`.
- **Hardened single-instance mutex (`MutexSecurity`):** uses `Global\DerrtyOptimizer_SingleInstance_v3` with ACL restricted to `Administrators` and `SYSTEM`, preventing duplicate instances and unprivileged mutex squatting.
- **WOW64 architecture check:** blocks running a 32-bit process on 64-bit Windows to prevent registry and system-path redirection issues.
- **Log rotation & graceful degradation:** `SessionLog` keeps the latest 10 `session_*.log` files (skipping `ReparsePoint` files during cleanup) and maintains an in-memory buffer of up to 256 entries. If the log directory fails ACL checks or encounters disk errors, disk logging degrades gracefully without crashing or blocking the tool.
- **Embedded icon, manifest & zero telemetry:** compiled with [`src/app.ico`](src/app.ico) and [`src/app.manifest`](src/app.manifest); contains no telemetry, no background daemons, and no network traffic outside explicit user-triggered actions (ping `1.1.1.1`, `DISM`, Benchmark `[1]`).

---

## Quick Start

1. Open the **[Latest Release](https://github.com/derrty1337/DerrtyOptimizer/releases/latest)** page and download both `Optimizer.exe` and **`SHA256SUMS.txt`**.
2. Verify the SHA-256 checksum in PowerShell before running:
   ```powershell
   Get-FileHash .\Optimizer.exe -Algorithm SHA256
   Get-Content .\SHA256SUMS.txt
   ```
   *(Because `.NET Framework 4.8`'s `csc.exe` produces non-deterministic binaries, exact checksums and binary sizes are not hardcoded in this README — authoritative hashes are generated automatically per release in `SHA256SUMS.txt` by [`.github/workflows/release.yml`](.github/workflows/release.yml).)*
3. Run `Optimizer.exe` — Windows will prompt for Administrator privileges via UAC.

---

## Building from Source

No Visual Studio or external SDK is required — only the built-in Windows .NET Framework 4.8:

```bat
git clone https://github.com/derrty1337/DerrtyOptimizer.git
cd DerrtyOptimizer
build.bat
```

[`build.bat`](build.bat) invokes `%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (C# 5) with:

- `/target:exe` `/platform:x64` `/optimize+` `/debug-` `/warnaserror` `/codepage:65001`
- `/win32manifest:src\app.manifest` `/win32icon:src\app.ico` `/r:System.Management.dll`
- Compiles all 8 source files in `src\*.cs` (`Program.cs`, `UiCore.cs`, `Tweaks.cs`, `Backup.cs`, `Diagnostics.cs`, `Benchmarks.cs`, `NativeApi.cs`, `SessionLog.cs`) into `Optimizer.exe`.
- Setting `CI=1` disables the trailing `pause`.

Automated encoding checks (`UTF-8 without BOM`, `CRLF` for `src/*.cs`) and CI builds run in [`.github/workflows/ci.yml`](.github/workflows/ci.yml); tagged release verification (checking version synchronization across the git tag, `APP_VERSION`, `AssemblyVersion`, `AssemblyFileVersion`, and `src/app.manifest`) and `SHA256SUMS.txt` generation run in [`.github/workflows/release.yml`](.github/workflows/release.yml).

---

## Controls and Hotkeys

- **Main screens (START HUB, Main Menu `[1]`–`[10]`, Benchmark Hub):** navigate with arrow keys (`↑`/`↓`, plus `←`/`→` on START HUB) + `Enter`, or type digits (`Backspace` edits) + `Enter`.
- **Back & redraw:** `0` or `Esc` returns to the previous screen (on START HUB, `Esc` is ignored to prevent accidental exit; use `0` to exit). Pressing empty `Enter` in submenus cleanly redraws the screen without error.
- **Batch selection & EN/RU layout-independent commands:**
  - Startup `[7]` and MSI `[8]` accept multiple item numbers separated by spaces, commas, or semicolons (e.g., `1, 3`);
  - Letter shortcuts work across both Latin and Cyrillic keyboard layouts: `W`/`Ц` (Watchdog in `[7]`), `Q`/`Й`/`Esc` (exit Watchdog Live), `P`/`П`/`З` (manual `.exe` path in FSO), `p`/`п`/`з N` (priority in `[8]`), `a`/`а`/`ф N` (affinity in `[8]`).
- **Confirmation prompts (`PromptConfirm`):** toggle `[ Да ]` / `[ Нет ]` with `←`/`→` or `Tab` + `Enter`, or use direct keys `1` / `Y` / `Д` / `L` (Yes) and `0` / `Esc` / `N` / `Т` (No). Pressing Cyrillic **`Н`** (same physical key as English `Y`) safely cancels (`No`) with a short hint instead of confirming accidentally. Dangerous operations always default to `[ Нет ]`.
- **`Ctrl+C`:** gracefully aborts active benchmarks in Benchmark Hub (cleaning up buffers and temporary files); ignored during critical write, rollback, and `DISM`/`SFC` operations (`CriticalWorkRunning`).
- **Console `QuickEdit` mode:** disabled while running so accidental mouse clicks do not freeze console output; original console modes and output encoding are restored on exit.

---

## Antivirus False-Positive Notice

`Optimizer.exe` is distributed **without a commercial Authenticode code-signing certificate** (EV/OV) and relies on low-level Win32/NT APIs via P/Invoke (`NtSetSystemInformation`, `NtQueryTimerResolution`, `AdjustTokenPrivileges`, `powrprof.dll`, `kernel32.dll`) as well as `HKLM`/`HKCU` registry edits. Some heuristic and ML antivirus engines may flag unsigned x64 utilities with this behavior as false positives.

To verify what you run:
1. Check the SHA-256 hash of `Optimizer.exe` against `SHA256SUMS.txt` on the [Latest Release](https://github.com/derrty1337/DerrtyOptimizer/releases/latest) page.
2. Or inspect all 8 C# source files in `src/` and compile `Optimizer.exe` yourself using [`build.bat`](build.bat).

---

## Releases and License

- **Releases & Changelog:** [GitHub Releases](https://github.com/derrty1337/DerrtyOptimizer/releases) ([latest release](https://github.com/derrty1337/DerrtyOptimizer/releases/latest)).
- **Maintenance status:** **v3.0** is the final version; the repository is in maintenance mode (critical bug fixes only).
- **License:** [MIT License](LICENSE). Use at your own risk.
