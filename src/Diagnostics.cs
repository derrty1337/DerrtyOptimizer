using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DerrtyOptimizer
{
    class SmartDiskInfo
    {
        public string DeviceId;
        public string FriendlyName;
        public string MediaType;
        public string HealthStatus;
        public bool HasHealth;
        public bool HasTemp;
        public int Temp;
        public bool HasWear;
        public int Wear;
        public bool HasHours;
        public ulong Hours;
        public bool HasReadErr;
        public ulong ReadErr;
        public bool HasWriteErr;
        public ulong WriteErr;
    }

    partial class Program
    {
        internal static int ReadWmiPositiveInt(object raw, int maxAllowed)
        {
            if (raw == null || maxAllowed <= 0) return 0;
            try
            {
                if (raw is uint)
                {
                    uint u = (uint)raw;
                    if (u == 0u || u == uint.MaxValue || u > (uint)maxAllowed) return 0;
                    return (int)u;
                }
                if (raw is ulong)
                {
                    ulong ul = (ulong)raw;
                    if (ul == 0UL || ul == ulong.MaxValue || ul > (ulong)maxAllowed) return 0;
                    return (int)ul;
                }
                string str = raw as string;
                if (str != null)
                {
                    string s = str.Trim();
                    if (s.Length == 0 || s[0] == '-') return 0;
                    ulong parsedUl;
                    if (!ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedUl))
                        return 0;
                    if (parsedUl == 0UL || parsedUl == uint.MaxValue || parsedUl == ulong.MaxValue || parsedUl > (ulong)maxAllowed)
                        return 0;
                    return (int)parsedUl;
                }
                long v = Convert.ToInt64(raw, CultureInfo.InvariantCulture);
                if (v <= 0L || v > (long)maxAllowed) return 0;
                return (int)v;
            }
            catch
            {
                return 0;
            }
        }

        internal static long ReadWmiPositiveBytes(object raw)
        {
            if (raw == null) return 0L;
            try
            {
                if (raw is ulong)
                {
                    ulong ul = (ulong)raw;
                    if (ul == 0UL || ul == ulong.MaxValue || ul > (ulong)long.MaxValue) return 0L;
                    return (long)ul;
                }
                if (raw is uint)
                {
                    uint u = (uint)raw;
                    if (u == 0u || u == uint.MaxValue) return 0L;
                    return (long)u;
                }
                string str = raw as string;
                if (str != null)
                {
                    string s = str.Trim();
                    if (s.Length == 0 || s[0] == '-') return 0L;
                    ulong parsedUl;
                    if (!ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedUl))
                        return 0L;
                    if (parsedUl == 0UL || parsedUl == ulong.MaxValue || parsedUl > (ulong)long.MaxValue)
                        return 0L;
                    return (long)parsedUl;
                }
                long v = Convert.ToInt64(raw, CultureInfo.InvariantCulture);
                return (v > 0L) ? v : 0L;
            }
            catch
            {
                return 0L;
            }
        }
        static string GetWindowsShortLabel()
        {
            string ver = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
            string bldStr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "0");
            int bld = 0;
            int.TryParse(bldStr, out bld);
            string baseName = (bld >= 22000) ? "Win 11" : "Win 10";
            return ver.Length > 0 ? (baseName + " " + ver) : baseName;
        }

        static string GetWindowsFullLabel()
        {
            string ver = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "?");
            string bldStr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", "?");
            string ubr = GetRegStr(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", "0");
            int bld = 0;
            int.TryParse(bldStr, out bld);
            string baseName = (bld >= 22000) ? "Windows 11" : "Windows 10";
            return string.Format("{0} {1} (Build {2}.{3})", baseName, ver, bldStr, ubr);
        }

        static void LoadQuickHwInfo()
        {
            string cpu = "CPU";
            string ram = "";
            string win = GetWindowsShortLabel();
            if (win.StartsWith("Win 11", StringComparison.OrdinalIgnoreCase))
            {
                win = "W11" + win.Substring(6);
            }
            else if (win.StartsWith("Win 10", StringComparison.OrdinalIgnoreCase))
            {
                win = "W10" + win.Substring(6);
            }

            try
            {
                using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                using (ManagementObjectCollection col = cpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string raw = (mo["Name"] ?? "").ToString().Trim();
                            raw = raw.Replace("(R)", "").Replace("(TM)", "").Replace("CPU", "").Replace("Processor", "");
                            raw = Regex.Replace(raw, @"\d+-Core.*", "", RegexOptions.IgnoreCase);
                            raw = Regex.Replace(raw, @"\b(AMD|Intel)\s+", "", RegexOptions.IgnoreCase);
                            raw = Regex.Replace(raw, @"\s+", " ").Trim();
                            if (raw.Length > 26) raw = raw.Substring(0, 26).Trim();
                            if (raw.Length > 0) cpu = raw;
                            break;
                        }
                    }
                }
            }
            catch { }

            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms) && ms.ullTotalPhys > 0)
                {
                    double gb = Math.Round(ms.ullTotalPhys / 1073741824.0);
                    ram = gb.ToString("F0") + " ГБ";
                }
            }
            catch { }

            if (ram.Length == 0)
            {
                try
                {
                    using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"))
                    using (ManagementObjectCollection col = osS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                long visKb = ReadWmiPositiveBytes(mo["TotalVisibleMemorySize"]);
                                if (visKb > 0L)
                                {
                                    double gb = Math.Round(visKb / 1048576.0);
                                    if (gb > 0.0) ram = gb.ToString("F0") + " ГБ";
                                }
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            List<string> parts = new List<string>();
            if (cpu.Length > 0) parts.Add(cpu);
            if (ram.Length > 0) parts.Add(ram);
            if (win.Length > 0) parts.Add(win);
            QuickHwLine = string.Join(" \u2022 ", parts.ToArray());
        }

        // ==================== СИСТЕМНЫЕ УТИЛИТЫ ====================
        static bool DetectLaptop()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            ushort[] types = mo["ChassisTypes"] as ushort[];
                            if (types != null)
                            {
                                for (int i = 0; i < types.Length; i++)
                                {
                                    ushort ct = types[i];
                                    if (ct == 8 || ct == 9 || ct == 10 || ct == 11 || ct == 14 || ct == 30 || ct == 31 || ct == 32)
                                        return true;
                                    if (ct == 3 || ct == 4 || ct == 6 || ct == 7 || ct == 13 || ct == 15 || ct == 35)
                                        return false;
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT PCSystemType FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            if (mo["PCSystemType"] != null)
                            {
                                int pt = Convert.ToInt32(mo["PCSystemType"]);
                                if (pt == 2 || pt == 8) return true;
                                if (pt == 1 || pt == 3 || pt == 4 || pt == 5 || pt == 6 || pt == 7) return false;
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, Caption, Description FROM Win32_Battery"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string info = ((mo["Name"] ?? "") + " " + (mo["Caption"] ?? "") + " " + (mo["Description"] ?? "")).ToUpperInvariant();
                            if (info.IndexOf("UPS", StringComparison.Ordinal) >= 0 || info.IndexOf("ИБП", StringComparison.Ordinal) >= 0)
                                continue;
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        static bool DetectModernStandby()
        {
            bool s0ix;
            if (NativeApi.TryDetectModernStandby(out s0ix))
            {
                return s0ix;
            }

            int code;
            string raw = RunCmdEx(ExePowerCfg, "/a", 8000, out code);
            if (code != 0 || string.IsNullOrEmpty(raw)) return false;

            string[] lines = raw.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            bool inFirstBlock = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0)
                {
                    if (inFirstBlock) break;
                    continue;
                }
                inFirstBlock = true;
                if (Regex.IsMatch(t, @"\([^)]*\bS0\b", RegexOptions.IgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        static int PrintAuditResults(List<CheckItem> checks)
        {
            int score = 0;
            for (int i = 0; i < checks.Count; i++) if (checks[i].Passed) score++;

            double ratio = checks.Count > 0 ? ((double)score / checks.Count) : 0;
            Rgb scoreRgb = (ratio >= 0.8 ? UiCore.SEM_OK : (ratio >= 0.5 ? UiCore.SEM_WARN : UiCore.SEM_ERR));

            int barLen = 20;
            int filled = (int)Math.Round(ratio * barLen);

            StringBuilder sb = new StringBuilder(1024);
            string pad = UiCore.LeftMargin();
            sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
            sb.Append(pad + "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ОЦЕНКА:  [" +
                UiCore.Fg(scoreRgb) + new string(CH_BLOCK, filled) +
                UiCore.Fg(UiCore.BORDER_MUTED) + new string(CH_TRACK, barLen - filled) +
                UiCore.Fg(UiCore.TEXT_PRIMARY) + "]  " +
                UiCore.Bold() + UiCore.Fg(scoreRgb) + string.Format("{0} / {1}", score, checks.Count));
            sb.Append(UiCore.CanvasEol());
            sb.Append(UiCore.CanvasEol());

            for (int i = 0; i < checks.Count; i++)
            {
                CheckItem c = checks[i];
                Rgb stCol = c.Passed ? UiCore.SEM_OK : UiCore.SEM_WARN;
                sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                sb.Append(pad + UiCore.Bold() + UiCore.Fg(stCol) + (c.Passed ? "  [OK] " : "  [!]  ") + UiCore.Normal());
                sb.Append(UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(c.Name, 40) + " " +
                    UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.CH_ARROW + " " +
                    UiCore.Fg(c.Passed ? UiCore.TEXT_SECONDARY : UiCore.SEM_WARN) + c.CurrentState);
                sb.Append(UiCore.CanvasEol());
            }
            UiCore.FlushFrame(sb);
            return score;
        }

        static void CheckExtraWarnings()
        {
            string bcd = RunCmd(ExeBcdEdit, "/enum {current}");
            if (Regex.IsMatch(bcd, @"(?mi)^\s*(useplatformclock|disabledynamictick|useplatformtick)\s+(yes|true|1|да)\b") ||
                Regex.IsMatch(bcd, @"(?mi)^\s*tscsyncpolicy\s+(legacy|enhanced)\b"))
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [ВНИМАНИЕ] В bcdedit найдены сторонние флаги таймеров:", UiCore.SEM_ERR, true);
                UiCore.WriteLine("      useplatformclock / disabledynamictick / useplatformtick / tscsyncpolicy", UiCore.SEM_ERR, false);
            }

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            if (mo["VirtualizationBasedSecurityStatus"] != null && Convert.ToInt32(mo["VirtualizationBasedSecurityStatus"]) == 2)
                            {
                                UiCore.WriteEmptyLine();
                                UiCore.WriteLine("  [ИНФО] Включена изоляция ядра (VBS/HVCI).", UiCore.SEM_WARN, false);
                                UiCore.WriteLine("         При необходимости отключается вручную в Безопасности Windows.", UiCore.SEM_WARN, false);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // ==================== [2] ДИСКИ И SMART SSD ====================
        static bool IsSmartMetricMissing(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return true;
            string t = raw.Trim();
            if (t.Length == 0 || t == "-") return true;
            if (t.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("Unknown", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool TryParseSmartInt(string raw, out int val)
        {
            val = 0;
            if (IsSmartMetricMissing(raw)) return false;
            int parsed;
            if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) || parsed < 0)
                return false;
            val = parsed;
            return true;
        }

        static bool TryParseSmartUlong(string raw, out ulong val)
        {
            val = 0UL;
            if (IsSmartMetricMissing(raw)) return false;
            string s = raw.Trim();
            if (s.Length == 0 || s[0] == '-') return false;
            ulong parsed;
            if (!ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return false;
            val = parsed;
            return true;
        }

        static List<SmartDiskInfo> QuerySmartDisks()
        {
            List<SmartDiskInfo> list = new List<SmartDiskInfo>();
            string psArgs = "-NoProfile -NonInteractive -Command \"" +
                "Get-PhysicalDisk | Sort-Object " +
                "{ [long]$n = 0; if ([long]::TryParse([string]$_.DeviceId, [ref]$n)) { 0 } else { 1 } }, " +
                "{ [long]$n = 0; if ([long]::TryParse([string]$_.DeviceId, [ref]$n)) { $n } else { 0L } }, " +
                "{ [string]$_.DeviceId } | ForEach-Object { " +
                "$r = $_ | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue | Select-Object -First 1; " +
                "$id = ([string]$_.DeviceId) -replace '[\\r\\n\\|]', ' '; " +
                "$fn = ([string]$_.FriendlyName) -replace '[\\r\\n\\|]', ' '; " +
                "$mt = ([string]$_.MediaType) -replace '[\\r\\n\\|]', ' '; " +
                "$hs = ([string]$_.HealthStatus) -replace '[\\r\\n\\|]', ' '; " +
                "$t = if ($r -ne $null -and $r.Temperature -ne $null) { [string]$r.Temperature } else { '' }; " +
                "$w = if ($r -ne $null -and $r.Wear -ne $null) { [string]$r.Wear } else { '' }; " +
                "$h = if ($r -ne $null -and $r.PowerOnHours -ne $null) { [string]$r.PowerOnHours } else { '' }; " +
                "$re = if ($r -ne $null -and $r.ReadErrorsUncorrected -ne $null) { [string]$r.ReadErrorsUncorrected } else { '' }; " +
                "$we = if ($r -ne $null -and $r.WriteErrorsUncorrected -ne $null) { [string]$r.WriteErrorsUncorrected } else { '' }; " +
                "'SMART|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}' -f $id, $fn, $mt, $hs, $t, $w, $h, $re, $we " +
                "}\"";

            string raw = TrimLinesRight(RunCmd(ExePowerShell, psArgs));
            if (string.IsNullOrEmpty(raw)) return list;

            string[] lines = raw.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (!line.StartsWith("SMART|", StringComparison.Ordinal)) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 10) continue;

                SmartDiskInfo d = new SmartDiskInfo();
                d.DeviceId = parts[1].Trim();
                if (d.DeviceId.Length == 0) d.DeviceId = "-";
                d.FriendlyName = parts[2].Trim();
                if (d.FriendlyName.Length == 0) d.FriendlyName = "Неизвестный диск";
                d.MediaType = IsSmartMetricMissing(parts[3]) ? "-" : parts[3].Trim();

                string hs = parts[4].Trim();
                d.HasHealth = !IsSmartMetricMissing(hs);
                d.HealthStatus = d.HasHealth ? hs : "-";

                int tVal;
                d.HasTemp = TryParseSmartInt(parts[5], out tVal);
                d.Temp = tVal;

                int wVal;
                d.HasWear = TryParseSmartInt(parts[6], out wVal);
                d.Wear = wVal;

                ulong hVal;
                d.HasHours = TryParseSmartUlong(parts[7], out hVal);
                d.Hours = hVal;

                ulong rVal;
                d.HasReadErr = TryParseSmartUlong(parts[8], out rVal);
                d.ReadErr = rVal;

                ulong wrVal;
                d.HasWriteErr = TryParseSmartUlong(parts[9], out wrVal);
                d.WriteErr = wrVal;

                list.Add(d);
            }
            return list;
        }

        static void MenuDisksAndSmart()
        {
            UiCore.BeginScreen("ДИСКИ, СВОБОДНОЕ МЕСТО И SMART SSD");

            UiCore.WriteLine("  Логические диски:", UiCore.CurrentTheme.Accent, true);

            bool lowSpace = false;
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.IsReady && d.DriveType == DriveType.Fixed && d.TotalSize > 0L)
                    {
                        double totalGb = d.TotalSize / 1073741824.0;
                        double freeGb = d.AvailableFreeSpace / 1073741824.0;
                        double pct = (freeGb / totalGb) * 100.0;
                        if (pct < 15.0) lowSpace = true;
                        Rgb col = (pct < 15.0 ? UiCore.SEM_ERR : UiCore.SEM_OK);
                        UiCore.WriteLine(string.Format("    {0,-4} Свободно: {1,6:F1} ГБ / {2,6:F1} ГБ ({3:F1}%)", d.Name, freeGb, totalGb, pct), col, false);
                    }
                }
                catch { }
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Статус TRIM:", UiCore.CurrentTheme.Accent, true);
            int trimDisabled = GetRegInt(RegistryHive.LocalMachine, REG_FS, "NtfsDisableDeleteNotify", 0);
            bool trimOn = (trimDisabled == 0);
            UiCore.WriteLine("    NTFS TRIM: " + (trimOn ? "Включён (норма)" : "Отключён (код " + trimDisabled + ")"), trimOn ? UiCore.SEM_OK : UiCore.SEM_ERR, false);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Здоровье и датчики SMART:", UiCore.CurrentTheme.Accent, true);
            UiCore.WriteLine("  ID  Модель                 Тип         Здоровье  Темп. Износ   Часы Ошибки R/W", UiCore.TEXT_SECONDARY, false);

            List<SmartDiskInfo> disks = QuerySmartDisks();
            List<string> criticalIssues = new List<string>();
            List<string> warningIssues = new List<string>();
            bool anyPartialMetrics = false;

            for (int i = 0; i < disks.Count; i++)
            {
                SmartDiskInfo d = disks[i];
                if (!d.HasHealth || !d.HasTemp || !d.HasWear || !d.HasReadErr || !d.HasWriteErr)
                {
                    anyPartialMetrics = true;
                }

                int healthSev = 0;
                Rgb healthCol = UiCore.TEXT_SECONDARY;
                if (d.HasHealth)
                {
                    if (d.HealthStatus.Equals("Healthy", StringComparison.OrdinalIgnoreCase))
                    {
                        healthSev = 0;
                        healthCol = UiCore.SEM_OK;
                    }
                    else if (d.HealthStatus.Equals("Warning", StringComparison.OrdinalIgnoreCase))
                    {
                        healthSev = 1;
                        healthCol = UiCore.SEM_WARN;
                    }
                    else
                    {
                        healthSev = 2;
                        healthCol = UiCore.SEM_ERR;
                    }
                }

                int tempSev = 0;
                Rgb tempCol = UiCore.TEXT_SECONDARY;
                string tempDisp = "-";
                if (d.HasTemp)
                {
                    tempDisp = d.Temp.ToString(CultureInfo.InvariantCulture) + "C";
                    if (d.Temp >= 65)
                    {
                        tempSev = 2;
                        tempCol = UiCore.SEM_ERR;
                    }
                    else if (d.Temp >= 55)
                    {
                        tempSev = 1;
                        tempCol = UiCore.SEM_WARN;
                    }
                    else
                    {
                        tempSev = 0;
                        tempCol = UiCore.TEXT_PRIMARY;
                    }
                }

                int wearSev = 0;
                Rgb wearCol = UiCore.TEXT_SECONDARY;
                string wearDisp = "-";
                if (d.HasWear)
                {
                    wearDisp = d.Wear.ToString(CultureInfo.InvariantCulture) + "%";
                    if (d.Wear >= 90)
                    {
                        wearSev = 2;
                        wearCol = UiCore.SEM_ERR;
                    }
                    else if (d.Wear >= 70)
                    {
                        wearSev = 1;
                        wearCol = UiCore.SEM_WARN;
                    }
                    else
                    {
                        wearSev = 0;
                        wearCol = UiCore.TEXT_PRIMARY;
                    }
                }

                string hoursDisp = d.HasHours ? d.Hours.ToString(CultureInfo.InvariantCulture) : "-";
                Rgb hoursCol = d.HasHours ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;

                bool badRead = d.HasReadErr && d.ReadErr > 0UL;
                bool badWrite = d.HasWriteErr && d.WriteErr > 0UL;
                string rStr = d.HasReadErr ? d.ReadErr.ToString(CultureInfo.InvariantCulture) : "-";
                string wStr = d.HasWriteErr ? d.WriteErr.ToString(CultureInfo.InvariantCulture) : "-";
                string rwDisp = rStr + "/" + wStr;
                int rwSev = (badRead || badWrite) ? 2 : 0;
                Rgb rwCol = (rwSev == 2)
                    ? UiCore.SEM_ERR
                    : ((d.HasReadErr || d.HasWriteErr) ? UiCore.SEM_OK : UiCore.TEXT_SECONDARY);

                int diskSev = healthSev;
                if (tempSev > diskSev) diskSev = tempSev;
                if (wearSev > diskSev) diskSev = wearSev;
                if (rwSev > diskSev) diskSev = rwSev;

                Rgb rowLeadCol = (diskSev == 2) ? UiCore.SEM_ERR : ((diskSev == 1) ? UiCore.SEM_WARN : UiCore.TEXT_PRIMARY);
                Rgb rowTypeCol = (diskSev == 2) ? UiCore.SEM_ERR : ((diskSev == 1) ? UiCore.SEM_WARN : UiCore.TEXT_SECONDARY);

                string idCell = PadFixed(UiCore.TruncatePlain(d.DeviceId, 3), 3);
                string nameCell = PadFixed(UiCore.TruncatePlain(d.FriendlyName, 22), 22);
                string typeCell = PadFixed(UiCore.TruncatePlain(d.MediaType, 11), 11);
                string healthCell = PadFixed(UiCore.TruncatePlain(d.HealthStatus, 9), 9);
                string tempCell = PadLeftFixed(UiCore.TruncatePlain(tempDisp, 5), 5);
                string wearCell = PadLeftFixed(UiCore.TruncatePlain(wearDisp, 5), 5);
                string hoursCell = PadLeftFixed(UiCore.TruncatePlain(hoursDisp, 6), 6);
                string rwCell = UiCore.TruncatePlain(rwDisp, 10);

                string row =
                    "  " +
                    (diskSev > 0 ? UiCore.Bold() : "") + UiCore.Fg(rowLeadCol) + idCell + " " + nameCell + UiCore.Normal() +
                    " " + UiCore.Fg(rowTypeCol) + typeCell +
                    " " + (healthSev > 0 ? UiCore.Bold() : "") + UiCore.Fg(healthCol) + healthCell + UiCore.Normal() +
                    " " + (tempSev > 0 ? UiCore.Bold() : "") + UiCore.Fg(tempCol) + tempCell + UiCore.Normal() +
                    " " + (wearSev > 0 ? UiCore.Bold() : "") + UiCore.Fg(wearCol) + wearCell + UiCore.Normal() +
                    " " + UiCore.Fg(hoursCol) + hoursCell +
                    " " + (rwSev == 2 ? UiCore.Bold() : "") + UiCore.Fg(rwCol) + rwCell + UiCore.Normal();

                UiCore.WriteLine(row, rowLeadCol, false);

                if (diskSev > 0)
                {
                    List<string> reasons = new List<string>();
                    if (healthSev > 0) reasons.Add("статус " + d.HealthStatus);
                    if (rwSev == 2) reasons.Add("ошибки R/W " + rwDisp);
                    if (tempSev == 2) reasons.Add("перегрев " + d.Temp.ToString(CultureInfo.InvariantCulture) + " C");
                    else if (tempSev == 1) reasons.Add("нагрев " + d.Temp.ToString(CultureInfo.InvariantCulture) + " C");
                    if (wearSev == 2) reasons.Add("критический износ " + d.Wear.ToString(CultureInfo.InvariantCulture) + "%");
                    else if (wearSev == 1) reasons.Add("повышенный износ " + d.Wear.ToString(CultureInfo.InvariantCulture) + "%");

                    string diskTag = "#" + d.DeviceId + " " + UiCore.TruncatePlain(d.FriendlyName, 24) +
                        " (" + string.Join(", ", reasons.ToArray()) + ")";
                    if (diskSev == 2) criticalIssues.Add(diskTag);
                    else warningIssues.Add(diskTag);
                }
            }

            if (disks.Count == 0)
            {
                UiCore.WriteLine("  SMART-данные недоступны", UiCore.TEXT_SECONDARY, false);
            }

            if (criticalIssues.Count > 0)
            {
                SessionLog.Warn("SMART", "Критические предупреждения SMART: " + string.Join("; ", criticalIssues.ToArray()));
            }
            else if (warningIssues.Count > 0)
            {
                SessionLog.Warn("SMART", "Предупреждения SMART: " + string.Join("; ", warningIssues.ToArray()));
            }
            else
            {
                SessionLog.Info("SMART", "Проверка SMART: дисков=" + disks.Count + ", проблем не выявлено");
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            if (lowSpace)
            {
                tips.Add(MakeTip("МЕСТО НА ДИСКЕ", ConsoleColor.Red, "На одном из дисков осталось меньше 15% места. Освободи хотя бы 15-20%, иначе SSD начнёт терять скорость."));
            }
            else
            {
                tips.Add(MakeTip("МЕСТО НА ДИСКЕ", ConsoleColor.Green, "Свободного места достаточно. Старайся не забивать системный SSD больше чем на 80-85%."));
            }
            if (trimOn)
            {
                tips.Add(MakeTip("TRIM ДЛЯ SSD", ConsoleColor.Green, "Всё отлично: TRIM на NTFS активен, менять ничего не нужно."));
            }
            else
            {
                tips.Add(MakeTip("TRIM ДЛЯ SSD", ConsoleColor.Red, "TRIM отключён! Включи его командой в cmd (от администратора): fsutil behavior set DisableDeleteNotify 0"));
            }

            if (disks.Count == 0)
            {
                tips.Add(MakeTip("SMART", ConsoleColor.Yellow, "Датчики SMART не вернули данных (виртуальный диск, RAID или контроллер не поддерживает StorageReliabilityCounter)."));
            }
            else if (criticalIssues.Count > 0)
            {
                tips.Add(MakeTip("SMART РИСК", ConsoleColor.Red, "Проблемные диски: " + string.Join("; ", criticalIssues.ToArray()) + ". Сделай резервную копию важных данных и проверь охлаждение/подключение."));
                if (warningIssues.Count > 0)
                {
                    tips.Add(MakeTip("SMART ВНИМ.", ConsoleColor.Yellow, "Требуют внимания: " + string.Join("; ", warningIssues.ToArray()) + "."));
                }
            }
            else if (warningIssues.Count > 0)
            {
                tips.Add(MakeTip("SMART ВНИМ.", ConsoleColor.Yellow, "Повышенные показатели: " + string.Join("; ", warningIssues.ToArray()) + ". Проверь обдув корпуса и следи за динамикой."));
            }
            else if (anyPartialMetrics)
            {
                tips.Add(MakeTip("SMART", ConsoleColor.Green, "Все проверенные диски (" + disks.Count + ") в норме: критического нагрева, износа и ошибок R/W не выявлено (прочерки «-» у части датчиков ошибкой не являются)."));
            }
            else
            {
                tips.Add(MakeTip("SMART", ConsoleColor.Green, "Все диски (" + disks.Count + ") в норме: статус Healthy, перегрева, повышенного износа и ошибок чтения/записи не выявлено."));
            }
            DrawAdviceBox("СОВЕТ", tips);

            Pause();
        }

        // ==================== [3] СИСТЕМА И ПОЛНЫЙ ОТЧЁТ (.TXT) ====================
        static void MenuSystemInfo()
        {
            string navError = "";
            while (true)
            {
                UiCore.BeginScreen("ИНФОРМАЦИЯ О СИСТЕМЕ И ЭКСПОРТ ОТЧЁТА");

                int maxHz = 0;
                double uptimeDays = 0;

                UiCore.WriteLine(UiCore.TruncatePlain("  Система:      " + GetWindowsFullLabel(), 80), UiCore.TEXT_PRIMARY, false);

                try
                {
                    using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
                    using (ManagementObjectCollection col = cpuS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                UiCore.WriteLine(UiCore.TruncatePlain(string.Format("  Процессор:    {0} ({1}C/{2}T, база {3} MHz)", (mo["Name"] ?? "").ToString().Trim(), mo["NumberOfCores"], mo["NumberOfLogicalProcessors"], mo["MaxClockSpeed"]), 80), UiCore.TEXT_PRIMARY, false);
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher mbS = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                    using (ManagementObjectCollection col = mbS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo) { UiCore.WriteLine(UiCore.TruncatePlain(string.Format("  Плата:        {0} {1}", mo["Manufacturer"], mo["Product"]), 80), UiCore.TEXT_PRIMARY, false); }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, CurrentRefreshRate, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController"))
                    using (ManagementObjectCollection col = gpuS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                int w = ReadWmiPositiveInt(mo["CurrentHorizontalResolution"], 100000);
                                int h = ReadWmiPositiveInt(mo["CurrentVerticalResolution"], 100000);
                                int hz = ReadWmiPositiveInt(mo["CurrentRefreshRate"], 2000);
                                if (hz > maxHz) maxHz = hz;
                                string modeTxt = (w > 0 && h > 0 && hz > 0) ? string.Format("{0}x{1} @ {2} Hz", w, h, hz) : "Экран не подключён";
                                UiCore.WriteLine(UiCore.TruncatePlain(string.Format("  Видеокарта:   {0}", mo["Name"]), 80), UiCore.TEXT_PRIMARY, false);
                                UiCore.WriteLine(UiCore.TruncatePlain(string.Format("  Драйвер GPU:  {0} | Режим: {1}", mo["DriverVersion"], modeTxt), 80), UiCore.TEXT_SECONDARY, false);
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT TotalVisibleMemorySize, FreePhysicalMemory, LastBootUpTime FROM Win32_OperatingSystem"))
                    using (ManagementObjectCollection col = osS.Get())
                    {
                        foreach (ManagementObject mo in col)
                        {
                            using (mo)
                            {
                                double tot = Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1048576.0;
                                double fre = Convert.ToDouble(mo["FreePhysicalMemory"]) / 1048576.0;
                                UiCore.WriteLine(string.Format("  ОЗУ:          Свободно {0:F1} ГБ из {1:F1} ГБ", fre, tot), UiCore.TEXT_PRIMARY, false);
                                DateTime boot;
                                if (TryParseDmtf(mo["LastBootUpTime"], out boot))
                                {
                                    TimeSpan up = DateTime.Now - boot;
                                    if (up < TimeSpan.Zero) up = TimeSpan.Zero;
                                    uptimeDays = up.TotalDays;
                                    UiCore.WriteLine(string.Format("  Аптайм ОС:    {0} дн. {1} ч. {2} мин.", up.Days, up.Hours, up.Minutes), UiCore.TEXT_PRIMARY, false);
                                }
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    SYSTEM_POWER_STATUS sps;
                    if (GetSystemPowerStatus(out sps) && (sps.BatteryFlag & 128) == 0 && sps.BatteryFlag != 255)
                    {
                        string pctStr = (sps.BatteryLifePercent <= 100) ? (sps.BatteryLifePercent + "%") : "?";
                        string stText;
                        if (sps.ACLineStatus == 1)
                            stText = ((sps.BatteryFlag & 8) != 0) ? "От сети / Заряжается" : "От сети";
                        else if (sps.ACLineStatus == 0)
                            stText = "От батареи";
                        else
                            stText = "Неизвестно";

                        UiCore.WriteLine(string.Format("  Батарея:      Заряд {0} ({1})", pctStr, stText), UiCore.CurrentTheme.Accent, false);
                    }
                }
                catch { }

                int hagsVal = GetRegInt(RegistryHive.LocalMachine, REG_HAGS, "HwSchMode", -1);
                string hagsTxt = (hagsVal == 2) ? "Включено" : (hagsVal == 1 ? "Отключено" : "Авто (Windows)");
                UiCore.WriteLine("  HAGS (GPU):   " + hagsTxt + "  |  Modern Standby (S0ix): " + (HasModernStandby ? "Да" : "Нет"), UiCore.TEXT_SECONDARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (maxHz > 0 && maxHz <= 60)
                {
                    tips.Add(MakeTip("ЭКРАН", ConsoleColor.Yellow, "Сейчас стоит 60 Гц. Если твой монитор поддерживает 120/144/165+ Гц — включи их в Параметрах дисплея Windows."));
                }
                else if (maxHz > 60)
                {
                    tips.Add(MakeTip("ЭКРАН", ConsoleColor.Green, "Высокая герцовка экрана (" + maxHz + " Гц) уже активна — тут всё настроено правильно."));
                }
                if (uptimeDays >= 3.0)
                {
                    tips.Add(MakeTip("АПТАЙМ", ConsoleColor.Yellow, "Система не перезагружалась больше 3 дней — сделай обычную «Перезагрузку», чтобы обновить кэш и драйверы."));
                }
                tips.Add(MakeTip("ОТЧЁТ В ФАЙЛ", ConsoleColor.Cyan, "Нажми [1], чтобы сохранить все данные ПК (BIOS, ОЗУ, диски, реестр) в .txt на Рабочий стол для диагностики."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "  Сохранить полный отчёт ПК в .txt (на Рабочий стол)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0]  Назад в меню", UiCore.TEXT_SECONDARY, false);
                if (navError.Length > 0)
                {
                    UiCore.WriteLine("  " + navError, UiCore.SEM_ERR, false);
                }

                UiCore.WritePrompt("Выбор [0-1] | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "0") return;
                if (ch.Length == 0)
                {
                    navError = "";
                    continue;
                }
                if (ch == "1")
                {
                    navError = "";
                    ExportFullReport();
                }
                else
                {
                    navError = "Неверный ввод. Введи 1 или 0 (Esc \u2014 назад).";
                }
            }
        }

        static void ExportFullReport()
        {
            UiCore.BeginScreen("ЭКСПОРТ ПОЛНОГО ОТЧЁТА СИСТЕМЫ (.TXT)");
            UiCore.WriteLine("  Собираю полную конфигурацию железа, Windows, сети, SMART и реестра...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

            StringBuilder sb = new StringBuilder();
            bool detLap = DetectedLaptop;
            int totalSteps = 10;

            DrawProgressBar(1, totalSteps, "Сбор данных об ОС и аптайме...");
            sb.AppendLine("========================================================================");
            sb.AppendLine("   OPTIMIZER by DERRTY " + APP_VERSION + "  —  ПОЛНЫЙ ДИАГНОСТИЧЕСКИЙ ОТЧЁТ ПК");
            sb.AppendLine("========================================================================");
            sb.AppendLine("Дата создания:    " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Имя ПК:           " + Environment.MachineName);
            sb.AppendLine("Пользователь:     " + Environment.UserName);
            sb.AppendLine("Тип устройства:   " + (detLap ? "Ноутбук" : "ПК") + " | Modern Standby (S0ix): " + (HasModernStandby ? "Да" : "Нет"));
            sb.AppendLine();

            sb.AppendLine("=== [1] ОПЕРАЦИОННАЯ СИСТЕМА ===");
            bool rb1 = RegKeyExists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending");
            bool rb2 = RegKeyExists(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");

            List<ProcMemInfo> procSnap = CaptureProcessMemorySnapshot();
            sb.AppendLine("Система:          " + GetWindowsFullLabel());
            sb.AppendLine("Архитектура:      " + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"));
            sb.AppendLine(string.Format("Процессов:        {0} | Ожидание перезагрузки: CBS={1}, WU={2}", procSnap.Count, rb1, rb2));
            try
            {
                using (ManagementObjectSearcher osS = new ManagementObjectSearcher("SELECT Caption, TotalVisibleMemorySize, FreePhysicalMemory, LastBootUpTime, InstallDate FROM Win32_OperatingSystem"))
                using (ManagementObjectCollection col = osS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            double tot = Convert.ToDouble(mo["TotalVisibleMemorySize"]) / 1048576.0;
                            double fre = Convert.ToDouble(mo["FreePhysicalMemory"]) / 1048576.0;
                            sb.AppendLine("Издание WMI:      " + mo["Caption"]);
                            sb.AppendLine(string.Format("ОЗУ (своб/всего): {0:F2} ГБ / {1:F2} ГБ", fre, tot));
                            DateTime boot;
                            if (TryParseDmtf(mo["LastBootUpTime"], out boot))
                            {
                                TimeSpan up = DateTime.Now - boot;
                                if (up < TimeSpan.Zero) up = TimeSpan.Zero;
                                sb.AppendLine(string.Format("Последняя загр.:  {0:yyyy-MM-dd HH:mm:ss} (Аптайм: {1} дн. {2} ч. {3} мин.)", boot, up.Days, up.Hours, up.Minutes));
                            }
                            DateTime inst;
                            if (TryParseDmtf(mo["InstallDate"], out inst))
                            {
                                sb.AppendLine(string.Format("Дата установки:   {0:yyyy-MM-dd HH:mm:ss}", inst));
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine("Ошибка WMI OS: " + ex.Message); }
            sb.AppendLine();

            DrawProgressBar(2, totalSteps, "Сбор CPU, платы, BIOS, ОЗУ и GPU...");
            sb.AppendLine("=== [2] ЖЕЛЕЗО (CPU / ПЛАТА / BIOS / ОЗУ / GPU) ===");
            try
            {
                using (ManagementObjectSearcher cpuS = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, SocketDesignation, L2CacheSize, L3CacheSize FROM Win32_Processor"))
                using (ManagementObjectCollection col = cpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            sb.AppendLine(string.Format("CPU:              {0}", (mo["Name"] ?? "").ToString().Trim()));
                            sb.AppendLine(string.Format("  Ядра/потоки:    {0}C / {1}T | База: {2} MHz | Сокет: {3}", mo["NumberOfCores"], mo["NumberOfLogicalProcessors"], mo["MaxClockSpeed"], mo["SocketDesignation"]));
                            sb.AppendLine(string.Format("  Кэш L2 / L3:    {0} КБ / {1} КБ", mo["L2CacheSize"], mo["L3CacheSize"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher mbS = new ManagementObjectSearcher("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
                using (ManagementObjectCollection col = mbS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            sb.AppendLine(string.Format("Материнская пл.:  {0} {1} (Rev: {2})", mo["Manufacturer"], mo["Product"], mo["Version"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (ManagementObjectSearcher biosS = new ManagementObjectSearcher("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                using (ManagementObjectCollection col = biosS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            DateTime bd;
                            string bDate = TryParseDmtf(mo["ReleaseDate"], out bd) ? bd.ToString("yyyy-MM-dd") : "?";
                            sb.AppendLine(string.Format("BIOS:             {0} | Версия: {1} | Дата: {2}", mo["Manufacturer"], mo["SMBIOSBIOSVersion"], bDate));
                        }
                    }
                }
            }
            catch { }

            sb.AppendLine("Планки ОЗУ:");
            try
            {
                using (ManagementObjectSearcher ramS = new ManagementObjectSearcher("SELECT DeviceLocator, Capacity, Speed, ConfiguredClockSpeed, Manufacturer, PartNumber, ConfiguredVoltage FROM Win32_PhysicalMemory"))
                using (ManagementObjectCollection col = ramS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            long capBytes = ReadWmiPositiveBytes(mo["Capacity"]);
                            double gb = capBytes / 1073741824.0;
                            int clkMhz = ReadWmiPositiveInt(mo["ConfiguredClockSpeed"], 32767);
                            if (clkMhz <= 0) clkMhz = ReadWmiPositiveInt(mo["Speed"], 32767);
                            string clkDisp = (clkMhz > 0) ? clkMhz.ToString(CultureInfo.InvariantCulture) : "?";
                            string mfg = (mo["Manufacturer"] ?? "?").ToString().Trim();
                            string pn  = (mo["PartNumber"] ?? "?").ToString().Trim();
                            sb.AppendLine(string.Format("  [{0}] {1:F0} ГБ | {2} MHz | {3} | PN: {4} | Volt(mV): {5}", mo["DeviceLocator"], gb, clkDisp, mfg, pn, mo["ConfiguredVoltage"]));
                        }
                    }
                }
            }
            catch { }

            sb.AppendLine("Видеоадаптеры:");
            try
            {
                using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
                using (ManagementObjectCollection col = gpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            DateTime dd;
                            string dDate = TryParseDmtf(mo["DriverDate"], out dd) ? dd.ToString("yyyy-MM-dd") : "?";
                            sb.AppendLine(string.Format("  {0}", mo["Name"]));
                            sb.AppendLine(string.Format("    Драйвер: {0} (от {1}) | Режим: {2}x{3} @ {4} Hz", mo["DriverVersion"], dDate, mo["CurrentHorizontalResolution"], mo["CurrentVerticalResolution"], mo["CurrentRefreshRate"]));
                        }
                    }
                }
            }
            catch { }

            try
            {
                SYSTEM_POWER_STATUS sps;
                if (GetSystemPowerStatus(out sps) && (sps.BatteryFlag & 128) == 0 && sps.BatteryFlag != 255)
                {
                    string pctStr = (sps.BatteryLifePercent <= 100) ? (sps.BatteryLifePercent + "%") : "?";
                    string stText = (sps.ACLineStatus == 1)
                        ? (((sps.BatteryFlag & 8) != 0) ? "От сети / Заряжается" : "От сети")
                        : (sps.ACLineStatus == 0 ? "От батареи" : "Неизвестно");
                    sb.AppendLine(string.Format("Питание/Батарея:  Заряд {0} ({1})", pctStr, stText));
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(3, totalSteps, "Сбор дисков, SMART, TRIM и подкачки...");
            sb.AppendLine("=== [3] НАКОПИТЕЛИ, SMART, TRIM И ФАЙЛ ПОДКАЧКИ ===");
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.IsReady && d.DriveType == DriveType.Fixed && d.TotalSize > 0L)
                    {
                        double tot = d.TotalSize / 1073741824.0;
                        double fre = d.AvailableFreeSpace / 1073741824.0;
                        double pct = (fre / tot) * 100.0;
                        sb.AppendLine(string.Format("  {0,-4} [{1}] Свободно: {2:F1} ГБ / {3:F1} ГБ ({4:F1}%)", d.Name, d.DriveFormat, fre, tot, pct));
                    }
                }
                catch { }
            }
            sb.AppendLine("NTFS NtfsDisableDeleteNotify: " + GetRegRaw(RegistryHive.LocalMachine, REG_FS, "NtfsDisableDeleteNotify"));
            sb.AppendLine("Физические диски и SMART:");
            sb.AppendLine(TrimLinesRight(RunCmd(ExePowerShell, "-NoProfile -NonInteractive -Command \"Get-PhysicalDisk | Select-Object DeviceId,FriendlyName,MediaType,BusType,HealthStatus,OperationalStatus | Format-Table -AutoSize | Out-String -Width 220; Get-PhysicalDisk | Get-StorageReliabilityCounter | Select-Object DeviceId,Temperature,Wear,PowerOnHours,ReadErrorsUncorrected,WriteErrorsUncorrected | Format-Table -AutoSize | Out-String -Width 220\"")));
            try
            {
                using (ManagementObjectSearcher csS = new ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection col = csS.Get())
                {
                    foreach (ManagementObject mo in col) { using (mo) { sb.AppendLine("PageFile Auto:    " + mo["AutomaticManagedPagefile"]); } }
                }
                using (ManagementObjectSearcher pfS = new ManagementObjectSearcher("SELECT Name, AllocatedBaseSize, CurrentUsage, PeakUsage FROM Win32_PageFileUsage"))
                using (ManagementObjectCollection col = pfS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo) { sb.AppendLine(string.Format("  {0} -> Выделено: {1} МБ | Текущ: {2} МБ | Пик: {3} МБ", mo["Name"], mo["AllocatedBaseSize"], mo["CurrentUsage"], mo["PeakUsage"])); }
                    }
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(4, totalSteps, "Проверка аудита (Baseline и Pro Gaming)...");
            sb.AppendLine("=== [4] АУДИТ ОПТИМИЗАЦИИ WINDOWS ===");
            List<CheckItem> baseChecks = RunBaselineChecks();
            int baseScore = 0;
            for (int i = 0; i < baseChecks.Count; i++) if (baseChecks[i].Passed) baseScore++;
            sb.AppendLine(string.Format("Оценка BASELINE:   {0}/{1}", baseScore, baseChecks.Count));

            List<CheckItem> proChecks = RunProGamingChecks();
            int proScore = 0;
            for (int i = 0; i < proChecks.Count; i++) if (proChecks[i].Passed) proScore++;
            sb.AppendLine(string.Format("Оценка PRO GAMING: {0}/{1}", proScore, proChecks.Count));
            for (int i = 0; i < proChecks.Count; i++)
            {
                sb.AppendLine(string.Format("  [{0}] {1,-38} -> {2}", proChecks[i].Passed ? "OK" : "!!", proChecks[i].Name, proChecks[i].CurrentState));
            }
            sb.AppendLine();

            DrawProgressBar(5, totalSteps, "Чтение параметров загрузчика (bcdedit)...");
            sb.AppendLine("=== [5] ЗАГРУЗЧИК WINDOWS (BCDEDIT) ===");
            sb.AppendLine(RunCmd(ExeBcdEdit, "/enum {current}").Trim());
            sb.AppendLine();

            DrawProgressBar(6, totalSteps, "Сбор реестра (графика, память, мышь)...");
            sb.AppendLine("=== [6] ГРАФИКА, ПАМЯТЬ И МЫШЬ ===");
            sb.AppendLine(string.Format("HAGS={0} | MPO_OverlayTestMode={1} | GameMode={2} | Transparency={3}",
                GetRegRaw(RegistryHive.LocalMachine, REG_HAGS, "HwSchMode"),
                GetRegRaw(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode"),
                GetRegRaw(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled"),
                GetRegRaw(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency")));
            sb.AppendLine(string.Format("GameDVR={0} | AppCapture={1} | PolicyDVR={2} | FastStartup={3}",
                GetRegRaw(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled"),
                GetRegRaw(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled"),
                GetRegRaw(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR"),
                GetRegRaw(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled")));
            sb.AppendLine("WindowedOpt=" + GetRegRaw(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings"));
            sb.AppendLine(string.Format("Mouse: Speed(Accel)={0} | T1={1} | T2={2} | Sens={3}",
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold1"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold2"),
                GetRegRaw(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSensitivity")));
            sb.AppendLine();

            DrawProgressBar(7, totalSteps, "Сбор параметров питания и буста ЦП...");
            sb.AppendLine("=== [7] ПИТАНИЕ И РЕЖИМ БУСТА ЦП ===");
            Guid actScheme;
            string sGuidStr = TryGetActiveSchemeGuid(out actScheme) ? actScheme.ToString() : "?";
            sb.AppendLine("Активная схема:   " + GetActivePowerSchemeName() + " (" + sGuidStr + ")");
            sb.AppendLine("AC (от сети):     " + FormatAcPowerStatus() + " | Boost=" + FormatBoostStatus(true));
            sb.AppendLine("DC (от батареи):  Boost=" + FormatBoostStatus(false));
            sb.AppendLine(string.Format("Меню буста Attributes: {0} (API=0x{1:X})", GetRegRaw(RegistryHive.LocalMachine, REG_BOOST, "Attributes"), ReadBoostAttributes()));
            sb.AppendLine();

            DrawProgressBar(8, totalSteps, "Проверка прерываний PCI (MSI Mode)...");
            sb.AppendLine("=== [8] РЕЖИМ ПРЕРЫВАНИЙ (MSI MODE) ===");
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, PNPClass, PNPDeviceID FROM Win32_PnPEntity WHERE Status='OK'"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string id = mo["PNPDeviceID"] as string ?? "";
                            string cls = mo["PNPClass"] as string ?? "";
                            string name = mo["Name"] as string ?? "";
                            if (!id.StartsWith("PCI\\VEN_", StringComparison.OrdinalIgnoreCase)) continue;
                            if (cls != "Display" && cls != "Net" && cls != "HDC" && cls != "SCSIAdapter" && cls != "USB" && cls != "MEDIA") continue;
                            string baseP = @"SYSTEM\CurrentControlSet\Enum\" + id + @"\Device Parameters\Interrupt Management";
                            string msi = GetRegRaw(RegistryHive.LocalMachine, baseP + @"\MessageSignaledInterruptProperties", "MSISupported");
                            string pri = GetRegRaw(RegistryHive.LocalMachine, baseP + @"\Affinity Policy", "DevicePriority");
                            sb.AppendLine(string.Format("  [{0,-11}] {1} -> MSI={2} | Prio={3}", cls, name, msi, pri));
                        }
                    }
                }
            }
            catch { }
            sb.AppendLine();

            DrawProgressBar(9, totalSteps, "Сбор сети, безопасности и служб...");
            sb.AppendLine("=== [9] СЕТЬ, БЕЗОПАСНОСТЬ И СЛУЖБЫ ===");
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        sb.AppendLine(string.Format("  Адаптер: {0} ({1}) | Скорость: {2}", nic.Name, nic.Description, FormatLinkSpeed(nic.Speed)));
                    }
                }
            }
            catch { }
            sb.AppendLine("TCP Global:");
            sb.AppendLine(RunCmd(ExeNetsh, "int tcp show global").Trim());
            sb.AppendLine("VBS / Defender / Службы:");
            sb.AppendLine(TrimLinesRight(RunCmd(ExePowerShell, "-NoProfile -NonInteractive -Command \"Get-CimInstance -ClassName Win32_DeviceGuard -Namespace 'root\\Microsoft\\Windows\\DeviceGuard' -EA 0 | Select-Object VirtualizationBasedSecurityStatus,SecurityServicesRunning | Format-List | Out-String -Width 220; Get-MpComputerStatus -EA 0 | Select-Object RealTimeProtectionEnabled,IsTamperProtected | Format-List | Out-String -Width 220; Get-Service SysMain,DiagTrack,WSearch,dmwappushservice,MapsBroker,Spooler,XboxGipSvc,XblGameSave,XboxNetApiSvc,W32Time -EA 0 | Select-Object Name,Status,StartType | Format-Table -AutoSize | Out-String -Width 220\"")));
            sb.AppendLine();

            DrawProgressBar(10, totalSteps, "Сбор автозагрузки и топ-15 процессов...");
            sb.AppendLine("=== [10] АВТОЗАГРУЗКА И ТОП-15 ПРОЦЕССОВ ПО ОЗУ ===");
            AppendStartupKey(sb, RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU");
            AppendStartupKey(sb, RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM");
            sb.AppendLine("Топ-15 процессов:");
            int lim = Math.Min(15, procSnap.Count);
            for (int i = 0; i < lim; i++)
            {
                double mb = procSnap[i].Bytes / 1048576.0;
                sb.AppendLine(string.Format("  {0,2}. {1,-30} {2,8:F1} МБ", i + 1, procSnap[i].Name, mb));
            }

            string fileName = "DERRTY_PC_Report_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt";
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string targetDir = Directory.Exists(desktopDir) ? desktopDir : AppDomain.CurrentDomain.BaseDirectory;
            string fullPath = Path.Combine(targetDir, fileName);

            try
            {
                File.WriteAllText(fullPath, sb.ToString(), new UTF8Encoding(true));
                FileInfo fi = new FileInfo(fullPath);
                SessionLog.Info("DIAG", string.Format("Экспортирован полный отчёт ПК: {0} ({1:F1} КБ)", fullPath, fi.Length / 1024.0));

                UiCore.WriteEmptyLine();
                UiCore.DrawResultBox("ОТЧЁТ УСПЕШНО СОХРАНЁН", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + "Файл: " + fileName + UiCore.Normal(),
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + "Папка: " + UiCore.TruncatePlain(targetDir, 60),
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("Размер: {0:F1} КБ", fi.Length / 1024.0)
                }, UiCore.SEM_OK);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Файл сохранён на Рабочий стол — открой его обычным двойным кликом.", UiCore.TEXT_SECONDARY, false);
            }
            catch (Exception ex)
            {
                SessionLog.Error("DIAG", "Ошибка сохранения отчёта ПК", ex);
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка сохранения файла: " + ex.Message, UiCore.SEM_ERR, true);
            }

            Pause();
        }

        static List<ProcMemInfo> CaptureProcessMemorySnapshot()
        {
            List<ProcMemInfo> list = new List<ProcMemInfo>();
            Process[] raw;
            try { raw = Process.GetProcesses(); }
            catch { return list; }

            for (int i = 0; i < raw.Length; i++)
            {
                using (Process p = raw[i])
                {
                    try
                    {
                        list.Add(new ProcMemInfo
                        {
                            Name = p.ProcessName,
                            Bytes = p.WorkingSet64
                        });
                    }
                    catch { }
                }
            }
            list.Sort(delegate(ProcMemInfo a, ProcMemInfo b) { return b.Bytes.CompareTo(a.Bytes); });
            return list;
        }

        static bool TryParseDmtf(object val, out DateTime dt)
        {
            dt = DateTime.MinValue;
            if (val == null) return false;
            try
            {
                dt = ManagementDateTimeConverter.ToDateTime(val.ToString());
                return true;
            }
            catch { return false; }
        }

        static void AppendStartupKey(StringBuilder sb, RegistryHive hive, string sub, string tag)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        sb.AppendLine(string.Format("  [{0}] {1} = {2}", tag, name, k.GetValue(name)));
                    }
                }
            }
            catch { }
        }

        // ==================== [4] DISM И SFC ====================
        static void MenuDismSfc()
        {
            UiCore.BeginScreen("ПРОВЕРКА ЦЕЛОСТНОСТИ WINDOWS (DISM + SFC)");
            UiCore.WriteLine("  Этап 1: DISM /RestoreHealth — чинит хранилище компонентов Windows.", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("  Этап 2: SFC /scannow        — проверяет и восстанавливает системные файлы.", UiCore.TEXT_PRIMARY, false);

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("КОГДА ЗАПУСКАТЬ", Accent, "Выбери [ Да ], если Windows подтормаживает, вылетают ошибки, синие экраны или не ставятся обновления."));
            tips.Add(MakeTip("ВРЕМЯ", ConsoleColor.Yellow, "Проверка займёт 5-10 минут и требует интернет. Пауза полоски на 62.3% \u2014 это норма, просто подожди."));
            tips.Add(MakeTip("ЕСЛИ ВСЁ ОК", ConsoleColor.Green, "Если система работает стабильно \u2014 просто так гонять проверку не нужно, выбери [ Нет ] (Enter или Esc)."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            if (!UiCore.PromptConfirm("Запустить DISM + SFC сейчас?", false, false))
            {
                SessionLog.Info("DISM_SFC", "Проверка DISM + SFC отменена пользователем");
                return;
            }

            SessionLog.Info("DISM_SFC", "Запуск проверки целостности Windows (DISM + SFC)");

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  --- Этап 1/2: DISM /RestoreHealth ---", UiCore.CurrentTheme.Accent, true);
            int dismCode = RunLive(ExeDism, "/Online /Cleanup-Image /RestoreHealth");
            if (dismCode == 0) SessionLog.Info("DISM_SFC", "DISM /RestoreHealth завершён, код=0");
            else SessionLog.Warn("DISM_SFC", "DISM /RestoreHealth завершён, код=" + dismCode);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  --- Этап 2/2: SFC /scannow ---", UiCore.CurrentTheme.Accent, true);
            int sfcCode = RunLive(ExeSfc, "/scannow");
            if (sfcCode == 0) SessionLog.Info("DISM_SFC", "SFC /scannow завершён, код=0");
            else SessionLog.Warn("DISM_SFC", "SFC /scannow завершён, код=" + sfcCode);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Проверка целостности завершена.", UiCore.SEM_OK, true);
            Pause();
        }
    }
}
