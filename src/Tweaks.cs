using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace DerrtyOptimizer
{
    class DirEntry
    {
        public string Path;
        public int Depth;
        public bool ChildrenQueued;

        public DirEntry(string path, int depth)
        {
            Path = path;
            Depth = depth;
            ChildrenQueued = false;
        }
    }

    class StartupItem
    {
        public int Index;
        public string Name;
        public string Command;
        public string SourceTag;
        public RegistryHive ApprovedHive;
        public string ApprovedSubKey;
        public string ApprovedValueName;
        public bool IsEnabled;
        public bool IsSystem;
    }

    class MsiDevice
    {
        public int Index;
        public string InstanceId;
        public string Name;
        public string PnpClass;
        public string Service;
        public string Category;
        public int CategoryOrder;
        public bool MsiBranchExists;
        public bool HasMsiValue;
        public int MsiValue;
        public bool MsiValueUnsupported;
        public bool MsiReadError;
        public bool HasPriority;
        public int Priority;
        public bool PriorityUnsupported;
        public bool PriorityReadError;
        public bool HasDevicePolicy;
        public int DevicePolicy;
        public bool DevicePolicyUnsupported;
        public bool HasAffinityMask;
        public ulong AffinityMask;
        public bool AffinityMaskUnsupported;
        public bool AffinityReadError;
        public bool IsCritical;
        public bool IsStorageCritical;
    }

    class NicAdapterInfo
    {
        public int Index;
        public string Name;
        public string Description;
        public string Id;
        public bool IsWifi;
        public long SpeedBps;
        public string DriverSubKey;
        public string DriverIdx;
        public string TcpInterfaceSubKey;
    }

    class NicParamState
    {
        public string ParamName;
        public string ShortDesc;
        public bool NdiExists;
        public bool HasEnum;
        public bool SupportsZero;
        public bool SupportsOne;
        public bool HasRegValue;
        public string RawValue;
        public string DefaultValue;
    }

    class TcpNagleState
    {
        public bool BranchExists;
        public bool HasAckFreq;
        public int AckFreq;
        public bool HasNoDelay;
        public int NoDelay;
    }

    class WatchdogConfig
    {
        public bool SkipCore0;
        public List<string> Games;

        public WatchdogConfig()
        {
            SkipCore0 = false;
            Games = new List<string>();
        }
    }

    class WatchdogRow
    {
        public string GameName;
        public int Pid;
        public bool IsRunning;
        public string PriorityText;
        public string CoresText;
        public string RamText;
        public string StatusText;
        public Rgb StatusColor;
    }

    class RunningGameTarget
    {
        public int Index;
        public string ProcessName;
        public int Pid;
        public string ExePath;
        public bool PathAccessDenied;
        public bool FsoDisabled;
    }

    enum OpOutcome
    {
        Ok,
        Skipped,
        Error
    }

    class TempFolderStats
    {
        public string Label;
        public string Path;
        public bool Available;
        public string UnavailableReason;
        public int CandidateFiles;
        public long CandidateBytes;
        public int DeletedFiles;
        public long FreedBytes;
        public int SkippedFresh;
        public int SkippedReparse;
        public int SkippedInUse;
        public int AccessErrors;

        public int TotalSkipped
        {
            get { return SkippedFresh + SkippedReparse + SkippedInUse; }
        }
    }

    partial class Program
    {
        // ==================== [1] ВЫБОР РЕЖИМА ОПТИМИЗАЦИИ ====================
        static void MenuOptimizationModes()
        {
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";
            UiTheme theme = UiCore.CurrentTheme;
            string statusMsg = "";
            Rgb statusCol = UiCore.SEM_ERR;

            while (true)
            {
                StringBuilder sb = new StringBuilder(4096);
                UiCore.BeginFrame(sb, 12, false);

                UiCore.AppendHudTop(sb, theme, "РЕЖИМЫ ОПТИМИЗАЦИИ // " + devTag);
                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " + UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) +
                    "ВЫБЕРИ ПРОФИЛЬ АУДИТА И ОПТИМИЗАЦИИ WINDOWS" + UiCore.Normal());
                UiCore.AppendPanelEmpty(sb, theme);

                UiCore.AppendHalfCardPair(
                    sb, theme,
                    "1", "BASELINE", "", false,
                    "Базовая очистка ОС",
                    "Реклама, GameDVR, эффекты",
                    "2", "PRO GAMING", "РЕКОМ.", true,
                    "Безопасный игровой профиль",
                    IsLaptop ? "Game Mode + меню Turbo Boost" : "AC питание, Game Mode, твики");

                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendHudBottom(sb, theme, "0", "Назад в главное меню", devTag);
                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!IsLaptop)
                {
                    tips.Add(MakeTip("ДЛЯ ИГР", Accent, "Выбирай [2] PRO GAMING — базовые игровые параметры Windows (питание AC, Game Mode, GameDVR, отключение рекламы и Fast Startup)."));
                    tips.Add(MakeTip("ДЛЯ УЧЁБЫ / РАБОТЫ", ConsoleColor.Cyan, "Если почти не играешь — хватит [1] BASELINE. Уберёт рекламу Windows, фоновую запись, прозрачность и системные подсказки."));
                    if (HasModernStandby)
                    {
                        tips.Add(MakeTip("MODERN STANDBY", ConsoleColor.Yellow, "На системе обнаружен Modern Standby (S0ix) — сон USB и PCIe ASPM автоматически защищены и меняться не будут."));
                    }
                    else
                    {
                        tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "HAGS не форсируется, системные службы не отключаются. Перед правками создаётся защищённый бэкап (откат в [10])."));
                    }
                }
                else
                {
                    tips.Add(MakeTip("ДЛЯ ИГР ОТ СЕТИ", Accent, "Выбирай [2] PRO GAMING — настраивает Game Mode, GameDVR, убирает рекламу/прозрачность и открывает меню Turbo Boost в [9]."));
                    tips.Add(MakeTip("ЗАЩИТА НОУТБУКА", ConsoleColor.Green, "Сон USB, PCIe ASPM (Modern Standby S0ix) и режим от батареи (DC) не трогаются — NVMe и батарея под защитой."));
                    tips.Add(MakeTip("ДЛЯ РАБОТЫ", ConsoleColor.Cyan, "Для тихой повседневной работы без игр выбери [1] BASELINE."));
                }
                DrawAdviceBox("ЧТО ВЫБРАТЬ", tips);

                if (statusMsg.Length > 0)
                {
                    UiCore.WriteLine("  " + statusMsg, statusCol, false);
                }

                UiCore.WritePrompt("Выбор [0-2] | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "0")
                {
                    return;
                }
                if (ch.Length == 0)
                {
                    statusMsg = "";
                    continue;
                }
                if (ch == "1")
                {
                    if (!RunOptimizationProfile(false))
                    {
                        statusMsg = "Отменено. Ничего не изменено.";
                        statusCol = UiCore.TEXT_SECONDARY;
                    }
                    else
                    {
                        statusMsg = "";
                    }
                }
                else if (ch == "2")
                {
                    if (!RunOptimizationProfile(true))
                    {
                        statusMsg = "Отменено. Ничего не изменено.";
                        statusCol = UiCore.TEXT_SECONDARY;
                    }
                    else
                    {
                        statusMsg = "";
                    }
                }
                else
                {
                    statusMsg = "Неверный ввод. Введи 1, 2 или 0 (Esc \u2014 назад).";
                    statusCol = UiCore.SEM_ERR;
                }
            }
        }

        static bool RunOptimizationProfile(bool isProGaming)
        {
            string profileName = isProGaming ? "PRO GAMING" : "BASELINE";
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";

            UiCore.BeginScreen("АУДИТ: " + profileName + "  //  " + devTag);
            UiCore.WriteLine("  Сканирую параметры системы...", UiCore.TEXT_SECONDARY, false);

            List<CheckItem> checks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int score = PrintAuditResults(checks);
            SessionLog.Info("OPT", string.Format("Аудит {0} ({1}): {2}/{3}", profileName, devTag, score, checks.Count));

            if (isProGaming) CheckExtraWarnings();

            if (score == checks.Count)
            {
                List<AdviceItem> doneTips = new List<AdviceItem>();
                doneTips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "В режиме " + profileName + " все проверенные параметры уже настроены — менять ничего не нужно."));
                if (isProGaming && IsLaptop)
                {
                    doneTips.Add(MakeTip("НАГРЕВ", Accent, "Для контроля температуры ЦП под нагрузкой режим Turbo Boost настраивается в пункте [9]."));
                }
                DrawAdviceBox("СОВЕТ", doneTips);

                if (!isProGaming)
                {
                    OfferQuickTempClean();
                }

                Pause();
                return true;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Будут применены следующие безопасные правки:", UiCore.CurrentTheme.Accent, true);
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    UiCore.WriteLine("    \u2022 " + UiCore.TruncatePlain(checks[i].FixDescription, 74), UiCore.TEXT_PRIMARY, false);
                }
            }

            List<AdviceItem> applyTips = new List<AdviceItem>();
            applyTips.Add(MakeTip("ЧТО НАЖАТЬ", ConsoleColor.Green, "Выбери [ Да ] (1/Y/Д) для применения. Программа сама сохранит исходное состояние в защищённый бэкап (откат в пункте [10])."));
            if (IsLaptopProtected() || HasModernStandby)
            {
                applyTips.Add(MakeTip("ЗАЩИТА СНА", ConsoleColor.Yellow, "Modern Standby (PCIe ASPM / USB) и параметры от батареи (DC) не затрагиваются."));
            }
            if (isProGaming && DetectedLaptop && ForceDesktopOverride)
            {
                applyTips.Add(MakeTip("ВНИМАНИЕ", ConsoleColor.Yellow, "Обнаружен ноутбук, но выбран режим DESKTOP \u2014 настройки ПК применяются по твоему выбору."));
            }
            DrawAdviceBox("СОВЕТ", applyTips);

            if (!UiCore.PromptConfirm("Применить режим " + profileName + "?", false, false))
            {
                SessionLog.Info("OPT", "Применение профиля " + profileName + " отменено пользователем");
                return false;
            }

            string bErr;
            if (!EnsureBackupWithAclPrompt(out bErr))
            {
                SessionLog.Error("OPT", "Остановка " + profileName + ": ошибка бэкапа (" + bErr + ")");
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  " + UiCore.TruncatePlain("Остановка: не удалось создать или проверить бэкап (" + bErr + ").", 78), UiCore.SEM_ERR, true);
                Pause();
                return true;
            }
            UiCore.WriteEmptyLine();
            UiCore.WriteLine(UiCore.TruncatePlain("  Резервная копия проверена: " + BackupPath, 80), UiCore.TEXT_SECONDARY, false);

            checks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();

            int appliedOk = 0;
            int skippedCount = 0;
            int errorCount = 0;
            List<string> failedSteps = new List<string>();
            bool needsReboot = false;
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Применяю настройки...", UiCore.TEXT_PRIMARY, false);
            SessionLog.Info("OPT", "Применение профиля " + profileName + " (" + devTag + ")");
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                for (int i = 0; i < checks.Count; i++)
                {
                    if (!checks[i].Passed && checks[i].ApplyFix != null)
                    {
                        try
                        {
                            checks[i].ApplyFix();
                            if (checks[i].NeedsReboot) needsReboot = true;
                            appliedOk++;
                            SessionLog.Info("OPT", "[OK] " + checks[i].Name);
                            UiCore.WriteLine("    [OK] " + UiCore.TruncatePlain(checks[i].Name, 71), UiCore.SEM_OK, false);
                        }
                        catch (Exception ex)
                        {
                            errorCount++;
                            string errMsg = (ex.Message ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                            failedSteps.Add(checks[i].Name + ": " + errMsg);
                            SessionLog.Error("OPT", "[ERR] " + checks[i].Name, ex);
                            UiCore.WriteLine("    [ERR] " + UiCore.TruncatePlain(checks[i].Name + ": " + errMsg, 70), UiCore.SEM_ERR, false);
                        }
                    }
                    else
                    {
                        skippedCount++;
                    }
                }

                Guid curScheme;
                if (TryGetActiveSchemeGuid(out curScheme))
                {
                    TryApplyActiveScheme(curScheme);
                }
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Повторная проверка системы...", UiCore.TEXT_SECONDARY, false);
            List<CheckItem> afterChecks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int newScore = 0;
            for (int i = 0; i < afterChecks.Count; i++)
            {
                if (afterChecks[i].Passed) newScore++;
            }

            Rgb resBorderCol = (errorCount == 0) ? UiCore.SEM_OK : ((appliedOk > 0) ? UiCore.SEM_WARN : UiCore.SEM_ERR);
            string resMsg = (errorCount == 0)
                ? (isProGaming ? "Игровой профиль применён." : "Базовый профиль применён.")
                : string.Format("Применение завершено с ошибками ({0}).", errorCount);

            UiCore.DrawResultBox("ИТОГ ОПТИМИЗАЦИИ", new string[]
            {
                UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("РЕЗУЛЬТАТ ({0}):  {1} / {2}", profileName, newScore, afterChecks.Count) + UiCore.Normal(),
                UiCore.Fg(resBorderCol) + resMsg
            }, resBorderCol);

            UiCore.WriteEmptyLine();
            UiCore.WriteOperationSummary("Итог профиля", appliedOk, skippedCount, errorCount);
            if (failedSteps.Count > 0)
            {
                UiCore.WriteLine("  Неудавшиеся шаги:", UiCore.SEM_ERR, true);
                for (int i = 0; i < failedSteps.Count; i++)
                {
                    UiCore.WriteLine("    \u2022 " + UiCore.TruncatePlain(failedSteps[i], 74), UiCore.SEM_ERR, false);
                }
            }

            string optLogSummary = string.Format(
                "Итог {0} ({1}): балл {2}/{3}, успешно={4}, пропущено={5}, ошибок={6}, reboot={7}",
                profileName, devTag, newScore, afterChecks.Count, appliedOk, skippedCount, errorCount, needsReboot ? "Да" : "Нет");
            if (errorCount > 0) SessionLog.Warn("OPT", optLogSummary);
            else SessionLog.Info("OPT", optLogSummary);

            List<AdviceItem> postTips = new List<AdviceItem>();
            if (needsReboot)
            {
                postTips.Add(MakeTip("ПЕРЕЗАГРУЗКА", ConsoleColor.Yellow, "Перезагрузи компьютер один раз, чтобы все новые настройки вступили в силу."));
            }
            if (isProGaming && IsLaptop)
            {
                postTips.Add(MakeTip("НАГРЕВ", Accent, "Режим Turbo Boost при необходимости регулируется в пункте [9]."));
            }
            if (postTips.Count > 0)
            {
                DrawAdviceBox("ЧТО СДЕЛАТЬ ДАЛЬШЕ", postTips);
            }

            if (!isProGaming)
            {
                OfferQuickTempClean();
            }

            Pause();
            return true;
        }

        static void OfferQuickTempClean()
        {
            DateTime cutoff = DateTime.UtcNow.AddHours(-24);
            string userTemp = GetUserTempDirCandidate();
            TempFolderStats userScan = ScanOrCleanTempFolder(userTemp, "%LOCALAPPDATA%\\Temp", cutoff, true);
            TempFolderStats winScan = ScanOrCleanTempFolder(WindowsTempDir, "%WINDIR%\\Temp", cutoff, true);

            int candFiles = userScan.CandidateFiles + winScan.CandidateFiles;
            long candBytes = userScan.CandidateBytes + winScan.CandidateBytes;
            int scanSkipped = userScan.TotalSkipped + winScan.TotalSkipped;
            int scanErrors = userScan.AccessErrors + winScan.AccessErrors;

            SessionLog.Info("TEMP", string.Format(
                "Быстрая проверка Temp (dry-run): к удалению={0} ф. ({1}), пропущено={2}, ошибок={3}",
                candFiles, FormatBytesSize(candBytes), scanSkipped, scanErrors));

            if (candFiles == 0)
            {
                return;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine(UiCore.TruncatePlain(
                string.Format("  Найдено старых временных файлов (>24 ч.): {0} ф., {1} (пропущено: {2}).",
                    candFiles, FormatBytesSize(candBytes), scanSkipped), 80), UiCore.TEXT_SECONDARY, false);

            if (UiCore.PromptConfirm(string.Format("Очистить {0} ф. ({1}) в Temp?", candFiles, FormatBytesSize(candBytes)), false, false))
            {
                TempFolderStats userClean = ScanOrCleanTempFolder(userTemp, "%LOCALAPPDATA%\\Temp", cutoff, false);
                TempFolderStats winClean = ScanOrCleanTempFolder(WindowsTempDir, "%WINDIR%\\Temp", cutoff, false);

                int deletedFiles = userClean.DeletedFiles + winClean.DeletedFiles;
                long freedBytes = userClean.FreedBytes + winClean.FreedBytes;
                int skippedTotal = userClean.TotalSkipped + winClean.TotalSkipped;
                int accessErrors = userClean.AccessErrors + winClean.AccessErrors;

                UiCore.WriteLine(string.Format("  Очищено файлов: {0}, освобождено: {1}.", deletedFiles, FormatBytesSize(freedBytes)),
                    (accessErrors == 0) ? UiCore.SEM_OK : UiCore.SEM_WARN, false);
                UiCore.WriteOperationSummary("Итог очистки", deletedFiles, skippedTotal, accessErrors);

                string qLog = string.Format(
                    "Быстрая очистка Temp завершена: удалено={0}, освобождено={1}, пропущено={2}, ошибок={3}",
                    deletedFiles, FormatBytesSize(freedBytes), skippedTotal, accessErrors);
                if (accessErrors > 0) SessionLog.Warn("TEMP", qLog);
                else SessionLog.Info("TEMP", qLog);
            }
            else
            {
                SessionLog.Info("TEMP", "Быстрая очистка Temp отклонена пользователем");
            }
        }

        // --- РЕЖИМ 1: BASELINE (5 проверенных пунктов) ---
        static List<CheckItem> RunBaselineChecks()
        {
            List<CheckItem> list = new List<CheckItem>();
            Guid scheme;
            bool hasScheme = TryGetActiveSchemeGuid(out scheme);

            uint hddVal = 0;
            bool hddOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hddVal);
            list.Add(new CheckItem
            {
                Name = "Отключение дисков (от сети)",
                Passed = (!hddOk || hddVal == 0),
                CurrentState = (!hddOk ? "Недоступно (пропуск)" : (hddVal == 0 ? "Никогда" : (hddVal + " сек."))),
                FixDescription = "Выставить отключение дисков на «Никогда» при работе от сети",
                ApplyFix = hddOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_HDD, GUID_SET_HDD, 0); } : null
            });

            int gdvr1 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 1);
            int gdvr2 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
            list.Add(new CheckItem
            {
                Name = "Фоновая запись Xbox GameDVR",
                Passed = (gdvr1 == 0 && gdvr2 == 0),
                CurrentState = (gdvr1 == 0 && gdvr2 == 0 ? "Отключена" : "Активна"),
                FixDescription = "Отключить фоновую запись экрана Xbox GameDVR",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
                }
            });

            int transp = GetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 1);
            list.Add(new CheckItem
            {
                Name = "Эффекты прозрачности интерфейса",
                Passed = (transp == 0),
                CurrentState = (transp == 0 ? "Отключены" : "Включены"),
                FixDescription = "Отключить прозрачность окон Windows (применяется сразу)",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 0);
                    NotifyThemeChanged();
                }
            });

            bool cdmClean = AreCdmSuggestionsDisabled();
            list.Add(new CheckItem
            {
                Name = "Рекомендации и реклама в Windows",
                Passed = cdmClean,
                CurrentState = (cdmClean ? "Отключены" : "Включены"),
                FixDescription = "Убрать рекламные предложения и советы в меню Пуск и Параметрах",
                ApplyFix = delegate { DisableCdmSuggestions(); }
            });

            int adId = GetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 1);
            int tailored = GetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 1);
            list.Add(new CheckItem
            {
                Name = "Рекламный ID и персонализация",
                Passed = (adId == 0 && tailored == 0),
                CurrentState = (adId == 0 && tailored == 0 ? "Отключены" : "Активны"),
                FixDescription = "Отключить рекламный ID и персонализацию на основе диагностики",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                }
            });

            return list;
        }

        // --- РЕЖИМ 2: PRO GAMING (только 100% проверенные твики, без HAGS/MMCSS) ---
        static List<CheckItem> RunProGamingChecks()
        {
            List<CheckItem> list = new List<CheckItem>();
            Guid scheme;
            bool hasScheme = TryGetActiveSchemeGuid(out scheme);

            // USB и PCIe ASPM трогаем только на настольном ПК без Modern Standby (S0ix)
            if (!IsLaptopProtected() && !HasModernStandby)
            {
                uint usbVal = 0;
                bool usbOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_USB, GUID_SET_USB, true, out usbVal);
                list.Add(new CheckItem
                {
                    Name = "Сон USB-портов (ПК от сети)",
                    Passed = (!usbOk || usbVal == 0),
                    CurrentState = (!usbOk ? "Недоступно (пропуск)" : (usbVal == 0 ? "Отключён" : "Включён")),
                    FixDescription = "Отключить сон USB-портов (убирает задержку пробуждения периферии)",
                    ApplyFix = usbOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_USB, GUID_SET_USB, 0); } : null
                });

                uint pcieVal = 0;
                bool pcieOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, true, out pcieVal);
                list.Add(new CheckItem
                {
                    Name = "Энергосбережение PCIe (ПК от сети)",
                    Passed = (!pcieOk || pcieVal == 0),
                    CurrentState = (!pcieOk ? "Недоступно (пропуск)" : (pcieVal == 0 ? "Отключено" : "Включено")),
                    FixDescription = "Отключить энергосбережение шины PCIe ASPM на настольном ПК",
                    ApplyFix = pcieOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, 0); } : null
                });
            }

            uint hddVal = 0;
            bool hddOk = hasScheme && TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hddVal);
            list.Add(new CheckItem
            {
                Name = "Отключение дисков (от сети)",
                Passed = (!hddOk || hddVal == 0),
                CurrentState = (!hddOk ? "Недоступно (пропуск)" : (hddVal == 0 ? "Никогда" : (hddVal + " сек."))),
                FixDescription = "Выставить отключение дисков на «Никогда» при работе от сети",
                ApplyFix = hddOk ? (Action)delegate { WritePowerAcOrThrow(scheme, GUID_SUB_HDD, GUID_SET_HDD, 0); } : null
            });

            int gmode = GetRegInt(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled", 1);
            list.Add(new CheckItem
            {
                Name = "Игровой режим Windows (Game Mode)",
                Passed = (gmode == 1),
                CurrentState = (gmode == 1 ? "Включён" : "Отключён"),
                FixDescription = "Включить штатный Игровой режим Windows",
                ApplyFix = delegate { SetRegInt(RegistryHive.CurrentUser, REG_GAMEBAR, "AutoGameModeEnabled", 1); }
            });

            int gdvr1 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 1);
            int gdvr2 = GetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
            list.Add(new CheckItem
            {
                Name = "Фоновая запись Xbox GameDVR",
                Passed = (gdvr1 == 0 && gdvr2 == 0),
                CurrentState = (gdvr1 == 0 && gdvr2 == 0 ? "Отключена" : "Активна"),
                FixDescription = "Отключить фоновую запись игр Xbox GameDVR",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR1, "GameDVR_Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_GDVR2, "AppCaptureEnabled", 0);
                }
            });

            int transp = GetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 1);
            bool cdmClean = AreCdmSuggestionsDisabled();
            int adId = GetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 1);
            int tailored = GetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 1);
            bool uiClean = (transp == 0 && cdmClean && adId == 0 && tailored == 0);
            list.Add(new CheckItem
            {
                Name = "Прозрачность и реклама Windows",
                Passed = uiClean,
                CurrentState = (uiClean ? "Отключены" : "Частично активны"),
                FixDescription = "Отключить прозрачность окон, рекламные советы и рекламный ID Windows",
                ApplyFix = delegate
                {
                    SetRegInt(RegistryHive.CurrentUser, REG_PERS, "EnableTransparency", 0);
                    DisableCdmSuggestions();
                    SetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 0);
                    SetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 0);
                    NotifyThemeChanged();
                }
            });

            if (!IsLaptopProtected())
            {
                int fboot = GetRegInt(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled", 0);
                list.Add(new CheckItem
                {
                    Name = "Быстрый запуск (Fast Startup)",
                    Passed = (fboot == 0),
                    CurrentState = (fboot == 0 ? "Отключён" : "Включён"),
                    FixDescription = "Отключить «Быстрый запуск» для чистой перезагрузки ядра и драйверов",
                    NeedsReboot = true,
                    ApplyFix = delegate { SetRegInt(RegistryHive.LocalMachine, REG_FBOOT, "HiberbootEnabled", 0); }
                });
            }
            else
            {
                bool unhidden = IsBoostSettingUnhidden();
                list.Add(new CheckItem
                {
                    Name = "Меню режима буста ЦП (ноутбук)",
                    Passed = unhidden,
                    CurrentState = (unhidden ? "Открыто" : "Скрыто Windows"),
                    FixDescription = "Раскрыть скрытую настройку Turbo Boost (Win32 API, управление в [9])",
                    ApplyFix = delegate { UnhideBoostSettingOrThrow(); }
                });
            }

            return list;
        }

        static void UnhideBoostSettingOrThrow()
        {
            Guid sub = GUID_SUB_CPU;
            Guid set = GUID_SET_BOOST;
            uint curAttrs = PowerReadSettingAttributes(IntPtr.Zero, ref set);
            uint newAttrs = (curAttrs & ~POWER_ATTRIBUTE_HIDE) | POWER_ATTRIBUTE_SHOW_AOAC;
            uint err = PowerWriteSettingAttributes(ref sub, ref set, newAttrs);
            if (err != 0)
            {
                throw new InvalidOperationException("PowerWriteSettingAttributes вернул код ошибки " + err);
            }
        }

        static void NotifyThemeChanged()
        {
            try
            {
                UIntPtr res;
                SendMessageTimeout(new IntPtr(0xffff), 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 1000, out res);
            }
            catch { }
        }

        static bool AreCdmSuggestionsDisabled()
        {
            for (int i = 0; i < CdmKeys.Length; i++)
            {
                if (GetRegInt(RegistryHive.CurrentUser, REG_CDM, CdmKeys[i], 1) != 0)
                    return false;
            }
            return true;
        }

        static void DisableCdmSuggestions()
        {
            for (int i = 0; i < CdmKeys.Length; i++)
            {
                SetRegInt(RegistryHive.CurrentUser, REG_CDM, CdmKeys[i], 0);
            }
        }

        // ==================== [5] ОЧИСТКА TEMP ====================
        static string FormatBytesSize(long bytes)
        {
            if (bytes <= 0L) return "0.0 МБ";
            if (bytes >= 1073741824L)
            {
                return string.Format("{0:F2} ГБ", bytes / 1073741824.0);
            }
            if (bytes >= 1048576L)
            {
                return string.Format("{0:F1} МБ", bytes / 1048576.0);
            }
            if (bytes >= 1024L)
            {
                return string.Format("{0:F1} КБ", bytes / 1024.0);
            }
            return string.Format("{0} Б", bytes);
        }

        static string FormatTempScanRow(TempFolderStats s)
        {
            string lbl = PadFixed(s.Label, 19);
            if (!s.Available)
            {
                string reason = (s.UnavailableReason ?? "").Trim();
                if (reason.Length == 0 || reason.Equals("недоступна", StringComparison.OrdinalIgnoreCase))
                {
                    return UiCore.TruncatePlain("    " + lbl + " " + UiCore.CH_ARROW + " недоступна", 80);
                }
                return UiCore.TruncatePlain("    " + lbl + " " + UiCore.CH_ARROW + " недоступна (" + reason + ")", 80);
            }
            string errPart = (s.AccessErrors > 0) ? string.Format(", недост.: {0}", s.AccessErrors) : "";
            string line = string.Format("    {0} {1} {2} ф. ({3}) | проп.: {4}{5}",
                lbl, UiCore.CH_ARROW, s.CandidateFiles, FormatBytesSize(s.CandidateBytes), s.TotalSkipped, errPart);
            return UiCore.TruncatePlain(line, 80);
        }

        static void MenuTempCleaner()
        {
            UiCore.BeginScreen("БЕЗОПАСНАЯ ОЧИСТКА ВРЕМЕННЫХ ФАЙЛОВ");
            string userTemp = GetUserTempDirCandidate();
            string userTempDisp = string.IsNullOrEmpty(userTemp) ? "(недоступна)" : UiCore.TruncatePlain(userTemp, 71);
            UiCore.WriteLine("  Папки: " + userTempDisp, UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("         " + UiCore.TruncatePlain(WindowsTempDir, 71), UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("  Фильтр: только файлы старше 24 ч. (создание и изменение), без Junction.", UiCore.TEXT_SECONDARY, false);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Предпросмотр очистки (dry-run, без удаления):", UiCore.CurrentTheme.Accent, true);

            DateTime cutoff = DateTime.UtcNow.AddHours(-24);
            TempFolderStats userScan = ScanOrCleanTempFolder(userTemp, "%LOCALAPPDATA%\\Temp", cutoff, true);
            TempFolderStats winScan = ScanOrCleanTempFolder(WindowsTempDir, "%WINDIR%\\Temp", cutoff, true);

            int totalCandFiles = userScan.CandidateFiles + winScan.CandidateFiles;
            long totalCandBytes = userScan.CandidateBytes + winScan.CandidateBytes;
            int totalScanFresh = userScan.SkippedFresh + winScan.SkippedFresh;
            int totalScanReparse = userScan.SkippedReparse + winScan.SkippedReparse;
            int totalScanInUse = userScan.SkippedInUse + winScan.SkippedInUse;
            int totalScanSkipped = userScan.TotalSkipped + winScan.TotalSkipped;
            int totalScanErrors = userScan.AccessErrors + winScan.AccessErrors;

            UiCore.WriteLine(FormatTempScanRow(userScan), userScan.Available ? UiCore.TEXT_PRIMARY : UiCore.SEM_WARN, false);
            UiCore.WriteLine(FormatTempScanRow(winScan), winScan.Available ? UiCore.TEXT_PRIMARY : UiCore.SEM_WARN, false);

            string totalErrPart = (totalScanErrors > 0) ? string.Format(", недост.: {0}", totalScanErrors) : "";
            string totalLine = UiCore.TruncatePlain(string.Format("    {0} {1} {2} ф. ({3}) | проп.: {4}{5}",
                PadFixed("ИТОГО", 19), UiCore.CH_ARROW, totalCandFiles, FormatBytesSize(totalCandBytes), totalScanSkipped, totalErrPart), 80);
            UiCore.WriteLine(totalLine, (totalCandFiles > 0) ? UiCore.CurrentTheme.Accent : UiCore.SEM_OK, true);

            if (totalScanSkipped > 0 || totalScanErrors > 0)
            {
                string detailLine = UiCore.TruncatePlain(string.Format(
                    "    Пропущено: свежих <=24 ч.: {0}, ссылок: {1}{2}; недоступно: {3}",
                    totalScanFresh,
                    totalScanReparse,
                    (totalScanInUse > 0 ? (", занято: " + totalScanInUse) : ""),
                    totalScanErrors), 80);
                UiCore.WriteLine(detailLine, UiCore.TEXT_SECONDARY, false);
            }

            SessionLog.Info("TEMP", string.Format(
                "Dry-run Temp: к удалению={0} ф. ({1}), свежие={2}, ссылки={3}, занято={4}, недоступно={5}",
                totalCandFiles, FormatBytesSize(totalCandBytes), totalScanFresh, totalScanReparse, totalScanInUse, totalScanErrors));

            if (totalCandFiles == 0)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Удалять нечего (свежие файлы <=24 ч. не трогаем).", UiCore.SEM_OK, true);
                Pause();
                return;
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("ЧТО УДАЛИТСЯ", ConsoleColor.Green, "Только старые временные файлы Windows. Игры, кэш шейдеров, свежие установщики и личные файлы не затрагиваются."));
            tips.Add(MakeTip("КОГДА ЧИСТИТЬ", Accent, "Запускай раз в 2-4 недели. Перед подтверждением лучше закрыть браузер и игры, чтобы очистилось больше файлов."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            if (!UiCore.PromptConfirm("Начать очистку?", false, false))
            {
                SessionLog.Info("TEMP", "Очистка Temp отменена пользователем");
                return;
            }

            TempFolderStats userClean = ScanOrCleanTempFolder(userTemp, "%LOCALAPPDATA%\\Temp", cutoff, false);
            TempFolderStats winClean = ScanOrCleanTempFolder(WindowsTempDir, "%WINDIR%\\Temp", cutoff, false);

            int deletedFiles = userClean.DeletedFiles + winClean.DeletedFiles;
            long freedBytes = userClean.FreedBytes + winClean.FreedBytes;
            int skippedFresh = userClean.SkippedFresh + winClean.SkippedFresh;
            int skippedReparse = userClean.SkippedReparse + winClean.SkippedReparse;
            int skippedInUse = userClean.SkippedInUse + winClean.SkippedInUse;
            int skippedTotal = userClean.TotalSkipped + winClean.TotalSkipped;
            int accessErrors = userClean.AccessErrors + winClean.AccessErrors;

            UiCore.WriteEmptyLine();
            UiCore.WriteLine(
                string.Format("  Очистка завершена. Удалено файлов: {0}, освобождено: {1}.", deletedFiles, FormatBytesSize(freedBytes)),
                (accessErrors == 0) ? UiCore.SEM_OK : UiCore.SEM_WARN,
                true);
            UiCore.WriteOperationSummary("Итог очистки", deletedFiles, skippedTotal, accessErrors);

            if (skippedTotal > 0 || accessErrors > 0)
            {
                string cleanDetail = UiCore.TruncatePlain(string.Format(
                    "  Детали: свежих <=24 ч.: {0}, занято: {1}, ссылок: {2}, ошибок доступа: {3}.",
                    skippedFresh, skippedInUse, skippedReparse, accessErrors), 80);
                UiCore.WriteLine(cleanDetail, UiCore.TEXT_SECONDARY, false);
            }

            string cleanLog = string.Format(
                "Очистка Temp завершена: удалено={0}, освобождено={1}, пропущено={2} (свежие={3}, занято={4}, ссылки={5}), ошибок доступа={6}",
                deletedFiles, FormatBytesSize(freedBytes), skippedTotal, skippedFresh, skippedInUse, skippedReparse, accessErrors);
            if (accessErrors > 0) SessionLog.Warn("TEMP", cleanLog);
            else SessionLog.Info("TEMP", cleanLog);

            Pause();
        }

        static string GetUserTempDirCandidate()
        {
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(localApp)) return null;
                return Path.Combine(localApp, "Temp");
            }
            catch { return null; }
        }

        static string GetSafeUserTempDir()
        {
            try
            {
                string tempDir = GetUserTempDirCandidate();
                if (string.IsNullOrEmpty(tempDir)) return null;
                if (!Directory.Exists(tempDir)) return null;
                if (HasReparsePointInPath(tempDir)) return null;
                return tempDir;
            }
            catch { return null; }
        }

        internal static bool HasReparsePointInPath(string fullPath)
        {
            try
            {
                string cur = Path.GetFullPath(fullPath);
                string root = Path.GetPathRoot(cur);
                while (!string.IsNullOrEmpty(cur) && !cur.Equals(root, StringComparison.OrdinalIgnoreCase))
                {
                    if (Directory.Exists(cur) || File.Exists(cur))
                    {
                        if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0)
                            return true;
                    }
                    cur = Path.GetDirectoryName(cur);
                }
                return false;
            }
            catch { return true; }
        }

        static TempFolderStats ScanOrCleanTempFolder(string rootPath, string label, DateTime cutoffUtc, bool dryRun)
        {
            TempFolderStats stats = new TempFolderStats();
            stats.Label = label ?? "";
            stats.Path = rootPath ?? "";
            stats.Available = false;
            stats.UnavailableReason = "недоступна";

            if (string.IsNullOrEmpty(rootPath) || !Path.IsPathRooted(rootPath))
            {
                return stats;
            }

            string fullRoot;
            try
            {
                fullRoot = Path.GetFullPath(rootPath);
            }
            catch
            {
                stats.UnavailableReason = "некорректный путь";
                return stats;
            }

            string driveRoot = Path.GetPathRoot(fullRoot);
            if (string.IsNullOrEmpty(driveRoot) ||
                fullRoot.TrimEnd('\\').Equals(driveRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                stats.UnavailableReason = "запрещённый корень";
                return stats;
            }
            if (!Directory.Exists(fullRoot))
            {
                stats.UnavailableReason = "не найдена";
                return stats;
            }
            if (HasReparsePointInPath(fullRoot))
            {
                stats.UnavailableReason = "ReparsePoint";
                stats.SkippedReparse++;
                return stats;
            }

            stats.Available = true;
            stats.UnavailableReason = "";

            const int MAX_DEPTH = 64;
            Stack<DirEntry> stack = new Stack<DirEntry>();
            stack.Push(new DirEntry(fullRoot, 0));

            while (stack.Count > 0)
            {
                DirEntry entry = stack.Pop();
                string curPath = entry.Path;

                if (!entry.ChildrenQueued)
                {
                    try
                    {
                        if ((File.GetAttributes(curPath) & FileAttributes.ReparsePoint) != 0)
                        {
                            stats.SkippedReparse++;
                            if (entry.Depth == 0)
                            {
                                stats.Available = false;
                                stats.UnavailableReason = "ReparsePoint";
                            }
                            continue;
                        }
                    }
                    catch (DirectoryNotFoundException)
                    {
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "не найдена";
                        }
                        continue;
                    }
                    catch (FileNotFoundException)
                    {
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "не найдена";
                        }
                        continue;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "нет доступа";
                        }
                        continue;
                    }
                    catch (SecurityException)
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "нет доступа";
                        }
                        continue;
                    }
                    catch (IOException)
                    {
                        stats.SkippedInUse++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "занята";
                        }
                        continue;
                    }
                    catch
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "ошибка чтения";
                        }
                        continue;
                    }

                    string[] files;
                    try
                    {
                        files = Directory.GetFiles(curPath);
                    }
                    catch (DirectoryNotFoundException)
                    {
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "не найдена";
                        }
                        continue;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "нет доступа";
                        }
                        continue;
                    }
                    catch (SecurityException)
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "нет доступа";
                        }
                        continue;
                    }
                    catch (IOException)
                    {
                        stats.SkippedInUse++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "занята";
                        }
                        continue;
                    }
                    catch
                    {
                        stats.AccessErrors++;
                        if (entry.Depth == 0)
                        {
                            stats.Available = false;
                            stats.UnavailableReason = "ошибка чтения";
                        }
                        continue;
                    }

                    bool abortedReparse = false;
                    for (int i = 0; i < files.Length; i++)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(files[i]);
                            FileAttributes attrs = fi.Attributes;
                            if ((attrs & FileAttributes.ReparsePoint) != 0)
                            {
                                stats.SkippedReparse++;
                                continue;
                            }
                            if (fi.LastWriteTimeUtc >= cutoffUtc || fi.CreationTimeUtc >= cutoffUtc)
                            {
                                stats.SkippedFresh++;
                                continue;
                            }

                            long len = fi.Length;
                            if (dryRun)
                            {
                                stats.CandidateFiles++;
                                stats.CandidateBytes += len;
                            }
                            else
                            {
                                if (HasReparsePointInPath(curPath))
                                {
                                    stats.SkippedReparse++;
                                    abortedReparse = true;
                                    break;
                                }
                                if ((attrs & FileAttributes.ReadOnly) != 0)
                                {
                                    fi.Attributes = attrs & ~FileAttributes.ReadOnly;
                                }
                                fi.Delete();
                                stats.FreedBytes += len;
                                stats.DeletedFiles++;
                            }
                        }
                        catch (FileNotFoundException)
                        {
                            // Файл уже исчез во время обхода
                        }
                        catch (DirectoryNotFoundException)
                        {
                            // Папка уже исчезла во время обхода
                        }
                        catch (UnauthorizedAccessException)
                        {
                            stats.AccessErrors++;
                        }
                        catch (SecurityException)
                        {
                            stats.AccessErrors++;
                        }
                        catch (PathTooLongException)
                        {
                            stats.AccessErrors++;
                        }
                        catch (IOException)
                        {
                            stats.SkippedInUse++;
                        }
                        catch
                        {
                            stats.AccessErrors++;
                        }
                    }

                    if (abortedReparse)
                    {
                        continue;
                    }

                    if (!dryRun && entry.Depth > 0)
                    {
                        entry.ChildrenQueued = true;
                        stack.Push(entry);
                    }

                    if (entry.Depth < MAX_DEPTH)
                    {
                        string[] dirs;
                        try
                        {
                            dirs = Directory.GetDirectories(curPath);
                        }
                        catch (DirectoryNotFoundException)
                        {
                            dirs = new string[0];
                        }
                        catch (UnauthorizedAccessException)
                        {
                            stats.AccessErrors++;
                            dirs = new string[0];
                        }
                        catch (SecurityException)
                        {
                            stats.AccessErrors++;
                            dirs = new string[0];
                        }
                        catch (IOException)
                        {
                            stats.SkippedInUse++;
                            dirs = new string[0];
                        }
                        catch
                        {
                            stats.AccessErrors++;
                            dirs = new string[0];
                        }

                        for (int i = 0; i < dirs.Length; i++)
                        {
                            try
                            {
                                if ((File.GetAttributes(dirs[i]) & FileAttributes.ReparsePoint) != 0)
                                {
                                    stats.SkippedReparse++;
                                    continue;
                                }
                                stack.Push(new DirEntry(dirs[i], entry.Depth + 1));
                            }
                            catch (DirectoryNotFoundException) { }
                            catch (FileNotFoundException) { }
                            catch (UnauthorizedAccessException) { stats.AccessErrors++; }
                            catch (SecurityException) { stats.AccessErrors++; }
                            catch (IOException) { stats.SkippedInUse++; }
                            catch { stats.AccessErrors++; }
                        }
                    }
                }
                else if (!dryRun)
                {
                    try
                    {
                        if (HasReparsePointInPath(curPath)) continue;
                        if (Directory.GetFiles(curPath).Length == 0 && Directory.GetDirectories(curPath).Length == 0)
                        {
                            DirectoryInfo di = new DirectoryInfo(curPath);
                            if (di.LastWriteTimeUtc < cutoffUtc && di.CreationTimeUtc < cutoffUtc)
                            {
                                Directory.Delete(curPath, false);
                            }
                        }
                    }
                    catch (DirectoryNotFoundException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (SecurityException) { }
                    catch (IOException) { }
                    catch { }
                }
            }

            return stats;
        }

        // ==================== [6] СЕТЬ, ПИНГ, DNS И ТЮНИНГ NIC / TCP ====================
        static readonly string[] VirtualNicMarkers = new string[]
        {
            "loopback", "tunnel", "vethernet", "hyper-v", "vpn", "wireguard",
            "virtual", "vmware", "virtualbox", "radmin", "zerotier",
            "hamachi", "tailscale", "bluetooth", "wintun", "tap-windows",
            "wan miniport", "km-test", "npcap"
        };

        static readonly Regex TapTunTokenRegex = new Regex(@"(?<![A-Za-z0-9])(tap|tun)\d*(?![A-Za-z0-9])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly string[] NicPowerParamDescs = new string[]
        {
            "Energy-Efficient Ethernet",
            "Анонсирование EEE",
            "Расширенный режим EEE",
            "Green Ethernet",
            "Giga Lite (снижение линка)",
            "Режим энергосбережения"
        };

        static bool IsPhysicalCandidateNic(NetworkInterface nic)
        {
            if (nic == null) return false;
            if (nic.OperationalStatus != OperationalStatus.Up) return false;

            NetworkInterfaceType t = nic.NetworkInterfaceType;
            bool allowedType =
                t == NetworkInterfaceType.Ethernet ||
                t == NetworkInterfaceType.GigabitEthernet ||
                t == NetworkInterfaceType.FastEthernetT ||
                t == NetworkInterfaceType.FastEthernetFx ||
                t == NetworkInterfaceType.Ethernet3Megabit ||
                t == NetworkInterfaceType.Wireless80211;
            if (!allowedType) return false;

            string combined = ((nic.Name ?? "") + " " + (nic.Description ?? "")).ToLowerInvariant();
            for (int i = 0; i < VirtualNicMarkers.Length; i++)
            {
                if (combined.IndexOf(VirtualNicMarkers[i], StringComparison.Ordinal) >= 0)
                    return false;
            }
            if (TapTunTokenRegex.IsMatch(combined))
                return false;

            string id = (nic.Id ?? "").Trim();
            Guid g;
            if (id.Length != 38 || id[0] != '{' || id[37] != '}' || !Guid.TryParse(id, out g))
                return false;

            return true;
        }

        static string FormatLinkSpeed(long bps)
        {
            if (bps <= 0) return "Н/Д";
            if (bps >= 1000000000L)
            {
                double gbps = bps / 1000000000.0;
                return string.Format(CultureInfo.InvariantCulture, "{0:0.##} Гбит/с", gbps);
            }
            if (bps >= 1000000L)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0} Мбит/с", bps / 1000000L);
            }
            return string.Format(CultureInfo.InvariantCulture, "{0} Кбит/с", bps / 1000L);
        }

        static bool TryFindNicDriverKey(string nicId, out string driverSubKey, out string driverIdx)
        {
            driverSubKey = null;
            driverIdx = "";
            if (string.IsNullOrEmpty(nicId)) return false;

            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey clsKey = root.OpenSubKey(REG_NET_CLASS))
                {
                    if (clsKey == null) return false;
                    string[] subNames = clsKey.GetSubKeyNames();
                    Array.Sort(subNames, StringComparer.OrdinalIgnoreCase);

                    for (int i = 0; i < subNames.Length; i++)
                    {
                        string sub = subNames[i];
                        if (sub.Length < 4 || sub.Length > 6) continue;
                        bool allDigits = true;
                        for (int c = 0; c < sub.Length; c++)
                        {
                            if (sub[c] < '0' || sub[c] > '9') { allDigits = false; break; }
                        }
                        if (!allDigits) continue;

                        try
                        {
                            using (RegistryKey instKey = clsKey.OpenSubKey(sub))
                            {
                                if (instKey == null) continue;
                                object cfgObj = instKey.GetValue("NetCfgInstanceId", null);
                                if (cfgObj == null) continue;
                                string cfgId = cfgObj.ToString().Trim();
                                if (cfgId.Equals(nicId.Trim(), StringComparison.OrdinalIgnoreCase))
                                {
                                    driverSubKey = REG_NET_CLASS + @"\" + sub;
                                    driverIdx = sub;
                                    return true;
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return false;
        }

        static List<NicAdapterInfo> DiscoverPhysicalNics()
        {
            List<NicAdapterInfo> list = new List<NicAdapterInfo>();
            NetworkInterface[] all;
            try
            {
                all = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return list;
            }

            for (int i = 0; i < all.Length; i++)
            {
                NetworkInterface nic = all[i];
                if (!IsPhysicalCandidateNic(nic)) continue;

                NicAdapterInfo info = new NicAdapterInfo();
                info.Name = (nic.Name ?? "").Trim();
                info.Description = (nic.Description ?? "").Trim();
                info.Id = (nic.Id ?? "").Trim();
                info.IsWifi = (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
                info.SpeedBps = nic.Speed;
                info.TcpInterfaceSubKey = REG_TCPIP_INTERFACES + @"\" + info.Id;

                string drvKey, drvIdx;
                if (TryFindNicDriverKey(info.Id, out drvKey, out drvIdx))
                {
                    info.DriverSubKey = drvKey;
                    info.DriverIdx = drvIdx;
                }
                else
                {
                    info.DriverSubKey = null;
                    info.DriverIdx = "";
                }

                list.Add(info);
            }

            list.Sort(delegate(NicAdapterInfo a, NicAdapterInfo b)
            {
                if (a.IsWifi != b.IsWifi) return a.IsWifi ? 1 : -1;
                return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            });

            for (int i = 0; i < list.Count; i++)
            {
                list[i].Index = i + 1;
            }
            return list;
        }

        static NicParamState ReadNicParamState(string driverSubKey, string paramName, string shortDesc)
        {
            NicParamState st = new NicParamState();
            st.ParamName = paramName;
            st.ShortDesc = shortDesc;
            st.NdiExists = false;
            st.HasEnum = false;
            st.SupportsZero = false;
            st.SupportsOne = false;
            st.HasRegValue = false;
            st.RawValue = "";
            st.DefaultValue = "";

            if (string.IsNullOrEmpty(driverSubKey)) return st;

            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey drvKey = root.OpenSubKey(driverSubKey))
                {
                    if (drvKey == null) return st;

                    using (RegistryKey paramKey = drvKey.OpenSubKey(@"Ndi\params\" + paramName))
                    {
                        if (paramKey == null) return st;
                        st.NdiExists = true;

                        object defObj = paramKey.GetValue("default", null);
                        if (defObj != null) st.DefaultValue = defObj.ToString().Trim();

                        string pType = (paramKey.GetValue("type", "") ?? "").ToString().Trim().ToLowerInvariant();

                        using (RegistryKey enumKey = paramKey.OpenSubKey("enum"))
                        {
                            if (enumKey != null)
                            {
                                st.HasEnum = true;
                                st.SupportsZero = (enumKey.GetValue("0", null) != null);
                                st.SupportsOne = (enumKey.GetValue("1", null) != null);
                            }
                            else
                            {
                                st.HasEnum = false;
                                bool isNumericType =
                                    pType == "int" ||
                                    pType == "long" ||
                                    pType == "dword" ||
                                    pType == "word";
                                object minObj = paramKey.GetValue("min", null);
                                object maxObj = paramKey.GetValue("max", null);
                                object baseObj = paramKey.GetValue("base", null);
                                NumberStyles ns = (baseObj != null && baseObj.ToString().Trim() == "16")
                                    ? NumberStyles.HexNumber
                                    : NumberStyles.Integer;
                                int minVal, maxVal;
                                if (isNumericType && minObj != null && maxObj != null &&
                                    int.TryParse(minObj.ToString().Trim(), ns, CultureInfo.InvariantCulture, out minVal) &&
                                    int.TryParse(maxObj.ToString().Trim(), ns, CultureInfo.InvariantCulture, out maxVal))
                                {
                                    st.SupportsZero = (0 >= minVal && 0 <= maxVal);
                                    st.SupportsOne = (1 >= minVal && 1 <= maxVal);
                                }
                                else
                                {
                                    st.SupportsZero = false;
                                    st.SupportsOne = false;
                                }
                            }
                        }
                    }

                    object curObj = drvKey.GetValue(paramName, null);
                    if (curObj != null)
                    {
                        st.HasRegValue = true;
                        st.RawValue = curObj.ToString().Trim();
                    }
                }
            }
            catch { }

            return st;
        }

        static TcpNagleState ReadTcpNagleState(string tcpSubKey)
        {
            TcpNagleState st = new TcpNagleState();
            if (string.IsNullOrEmpty(tcpSubKey)) return st;

            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(tcpSubKey))
                {
                    if (k == null) return st;
                    st.BranchExists = true;

                    object ackObj = k.GetValue("TcpAckFrequency", null);
                    if (ackObj != null && k.GetValueKind("TcpAckFrequency") == RegistryValueKind.DWord)
                    {
                        try
                        {
                            st.AckFreq = (ackObj is int) ? (int)ackObj : ((ackObj is uint) ? unchecked((int)(uint)ackObj) : Convert.ToInt32(ackObj, CultureInfo.InvariantCulture));
                            st.HasAckFreq = true;
                        }
                        catch { }
                    }

                    object ndObj = k.GetValue("TCPNoDelay", null);
                    if (ndObj != null && k.GetValueKind("TCPNoDelay") == RegistryValueKind.DWord)
                    {
                        try
                        {
                            st.NoDelay = (ndObj is int) ? (int)ndObj : ((ndObj is uint) ? unchecked((int)(uint)ndObj) : Convert.ToInt32(ndObj, CultureInfo.InvariantCulture));
                            st.HasNoDelay = true;
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return st;
        }

        static int WriteNicParamString(string driverSubKey, string paramName, string val, out string err)
        {
            err = "";
            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(driverSubKey, true))
                {
                    if (k == null) return 3;
                    k.SetValue(paramName, val, RegistryValueKind.String);
                    return 0;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
        }

        static int WriteTcpDword(string tcpSubKey, string paramName, int val, out string err)
        {
            err = "";
            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(tcpSubKey, true))
                {
                    if (k == null) return 3;
                    k.SetValue(paramName, val, RegistryValueKind.DWord);
                    return 0;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
        }

        static int DeleteTcpValue(string tcpSubKey, string paramName, out string err)
        {
            err = "";
            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(tcpSubKey, true))
                {
                    if (k == null) return 3;
                    k.DeleteValue(paramName, false);
                    return 0;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
        }

        static void AddNicResult(List<string> resultRows, Rgb color, string plainText)
        {
            resultRows.Add("  " + UiCore.Fg(color) + UiCore.TruncatePlain(plainText, 78));
        }

        static NicAdapterInfo SelectPhysicalNic(List<NicAdapterInfo> adapters)
        {
            if (adapters == null || adapters.Count == 0) return null;
            if (adapters.Count == 1) return adapters[0];

            string navError = "";
            while (true)
            {
                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(3072);
                UiCore.BeginFrame(sb, 3, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ВЫБОР АКТИВНОГО ФИЗИЧЕСКОГО СЕТЕВОГО АДАПТЕРА" + UiCore.Normal());
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад", theme.Name);
                sb.Append(UiCore.CanvasEol());

                List<string> rows = new List<string>();
                rows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                    PadFixed("#", 4) + " " +
                    PadFixed("Тип", 8) + " " +
                    PadFixed("Адаптер", 28) + " " +
                    PadFixed("Скорость", 12) + " " +
                    "Описание");

                for (int i = 0; i < adapters.Count; i++)
                {
                    NicAdapterInfo a = adapters[i];
                    string idxStr = string.Format("[{0}]", a.Index);
                    string typeStr = a.IsWifi ? "Wi-Fi" : "Ethernet";
                    Rgb typeCol = a.IsWifi ? UiCore.SEM_WARN : UiCore.SEM_OK;
                    rows.Add(
                        "  " + UiCore.Bold() + UiCore.Fg(theme.Accent) + PadFixed(idxStr, 4) + UiCore.Normal() +
                        " " + UiCore.Fg(typeCol) + PadFixed(typeStr, 8) +
                        " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(a.Name, 28), 28) +
                        " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(FormatLinkSpeed(a.SpeedBps), 12) +
                        " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(a.Description, 23));
                }

                UiCore.DrawStandaloneCard(sb, "АКТИВНЫЕ ФИЗИЧЕСКИЕ АДАПТЕРЫ (Up)", rows, theme.Accent);
                UiCore.FlushFrame(sb);

                if (navError.Length > 0)
                {
                    UiCore.WriteLine("  " + navError, UiCore.SEM_ERR, false);
                }

                UiCore.WritePrompt(string.Format("Выбор адаптера [1-{0}] | 0 / Esc \u2014 назад", adapters.Count));
                bool escaped;
                string raw = ReadLineOrEsc(out escaped);
                if (escaped || raw == null) return null;
                string trim = raw.Trim();
                if (trim == "0") return null;
                if (trim.Length == 0)
                {
                    navError = "";
                    continue;
                }

                int num;
                if (int.TryParse(trim, NumberStyles.Integer, CultureInfo.InvariantCulture, out num) &&
                    num >= 1 && num <= adapters.Count)
                {
                    return adapters[num - 1];
                }
                navError = string.Format("Неверный ввод. Введи число [1-{0}] или 0 (Esc \u2014 назад).", adapters.Count);
            }
        }

        static void ApplyNicGroupAPreset(NicAdapterInfo nic, List<NicParamState> groupA, List<string> resultRows, ref bool reconnectNote)
        {
            if (string.IsNullOrEmpty(nic.DriverSubKey))
            {
                AddNicResult(resultRows, UiCore.SEM_ERR, "[НЕТ ВЕТКИ] Ветка драйвера адаптера в реестре не найдена.");
                resultRows.Add(UiCore.BuildOperationSummaryLine("Итог Группы A", 0, 0, 1));
                SessionLog.Error("NET", "NIC Группа A (" + nic.Name + "): ветка драйвера не найдена");
                return;
            }

            List<NicParamState> supported = new List<NicParamState>();
            List<NicParamState> toChange = new List<NicParamState>();
            for (int i = 0; i < groupA.Count; i++)
            {
                NicParamState p = groupA[i];
                if (!p.NdiExists || !p.SupportsZero) continue;
                supported.Add(p);
                if (!(p.HasRegValue && p.RawValue == "0"))
                {
                    toChange.Add(p);
                }
            }

            int skippedCount = groupA.Count - toChange.Count;

            if (supported.Count == 0)
            {
                AddNicResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] Драйвер не предоставляет параметров энергосбережения Группы A.");
                resultRows.Add(UiCore.BuildOperationSummaryLine("Итог Группы A", 0, groupA.Count, 0));
                SessionLog.Info("NET", "NIC Группа A (" + nic.Name + "): нет поддерживаемых параметров (пропущено=" + groupA.Count + ")");
                return;
            }

            if (toChange.Count == 0)
            {
                AddNicResult(resultRows, UiCore.SEM_OK,
                    "Все поддерживаемые параметры энергосбережения NIC (" + supported.Count + ") уже отключены (\"0\").");
                resultRows.Add(UiCore.BuildOperationSummaryLine("Итог Группы A", 0, groupA.Count, 0));
                SessionLog.Info("NET", "NIC Группа A (" + nic.Name + "): все поддерживаемые параметры уже отключены (пропущено=" + groupA.Count + ")");
                return;
            }

            List<RegSpec> specs = new List<RegSpec>(toChange.Count);
            for (int i = 0; i < toChange.Count; i++)
            {
                specs.Add(new RegSpec(RegistryHive.LocalMachine, nic.DriverSubKey, toChange[i].ParamName));
            }

            string bErr;
            if (!EnsureDynamicRegBackups(specs, out bErr))
            {
                AddNicResult(resultRows, UiCore.SEM_ERR, "[БЭКАП] " + bErr + " \u2014 изменение отменено");
                resultRows.Add(UiCore.BuildOperationSummaryLine("Итог Группы A", 0, skippedCount, toChange.Count));
                SessionLog.Error("NET", "NIC Группа A (" + nic.Name + "): ошибка бэкапа (" + bErr + ")");
                return;
            }

            int okCount = 0;
            int errCount = 0;
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                for (int i = 0; i < toChange.Count; i++)
                {
                    string wErr;
                    int rc = WriteNicParamString(nic.DriverSubKey, toChange[i].ParamName, "0", out wErr);
                    if (rc == 0)
                    {
                        okCount++;
                        AddNicResult(resultRows, UiCore.SEM_OK,
                            "[OK] " + toChange[i].ParamName + " " + UiCore.CH_ARROW + " \"0\" (REG_SZ)");
                    }
                    else if (rc == 1)
                    {
                        errCount++;
                        AddNicResult(resultRows, UiCore.SEM_WARN,
                            "[НЕТ ПРАВ] " + toChange[i].ParamName + ": доступ к ветке драйвера запрещён");
                    }
                    else
                    {
                        errCount++;
                        AddNicResult(resultRows, UiCore.SEM_ERR,
                            "[ОШИБКА] " + toChange[i].ParamName + ": " + wErr);
                    }
                }
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }

            resultRows.Add(UiCore.BuildOperationSummaryLine("Итог Группы A", okCount, skippedCount, errCount));
            string nicALog = string.Format("NIC Группа A ({0}): успешно={1}, пропущено={2}, ошибок={3}",
                nic.Name, okCount, skippedCount, errCount);
            if (errCount > 0) SessionLog.Warn("NET", nicALog);
            else SessionLog.Info("NET", nicALog);

            if (okCount > 0)
            {
                reconnectNote = true;
            }
        }

        static void ToggleNicInterruptModeration(NicAdapterInfo nic, NicParamState intMod, List<string> resultRows, ref bool reconnectNote)
        {
            if (string.IsNullOrEmpty(nic.DriverSubKey))
            {
                AddNicResult(resultRows, UiCore.SEM_ERR, "[НЕТ ВЕТКИ] Ветка драйвера адаптера в реестре не найдена.");
                SessionLog.Error("NET", "*InterruptModeration (" + nic.Name + "): ветка драйвера не найдена");
                return;
            }
            if (!intMod.NdiExists)
            {
                AddNicResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] Параметр *InterruptModeration отсутствует в Ndi\\params драйвера.");
                SessionLog.Info("NET", "*InterruptModeration (" + nic.Name + "): не поддерживается драйвером");
                return;
            }

            bool isCurrentlyOff = (intMod.HasRegValue && intMod.RawValue == "0") ||
                                  (!intMod.HasRegValue && intMod.DefaultValue == "0");
            string targetVal = isCurrentlyOff ? "1" : "0";

            if ((targetVal == "0" && !intMod.SupportsZero) || (targetVal == "1" && !intMod.SupportsOne))
            {
                AddNicResult(resultRows, UiCore.SEM_WARN,
                    "[НЕ ПОДД.] Значение \"" + targetVal + "\" отсутствует в enum параметра *InterruptModeration.");
                SessionLog.Warn("NET", "*InterruptModeration (" + nic.Name + "): значение \"" + targetVal + "\" не поддерживается");
                return;
            }

            if (nic.IsWifi && targetVal == "0")
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] ВНИМАНИЕ: Выбран Wi-Fi адаптер (\u00AB" + UiCore.TruncatePlain(nic.Name, 36) + "\u00BB).", UiCore.SEM_WARN, true);
                UiCore.WriteLine("      Отключать модерацию на Wi-Fi не рекомендуется (рост нагрузки ЦП/джиттера).", UiCore.SEM_WARN, false);
                if (!UiCore.PromptConfirm("Всё равно отключить *InterruptModeration на Wi-Fi?", false, true))
                {
                    AddNicResult(resultRows, UiCore.SEM_WARN, "Отменено: *InterruptModeration на Wi-Fi не изменялся.");
                    SessionLog.Info("NET", "*InterruptModeration (" + nic.Name + ", Wi-Fi): отключение отменено");
                    return;
                }
            }

            string bErr;
            if (!EnsureDynamicRegBackup(RegistryHive.LocalMachine, nic.DriverSubKey, NIC_PARAM_INT_MOD, out bErr))
            {
                AddNicResult(resultRows, UiCore.SEM_ERR, "[БЭКАП] " + bErr + " \u2014 изменение отменено");
                SessionLog.Error("NET", "*InterruptModeration (" + nic.Name + "): ошибка бэкапа (" + bErr + ")");
                return;
            }

            string wErr;
            int rc;
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                rc = WriteNicParamString(nic.DriverSubKey, NIC_PARAM_INT_MOD, targetVal, out wErr);
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
            if (rc == 0)
            {
                string lbl = (targetVal == "0") ? "[ВЫКЛ (\"0\")]" : "[ВКЛ (\"1\")]";
                AddNicResult(resultRows, UiCore.SEM_OK,
                    "[OK] *InterruptModeration " + UiCore.CH_ARROW + " " + lbl);
                SessionLog.Info("NET", "*InterruptModeration (" + nic.Name + ") -> \"" + targetVal + "\"");
                reconnectNote = true;
            }
            else if (rc == 1)
            {
                AddNicResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] *InterruptModeration: доступ к ветке драйвера запрещён");
                SessionLog.Warn("NET", "*InterruptModeration (" + nic.Name + "): нет прав записи");
            }
            else
            {
                AddNicResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] *InterruptModeration: " + wErr);
                SessionLog.Error("NET", "*InterruptModeration (" + nic.Name + "): " + wErr);
            }
        }

        static void ToggleTcpNagle(NicAdapterInfo nic, TcpNagleState tcp, List<string> resultRows, ref bool reconnectNote)
        {
            if (!tcp.BranchExists)
            {
                AddNicResult(resultRows, UiCore.SEM_ERR,
                    "[НЕТ ВЕТКИ] Ветка Tcpip\\Parameters\\Interfaces\\" + nic.Id + " не найдена.");
                SessionLog.Error("NET", "TCP Nagle (" + nic.Name + "): ветка интерфейса не найдена");
                return;
            }

            List<RegSpec> specs = new List<RegSpec>(2);
            specs.Add(new RegSpec(RegistryHive.LocalMachine, nic.TcpInterfaceSubKey, "TcpAckFrequency"));
            specs.Add(new RegSpec(RegistryHive.LocalMachine, nic.TcpInterfaceSubKey, "TCPNoDelay"));

            string bErr;
            if (!EnsureDynamicRegBackups(specs, out bErr))
            {
                AddNicResult(resultRows, UiCore.SEM_ERR, "[БЭКАП] " + bErr + " \u2014 изменение отменено");
                SessionLog.Error("NET", "TCP Nagle (" + nic.Name + "): ошибка бэкапа (" + bErr + ")");
                return;
            }

            bool isOptimized = tcp.HasAckFreq && tcp.AckFreq == 1 && tcp.HasNoDelay && tcp.NoDelay == 1;
            if (!isOptimized)
            {
                string err1, err2;
                int rc1, rc2;
                bool prevCriticalSet = CriticalWorkRunning;
                CriticalWorkRunning = true;
                try
                {
                    rc1 = WriteTcpDword(nic.TcpInterfaceSubKey, "TcpAckFrequency", 1, out err1);
                    rc2 = WriteTcpDword(nic.TcpInterfaceSubKey, "TCPNoDelay", 1, out err2);
                }
                finally
                {
                    CriticalWorkRunning = prevCriticalSet;
                }

                if (rc1 == 0 && rc2 == 0)
                {
                    AddNicResult(resultRows, UiCore.SEM_OK,
                        "[OK] Алгоритм Нейгла отключён: TcpAckFrequency=1, TCPNoDelay=1 (REG_DWORD)");
                    SessionLog.Info("NET", "TCP Nagle (" + nic.Name + "): отключён (TcpAckFrequency=1, TCPNoDelay=1)");
                    reconnectNote = true;
                }
                else if (rc1 == 1 || rc2 == 1)
                {
                    AddNicResult(resultRows, UiCore.SEM_WARN,
                        "[НЕТ ПРАВ] Доступ к ветке Tcpip\\Parameters\\Interfaces запрещён");
                    SessionLog.Warn("NET", "TCP Nagle (" + nic.Name + "): нет прав записи");
                }
                else
                {
                    string tcpErr = err1.Length > 0 ? err1 : err2;
                    AddNicResult(resultRows, UiCore.SEM_ERR,
                        "[ОШИБКА] TCP Nagle: " + tcpErr);
                    SessionLog.Error("NET", "TCP Nagle (" + nic.Name + "): " + tcpErr);
                }
                return;
            }

            string[] paramNames = new string[] { "TcpAckFrequency", "TCPNoDelay" };
            bool[] hasOrigDw = new bool[2];
            int[] origDwVals = new int[2];
            for (int i = 0; i < paramNames.Length; i++)
            {
                string bKind, bData;
                int parsedDw;
                if (TryGetBackedUpRegEntry(RegistryHive.LocalMachine, nic.TcpInterfaceSubKey, paramNames[i], out bKind, out bData) &&
                    bKind == "DWord" &&
                    int.TryParse(bData, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedDw))
                {
                    hasOrigDw[i] = true;
                    origDwVals[i] = parsedDw;
                }
            }
            bool backupWasAlreadyOptimized = hasOrigDw[0] && origDwVals[0] == 1 && hasOrigDw[1] && origDwVals[1] == 1;

            int okCount = 0;
            bool hadAccessDenied = false;
            string lastErr = "";

            bool prevCriticalReset = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                for (int i = 0; i < paramNames.Length; i++)
                {
                    string pName = paramNames[i];
                    int rc;
                    string wErr;

                    if (!backupWasAlreadyOptimized && hasOrigDw[i])
                    {
                        rc = WriteTcpDword(nic.TcpInterfaceSubKey, pName, origDwVals[i], out wErr);
                    }
                    else
                    {
                        rc = DeleteTcpValue(nic.TcpInterfaceSubKey, pName, out wErr);
                    }

                    if (rc == 0) okCount++;
                    else if (rc == 1) hadAccessDenied = true;
                    else lastErr = wErr;
                }
            }
            finally
            {
                CriticalWorkRunning = prevCriticalReset;
            }

            if (okCount == 2)
            {
                AddNicResult(resultRows, UiCore.SEM_OK,
                    "[OK] Параметры Нейгла (TcpAckFrequency / TCPNoDelay) сброшены к исходным.");
                SessionLog.Info("NET", "TCP Nagle (" + nic.Name + "): сброшен к исходным значениям");
                reconnectNote = true;
            }
            else if (hadAccessDenied)
            {
                AddNicResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] Доступ к ветке Tcpip\\Parameters\\Interfaces запрещён");
                SessionLog.Warn("NET", "Сброс TCP Nagle (" + nic.Name + "): нет прав записи");
            }
            else
            {
                AddNicResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] Сброс TCP Nagle: " + lastErr);
                SessionLog.Error("NET", "Сброс TCP Nagle (" + nic.Name + "): " + lastErr);
            }
        }

        static void MenuNicAndTcpTuning()
        {
            List<NicAdapterInfo> adapters = DiscoverPhysicalNics();
            if (adapters.Count == 0)
            {
                UiCore.BeginScreen("ТЮНИНГ СЕТЕВОГО АДАПТЕРА (NIC + TCP)");
                UiCore.WriteLine("  [!] Активных физических адаптеров (Ethernet / Wi-Fi, статус Up) не найдено.", UiCore.SEM_WARN, true);
                UiCore.WriteLine("      Виртуальные, VPN и туннельные интерфейсы автоматически исключены.", UiCore.TEXT_SECONDARY, false);
                Pause();
                return;
            }

            NicAdapterInfo selected = (adapters.Count == 1) ? adapters[0] : SelectPhysicalNic(adapters);
            if (selected == null) return;

            List<string> resultRows = new List<string>();
            bool reconnectNote = false;

            while (true)
            {
                List<NicParamState> groupA = new List<NicParamState>(ManagedNicPowerParams.Length);
                for (int i = 0; i < ManagedNicPowerParams.Length; i++)
                {
                    groupA.Add(ReadNicParamState(selected.DriverSubKey, ManagedNicPowerParams[i], NicPowerParamDescs[i]));
                }
                NicParamState intMod = ReadNicParamState(selected.DriverSubKey, NIC_PARAM_INT_MOD, "Модерация прерываний");
                TcpNagleState tcp = ReadTcpNagleState(selected.TcpInterfaceSubKey);

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(6144);
                UiCore.BeginFrame(sb, 5, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ТЮНИНГ СЕТЕВОГО АДАПТЕРА (NIC ADVANCED + TCP NAGLE)" + UiCore.Normal());

                string typeLabel = selected.IsWifi ? "Wi-Fi" : "Ethernet";
                string nicLine1 = string.Format("  {0} ({1})  \u2022  {2}  \u2022  {3}",
                    UiCore.TruncatePlain(selected.Name, 22),
                    typeLabel,
                    FormatLinkSpeed(selected.SpeedBps),
                    UiCore.TruncatePlain(selected.Description, 30));
                UiCore.AppendPanelRow(sb, theme, UiCore.Fg(UiCore.TEXT_PRIMARY) + UiCore.TruncatePlain(nicLine1, 80));

                string drvTag = !string.IsNullOrEmpty(selected.DriverIdx) ? ("Class\\" + selected.DriverIdx) : "драйвер не найден";
                string nicLine2 = string.Format("  GUID: {0}  \u2022  Ветка: {1}", selected.Id, drvTag);
                UiCore.AppendPanelRow(sb, theme, UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(nicLine2, 80));

                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад в меню [6]", typeLabel);
                sb.Append(UiCore.CanvasEol());

                // Карточка Группы A: энергосбережение NIC
                List<string> rowsA = new List<string>();
                rowsA.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                    PadFixed("Параметр (Ndi\\params)", 22) + " " +
                    PadFixed("Описание", 27) + " " +
                    PadFixed("Текущ.", 10) + " " +
                    "Статус");

                for (int i = 0; i < groupA.Count; i++)
                {
                    NicParamState p = groupA[i];
                    string curDisp;
                    string stDisp;
                    Rgb stCol;
                    Rgb nameCol = p.NdiExists ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;

                    if (!p.NdiExists)
                    {
                        curDisp = "\u2014";
                        stDisp = "[НЕТ В ДР.]";
                        stCol = UiCore.TEXT_DIM;
                    }
                    else if (!p.SupportsZero)
                    {
                        curDisp = p.HasRegValue ? p.RawValue : (p.DefaultValue.Length > 0 ? ("def:" + p.DefaultValue) : "\u2014");
                        stDisp = "[НЕ ПОДД. 0]";
                        stCol = UiCore.SEM_WARN;
                    }
                    else if (p.HasRegValue && p.RawValue == "0")
                    {
                        curDisp = "\"0\"";
                        stDisp = "[ВЫКЛ (ОК)]";
                        stCol = UiCore.SEM_OK;
                    }
                    else
                    {
                        curDisp = p.HasRegValue ? ("\"" + p.RawValue + "\"") : (p.DefaultValue.Length > 0 ? ("def:" + p.DefaultValue) : "по умолч.");
                        stDisp = "[ВКЛ / АВТО]";
                        stCol = UiCore.SEM_WARN;
                    }

                    rowsA.Add(
                        "  " + UiCore.Fg(nameCol) + PadFixed(UiCore.TruncatePlain(p.ParamName, 22), 22) +
                        " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(UiCore.TruncatePlain(p.ShortDesc, 27), 27) +
                        " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(curDisp, 10), 10) +
                        " " + UiCore.Bold() + UiCore.Fg(stCol) + PadFixed(stDisp, 14) + UiCore.Normal());
                }
                UiCore.DrawStandaloneCard(sb, "ГРУППА A: ЭНЕРГОСБЕРЕЖЕНИЕ NIC (БЕЗОПАСНЫЙ ПРЕСЕТ)", rowsA, theme.Accent);

                // Карточка Группы B (Interrupt Moderation) и TCP Nagle
                List<string> rowsB = new List<string>();
                string imStatus;
                Rgb imCol;
                if (!intMod.NdiExists)
                {
                    imStatus = "[НЕТ В ДРАЙВЕРЕ]";
                    imCol = UiCore.TEXT_DIM;
                }
                else if (intMod.HasRegValue && intMod.RawValue == "0")
                {
                    imStatus = "[ВЫКЛ (\"0\")]";
                    imCol = selected.IsWifi ? UiCore.SEM_WARN : UiCore.SEM_OK;
                }
                else if ((intMod.HasRegValue && intMod.RawValue == "1") || (!intMod.HasRegValue && intMod.DefaultValue == "1"))
                {
                    imStatus = "[ВКЛ (\"1\")]";
                    imCol = UiCore.TEXT_PRIMARY;
                }
                else
                {
                    imStatus = intMod.HasRegValue ? ("[\"" + intMod.RawValue + "\"]") : "[ПО УМОЛЧ.]";
                    imCol = UiCore.TEXT_SECONDARY;
                }
                string wifiNote = selected.IsWifi ? ("  " + UiCore.Fg(UiCore.SEM_WARN) + "(Wi-Fi: не реком. откл.)") : "";
                rowsB.Add(
                    "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed("*InterruptModeration", 23) +
                    UiCore.Bold() + UiCore.Fg(imCol) + PadFixed(imStatus, 18) + UiCore.Normal() + wifiNote);

                string tcpSummary;
                Rgb tcpCol;
                if (!tcp.BranchExists)
                {
                    tcpSummary = "[ВЕТКА ИНТЕРФЕЙСА НЕ НАЙДЕНА]";
                    tcpCol = UiCore.SEM_ERR;
                }
                else if (tcp.HasAckFreq && tcp.AckFreq == 1 && tcp.HasNoDelay && tcp.NoDelay == 1)
                {
                    tcpSummary = "[НЕЙГЛ ВЫКЛ: AckFreq=1, NoDelay=1]";
                    tcpCol = UiCore.SEM_OK;
                }
                else if (!tcp.HasAckFreq && !tcp.HasNoDelay)
                {
                    tcpSummary = "[СТАНДАРТ ОС (параметры не заданы)]";
                    tcpCol = UiCore.TEXT_SECONDARY;
                }
                else
                {
                    string sAck = tcp.HasAckFreq ? tcp.AckFreq.ToString(CultureInfo.InvariantCulture) : "нет";
                    string sNd = tcp.HasNoDelay ? tcp.NoDelay.ToString(CultureInfo.InvariantCulture) : "нет";
                    tcpSummary = string.Format("[ЧАСТИЧНО: AckFreq={0}, NoDelay={1}]", sAck, sNd);
                    tcpCol = UiCore.SEM_WARN;
                }
                rowsB.Add(
                    "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed("TCP Nagle (Interfaces)", 23) +
                    UiCore.Bold() + UiCore.Fg(tcpCol) + UiCore.TruncatePlain(tcpSummary, 55) + UiCore.Normal());

                UiCore.DrawStandaloneCard(sb, "ГРУППА B (*InterruptModeration) И TCP (АЛГОРИТМ НЕЙГЛА)", rowsB, theme.Accent);

                if (reconnectNote)
                {
                    sb.Append(UiCore.CanvasEol());
                    sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                    sb.Append(UiCore.LeftMargin() + "  " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + UiCore.CH_SQ +
                        " Изменения вступят в силу после переподключения адаптера или перезагрузки ПК!" + UiCore.Normal());
                    sb.Append(UiCore.CanvasEol());
                }

                if (resultRows.Count > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    UiCore.DrawStandaloneCard(sb, "РЕЗУЛЬТАТ", resultRows, theme.Accent);
                }

                UiCore.FlushFrame(sb);

                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Группа A: Отключить энергосбережение NIC (только поддерживаемые \u2192 \"0\")", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Группа B: Переключить *InterruptModeration (\"0\" / \"1\")", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " TCP Nagle: Переключить TcpAckFrequency=1 и TCPNoDelay=1 (вкл / сброс)", UiCore.TEXT_PRIMARY, false);
                if (adapters.Count > 1)
                {
                    UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[4]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Сменить активный сетевой адаптер (найдено: " + adapters.Count + ")", UiCore.TEXT_PRIMARY, false);
                }
                UiCore.WriteLine("    [0] Назад в меню [6]", UiCore.TEXT_SECONDARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Правятся только реально существующие в Ndi\\params параметры драйвера (с проверкой enum). Исходное состояние сохраняется в бэкап (откат в [10])."));
                tips.Add(MakeTip("ПРИМЕНЕНИЕ", ConsoleColor.Yellow, "Адаптер программно не перезапускается, чтобы не разорвать текущую сессию \u2014 переподключи кабель/Wi-Fi или перезагрузи ПК."));
                DrawAdviceBox("СОВЕТ", tips);

                string promptRange = (adapters.Count > 1) ? "[0-4]" : "[0-3]";
                UiCore.WritePrompt("Выбор " + promptRange + " | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();
                if (ch == "0") return;

                resultRows.Clear();
                if (ch.Length == 0)
                {
                    continue;
                }
                if (ch == "1")
                {
                    ApplyNicGroupAPreset(selected, groupA, resultRows, ref reconnectNote);
                }
                else if (ch == "2")
                {
                    ToggleNicInterruptModeration(selected, intMod, resultRows, ref reconnectNote);
                }
                else if (ch == "3")
                {
                    ToggleTcpNagle(selected, tcp, resultRows, ref reconnectNote);
                }
                else if (ch == "4" && adapters.Count > 1)
                {
                    NicAdapterInfo nextNic = SelectPhysicalNic(adapters);
                    if (nextNic != null)
                    {
                        selected = nextNic;
                    }
                }
                else
                {
                    AddNicResult(resultRows, UiCore.SEM_ERR, "Неверный ввод. Доступно " + promptRange + " (Esc \u2014 назад).");
                }
            }
        }

        static void RunNetworkPingCheck()
        {
            UiCore.BeginScreen("ДИАГНОСТИКА СЕТИ И ПИНГА (1.1.1.1)");

            List<long> times = new List<long>();
            int lost = 0;
            using (Ping pinger = new Ping())
            {
                for (int i = 1; i <= 8; i++)
                {
                    try
                    {
                        PingReply rep = pinger.Send("1.1.1.1", 1500);
                        if (rep.Status == IPStatus.Success)
                        {
                            times.Add(rep.RoundtripTime);
                            UiCore.WriteLine(string.Format("    Пакет #{0}: {1} мс", i, rep.RoundtripTime), UiCore.TEXT_PRIMARY, false);
                        }
                        else
                        {
                            lost++;
                            UiCore.WriteLine(string.Format("    Пакет #{0}: ПОТЕРЯ ({1})", i, rep.Status), UiCore.SEM_ERR, true);
                        }
                    }
                    catch
                    {
                        lost++;
                        UiCore.WriteLine(string.Format("    Пакет #{0}: Ошибка сети", i), UiCore.SEM_ERR, false);
                    }
                    Thread.Sleep(150);
                }
            }

            long min = 0, max = 0;
            double avg = 0;
            if (times.Count > 0)
            {
                min = times[0]; max = times[0]; long sum = 0;
                for (int i = 0; i < times.Count; i++)
                {
                    if (times[i] < min) min = times[i];
                    if (times[i] > max) max = times[i];
                    sum += times[i];
                }
                avg = (double)sum / times.Count;
                UiCore.WriteEmptyLine();
                UiCore.WriteLine(string.Format("  Итог: Min={0} мс | Avg={1:F1} мс | Max={2} мс | Потерь={3}/8", min, avg, max, lost), UiCore.CurrentTheme.Accent, true);
                SessionLog.Info("NET", string.Format("Пинг 1.1.1.1: Min={0} мс, Avg={1:F1} мс, Max={2} мс, Потерь={3}/8", min, avg, max, lost));
            }
            else
            {
                SessionLog.Warn("NET", "Пинг 1.1.1.1: 100% потерь (" + lost + "/8)");
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            if (lost > 0)
            {
                tips.Add(MakeTip("ПОТЕРИ ПАКЕТОВ", ConsoleColor.Red, "Есть потери пакетов — это вызывает лаги в онлайн-играх. Проверь патч-корд, Wi-Fi или перезагрузи роутер."));
            }
            else if (times.Count > 0 && (max - min) > 15)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Yellow, "Пинг прыгает (разброс " + (max - min) + " мс). Закрой торренты и загрузки в фоне, по возможности подключи кабель."));
            }
            else if (times.Count > 0)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Green, "Отличная связь: 0 потерь и ровный пинг \u2014 с интернетом всё в порядке."));
            }
            else
            {
                tips.Add(MakeTip("СЕТЬ", ConsoleColor.Red, "Сервер 1.1.1.1 не отвечает \u2014 проверь подключение к интернету или брандмауэр."));
            }
            tips.Add(MakeTip("СБРОС DNS", Accent, "Выбери [ Да ], если сайты открываются долго или игра не пускает на сервер. Это безопасно и занимает секунду."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            if (UiCore.PromptConfirm("Сбросить кэш DNS (ipconfig /flushdns)?", false, false))
            {
                int flushCode;
                string flushOut = TrimLinesRight(RunCmdEx(ExeIpConfig, "/flushdns", 15000, out flushCode));
                SessionLog.Info("NET", "Сброс кэша DNS (ipconfig /flushdns): код=" + flushCode);
                string[] fLines = flushOut.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < fLines.Length; i++)
                {
                    UiCore.WriteLine("  " + fLines[i], UiCore.SEM_OK, false);
                }
            }

            Pause();
        }

        static void MenuNetworkCheck()
        {
            string navError = "";
            while (true)
            {
                UiCore.BeginScreen("СЕТЬ, ПИНГ, DNS И ТЮНИНГ АДАПТЕРА (NIC + TCP)");
                UiTheme theme = UiCore.CurrentTheme;

                List<NicAdapterInfo> nics = DiscoverPhysicalNics();
                if (nics.Count == 0)
                {
                    UiCore.WriteLine("  Активный адаптер:  Не найден (нет активных физических Ethernet / Wi-Fi)", UiCore.SEM_WARN, false);
                }
                else
                {
                    NicAdapterInfo primary = nics[0];
                    string extra = (nics.Count > 1) ? string.Format(" (+ ещё {0})", nics.Count - 1) : "";
                    string summary = string.Format("{0} ({1}, {2}){3}",
                        UiCore.TruncatePlain(primary.Name, 24),
                        primary.IsWifi ? "Wi-Fi" : "Ethernet",
                        FormatLinkSpeed(primary.SpeedBps),
                        extra);
                    UiCore.WriteLine("  Активный адаптер:  " + UiCore.TruncatePlain(summary, 60), UiCore.TEXT_PRIMARY, false);
                }

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Сетевые инструменты:", UiCore.TEXT_PRIMARY, true);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Диагностика пинга и потерь (1.1.1.1, 8 пакетов + DNS)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Быстрый сброс кэша DNS (ipconfig /flushdns)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Тюнинг сетевого адаптера (NIC Advanced + TCP Nagle)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0] Назад в меню", UiCore.TEXT_SECONDARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("ТЮНИНГ NIC", Accent, "В пункте [3] можно безопасно отключить энергосбережение адаптера (EEE/Green Ethernet), управлять *InterruptModeration и отключить алгоритм Нейгла (TCP)."));
                tips.Add(MakeTip("ДИАГНОСТИКА", ConsoleColor.Cyan, "Пункт [1] проверяет стабильность пинга и потери до 1.1.1.1, а [2] сбрасывает системный кэш DNS."));
                DrawAdviceBox("СОВЕТ", tips);

                if (navError.Length > 0)
                {
                    UiCore.WriteLine("  " + navError, UiCore.SEM_ERR, false);
                }

                UiCore.WritePrompt("Выбор [0-3] | Esc \u2014 назад");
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
                    RunNetworkPingCheck();
                }
                else if (ch == "2")
                {
                    navError = "";
                    UiCore.WriteEmptyLine();
                    int flushCode;
                    string flushOut = TrimLinesRight(RunCmdEx(ExeIpConfig, "/flushdns", 15000, out flushCode));
                    SessionLog.Info("NET", "Быстрый сброс кэша DNS (ipconfig /flushdns): код=" + flushCode);
                    string[] fLines = flushOut.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < fLines.Length; i++)
                    {
                        UiCore.WriteLine("  " + fLines[i], UiCore.SEM_OK, false);
                    }
                    Pause();
                }
                else if (ch == "3")
                {
                    navError = "";
                    MenuNicAndTcpTuning();
                }
                else
                {
                    navError = "Неверный ввод. Введи 1, 2, 3 или 0 (Esc \u2014 назад).";
                }
            }
        }

        // ==================== [7] МЕНЕДЖЕР АВТОЗАГРУЗКИ И ПРОЦЕССЫ ====================
        const string REG_STARTUP_APPROVED_RUN    = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string REG_STARTUP_APPROVED_RUN_LM = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string REG_STARTUP_APPROVED_RUN32  = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
        const string REG_STARTUP_APPROVED_FLD_CU = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
        const string REG_STARTUP_APPROVED_FLD_LM = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        static readonly string[] SystemStartupMarkers = new string[]
        {
            "securityhealth", "windowsdefender", "msascui", "msmpeng", "wdag",
            "avp.exe", "kaspersky", "eset", "egui", "avast", "avgui", "bitdefender", "bdagent",
            "drweb", "malwarebytes", "mcafee", "norton", "sophos", "crowdstrike", "sentinel",
            "rtkauduservice", "rtkngui", "rtkhdaud", "ravbg64", "rthdvcpl", "realtek",
            "nahimic", "dolby", "waves", "maxxaudio", "conexant", "cxutilsvc", "soundblaster", "ctxfispi",
            "igfx", "igcc", "intelgraphics", "nvbackend", "nvcontainer", "nvtray", "nvdisplay", "nvidia",
            "radeonsoftware", "amdrsserv", "amdnoisesuppression", "atikmdag", "displaylink", "iastor",
            "syntpenh", "syntphelper", "etdctrl", "elan", "apoint", "alps",
            "ctfmon", "textinputhost", "hpquicklaunch", "hpsystemevent", "delltouchpad",
            "lenovovantage", "asusosd", "vboxtray", "vmtoolsd"
        };

        static bool IsSystemStartupEntry(string name, string command)
        {
            string combined = ((name ?? "") + " " + (command ?? "")).ToLowerInvariant();
            for (int i = 0; i < SystemStartupMarkers.Length; i++)
            {
                if (combined.IndexOf(SystemStartupMarkers[i], StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        static bool IsStartupApprovedEnabled(RegistryHive hive, string approvedSubKey, string valueName)
        {
            try
            {
                using (RegistryKey root = OpenBase(hive))
                using (RegistryKey k = root.OpenSubKey(approvedSubKey))
                {
                    if (k == null) return true;
                    byte[] raw = k.GetValue(valueName) as byte[];
                    if (raw == null || raw.Length == 0) return true;
                    return (raw[0] & 1) == 0;
                }
            }
            catch
            {
                return true;
            }
        }

        static void SetStartupApprovedState(StartupItem item, bool enable)
        {
            byte[] data = new byte[12];
            if (enable)
            {
                data[0] = 0x02;
            }
            else
            {
                data[0] = 0x03;
                data[1] = 0x00;
                data[2] = 0x00;
                data[3] = 0x00;
                byte[] ft = BitConverter.GetBytes(DateTime.UtcNow.ToFileTime());
                Array.Copy(ft, 0, data, 4, 8);
            }

            using (RegistryKey root = OpenBase(item.ApprovedHive))
            using (RegistryKey k = root.CreateSubKey(item.ApprovedSubKey))
            {
                if (k == null)
                    throw new InvalidOperationException("Не удалось открыть ветку StartupApproved.");
                k.SetValue(item.ApprovedValueName, data, RegistryValueKind.Binary);
            }
        }

        static void CollectStartupRunKey(
            List<StartupItem> items,
            RegistryHive runHive,
            string runSubKey,
            string sourceTag,
            RegistryHive approvedHive,
            string approvedSubKey)
        {
            try
            {
                using (RegistryKey root = OpenBase(runHive))
                using (RegistryKey k = root.OpenSubKey(runSubKey))
                {
                    if (k == null) return;
                    string[] names = k.GetValueNames();
                    Array.Sort(names, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < names.Length; i++)
                    {
                        string valName = names[i];
                        if (string.IsNullOrEmpty(valName)) continue;
                        object valObj = k.GetValue(valName, "", RegistryValueOptions.DoNotExpandEnvironmentNames);
                        string cmd = (valObj != null) ? valObj.ToString() : "";

                        StartupItem si = new StartupItem();
                        si.Name = valName;
                        si.Command = cmd;
                        si.SourceTag = sourceTag;
                        si.ApprovedHive = approvedHive;
                        si.ApprovedSubKey = approvedSubKey;
                        si.ApprovedValueName = valName;
                        si.IsEnabled = IsStartupApprovedEnabled(approvedHive, approvedSubKey, valName);
                        si.IsSystem = IsSystemStartupEntry(valName, cmd);
                        items.Add(si);
                    }
                }
            }
            catch { }
        }

        static void CollectStartupFolder(
            List<StartupItem> items,
            Environment.SpecialFolder folder,
            RegistryHive approvedHive,
            string approvedSubKey)
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length; i++)
                {
                    string fileName = Path.GetFileName(files[i]);
                    if (string.IsNullOrEmpty(fileName)) continue;
                    if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    StartupItem si = new StartupItem();
                    si.Name = fileName;
                    si.Command = files[i];
                    si.SourceTag = "Папка";
                    si.ApprovedHive = approvedHive;
                    si.ApprovedSubKey = approvedSubKey;
                    si.ApprovedValueName = fileName;
                    si.IsEnabled = IsStartupApprovedEnabled(approvedHive, approvedSubKey, fileName);
                    si.IsSystem = IsSystemStartupEntry(fileName, files[i]);
                    items.Add(si);
                }
            }
            catch { }
        }

        static List<StartupItem> LoadStartupItems()
        {
            List<StartupItem> items = new List<StartupItem>();

            CollectStartupRunKey(items,
                RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run",
                "HKCU", RegistryHive.CurrentUser, REG_STARTUP_APPROVED_RUN);

            CollectStartupRunKey(items,
                RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                "HKLM", RegistryHive.LocalMachine, REG_STARTUP_APPROVED_RUN_LM);

            CollectStartupRunKey(items,
                RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
                "HKLM32", RegistryHive.LocalMachine, REG_STARTUP_APPROVED_RUN32);

            CollectStartupFolder(items,
                Environment.SpecialFolder.Startup,
                RegistryHive.CurrentUser, REG_STARTUP_APPROVED_FLD_CU);

            CollectStartupFolder(items,
                Environment.SpecialFolder.CommonStartup,
                RegistryHive.LocalMachine, REG_STARTUP_APPROVED_FLD_LM);

            for (int i = 0; i < items.Count; i++)
            {
                items[i].Index = i + 1;
            }
            return items;
        }

        static void AddStartupStatusWrapped(List<string> statusRows, Rgb color, string plainText)
        {
            List<string> wrapped = WrapTextTwoWidths(plainText, 76, 76);
            for (int i = 0; i < wrapped.Count; i++)
            {
                string lead = (i == 0) ? ("  " + UiCore.Bold() + UiCore.Fg(color) + UiCore.CH_SQ + " ") : ("    " + UiCore.Fg(color));
                statusRows.Add(lead + wrapped[i] + UiCore.Normal());
            }
        }

        static void MenuStartupAndProcesses()
        {
            List<string> statusRows = new List<string>();

            while (true)
            {
                List<ProcMemInfo> snap = CaptureProcessMemorySnapshot();
                List<StartupItem> startupItems = LoadStartupItems();

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(6144);
                UiCore.BeginFrame(sb, 3, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                string hdrInner = "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "АВТОЗАГРУЗКА И ТОП-10 ПРОЦЕССОВ ПО ОЗУ" + UiCore.Normal();
                UiCore.AppendPanelRow(sb, theme, hdrInner);
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад в меню", theme.Name);
                sb.Append(UiCore.CanvasEol());

                // Компактный блок Топ-10 процессов по ОЗУ (2 колонки по 5 строк, внутренняя ширина 82)
                List<string> procRows = new List<string>();
                int limit = Math.Min(10, snap.Count);
                for (int r = 0; r < 5; r++)
                {
                    string leftCol = "";
                    if (r < limit)
                    {
                        double mb = snap[r].Bytes / 1048576.0;
                        leftCol =
                            "  " + UiCore.Fg(theme.Accent) + string.Format("{0,2}. ", r + 1) +
                            UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(snap[r].Name, 21), 21) +
                            UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,7:F1} МБ", mb);
                    }
                    else
                    {
                        leftCol = new string(' ', 37);
                    }

                    string rightCol = "";
                    int r2 = r + 5;
                    if (r2 < limit)
                    {
                        double mb2 = snap[r2].Bytes / 1048576.0;
                        rightCol =
                            UiCore.Fg(theme.Accent) + string.Format("{0,2}. ", r2 + 1) +
                            UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(snap[r2].Name, 21), 21) +
                            UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,7:F1} МБ", mb2);
                    }

                    procRows.Add(
                        UiCore.PadRightAnsi(leftCol, 38) +
                        "  " + UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.TH_V + "  " +
                        rightCol);
                }
                UiCore.DrawStandaloneCard(sb, "ТОП-10 ПРОЦЕССОВ ПО ПАМЯТИ", procRows, theme.Accent);
                sb.Append(UiCore.CanvasEol());

                // Интерактивная таблица автозагрузки (внутренняя ширина 82)
                List<string> stRows = new List<string>();
                if (startupItems.Count == 0)
                {
                    stRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Записей автозагрузки в Run и папках автозагрузки не найдено.");
                }
                else
                {
                    stRows.Add(
                        " " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        PadFixed("#", 4) + " " +
                        PadFixed("Статус", 6) + "  " +
                        PadFixed("Источник", 8) + " " +
                        "Программа");

                    for (int i = 0; i < startupItems.Count; i++)
                    {
                        StartupItem it = startupItems[i];
                        string idxStr = string.Format("[{0,2}]", it.Index);
                        string stStr = it.IsEnabled ? "[ВКЛ ]" : "[ВЫКЛ]";
                        Rgb stRgb = it.IsEnabled ? UiCore.SEM_OK : UiCore.TEXT_SECONDARY;
                        Rgb nameRgb = it.IsEnabled ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;

                        string sysTag = it.IsSystem
                            ? ("  " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + "[СИСТЕМА]" + UiCore.Normal())
                            : "";
                        int maxNameLen = it.IsSystem ? 46 : 57;
                        string dispName = UiCore.TruncatePlain(it.Name, maxNameLen);

                        string row =
                            " " + UiCore.Bold() + UiCore.Fg(theme.Accent) + idxStr + UiCore.Normal() +
                            " " + UiCore.Bold() + UiCore.Fg(stRgb) + stStr + UiCore.Normal() +
                            "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(it.SourceTag, 8) +
                            " " + UiCore.Fg(nameRgb) + dispName + sysTag;
                        stRows.Add(row);
                    }
                }
                UiCore.DrawStandaloneCard(sb, "АВТОЗАГРУЗКА WINDOWS (StartupApproved)", stRows, theme.Accent);

                sb.Append(UiCore.CanvasEol());
                sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                sb.Append(UiCore.LeftMargin() + "  " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[W]" + UiCore.Normal() +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + " Игровой сторож (Game Watchdog): High Priority, обход Ядра 0 и FSO");
                sb.Append(UiCore.CanvasEol());

                if (statusRows.Count > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    for (int i = 0; i < statusRows.Count; i++)
                    {
                        sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                        sb.Append(UiCore.LeftMargin() + statusRows[i]);
                        sb.Append(UiCore.CanvasEol());
                    }
                }

                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("УПРАВЛЕНИЕ", Accent, "Номер (3) или список (2, 5) \u2014 переключить автозагрузку. W/\u0426 \u2014 Игровой сторож (Game Watchdog + FSO). 0 / Esc \u2014 назад."));
                tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Ключи реестра и ярлыки не удаляются \u2014 используется штатный StartupApproved (полная синхронизация с Диспетчером задач)."));
                tips.Add(MakeTip("СИСТЕМА", ConsoleColor.Yellow, "Элементы [СИСТЕМА] (защита, аудио, GPU, тачпад) защищены дополнительным подтверждением перед отключением."));
                DrawAdviceBox("СОВЕТ", tips);

                string stPrompt = (startupItems.Count > 0)
                    ? string.Format("Номера [1-{0}] (2, 5) | W/\u0426 \u2014 Watchdog | 0 / Esc \u2014 назад", startupItems.Count)
                    : "W/\u0426 \u2014 Game Watchdog | 0 / Esc \u2014 назад";
                UiCore.WritePrompt(stPrompt);
                bool escaped;
                string rawInput = ReadLineOrEsc(out escaped);
                if (escaped || rawInput == null)
                {
                    return;
                }

                string trimmed = rawInput.Trim();
                if (trimmed == "0")
                {
                    return;
                }
                if (trimmed.Length == 0)
                {
                    statusRows.Clear();
                    continue;
                }
                if (trimmed.Length == 1 && UiCore.NormalizeStartupCommand(trimmed[0]) == 'w')
                {
                    MenuGameWatchdog();
                    statusRows.Clear();
                    continue;
                }

                string[] tokens = trimmed.Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                List<int> selectedIndices = new List<int>();
                HashSet<int> seen = new HashSet<int>();
                List<string> invalidTokens = new List<string>();
                bool exitRequested = false;

                for (int i = 0; i < tokens.Length; i++)
                {
                    int num;
                    if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out num))
                    {
                        if (num == 0 && tokens.Length == 1)
                        {
                            exitRequested = true;
                            break;
                        }
                        if (num >= 1 && num <= startupItems.Count)
                        {
                            if (seen.Add(num)) selectedIndices.Add(num);
                        }
                        else
                        {
                            invalidTokens.Add(tokens[i]);
                        }
                    }
                    else
                    {
                        invalidTokens.Add(tokens[i]);
                    }
                }

                if (exitRequested) return;

                statusRows.Clear();
                if (selectedIndices.Count == 0)
                {
                    string errText = (startupItems.Count > 0)
                        ? ("Неверный ввод. Введи номера [1-" + startupItems.Count + "] или W, 0 / Esc.")
                        : "Список автозагрузки пуст. Введи W или 0 / Esc.";
                    AddStartupStatusWrapped(statusRows, UiCore.SEM_ERR, errText);
                    continue;
                }

                List<string> changedList = new List<string>();
                List<string> skippedList = new List<string>();
                List<string> errorList = new List<string>();

                for (int i = 0; i < selectedIndices.Count; i++)
                {
                    StartupItem target = startupItems[selectedIndices[i] - 1];
                    bool targetEnable = !target.IsEnabled;

                    if (!targetEnable && target.IsSystem)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] \u00AB" + target.Name + "\u00BB помечен как [СИСТЕМА] (защита или драйвер).", UiCore.SEM_WARN, true);
                        if (!UiCore.PromptConfirm("Отключить этот системный элемент?", false, true))
                        {
                            skippedList.Add(target.Name);
                            continue;
                        }
                    }

                    string bErr;
                    if (!EnsureDynamicRegBackup(target.ApprovedHive, target.ApprovedSubKey, target.ApprovedValueName, out bErr))
                    {
                        errorList.Add(target.Name + " (бэкап: " + bErr + ")");
                        continue;
                    }

                    bool prevCritical = CriticalWorkRunning;
                    CriticalWorkRunning = true;
                    try
                    {
                        SetStartupApprovedState(target, targetEnable);
                        changedList.Add(target.Name + " " + UiCore.CH_ARROW + " " + (targetEnable ? "[ВКЛ]" : "[ВЫКЛ]"));
                    }
                    catch (Exception ex)
                    {
                        errorList.Add(target.Name + " (" + ex.Message + ")");
                    }
                    finally
                    {
                        CriticalWorkRunning = prevCritical;
                    }
                }

                int stOk = changedList.Count;
                int stSkipped = skippedList.Count + invalidTokens.Count;
                int stErrors = errorList.Count;
                statusRows.Add(UiCore.BuildOperationSummaryLine("Итог автозагрузки", stOk, stSkipped, stErrors));

                if (changedList.Count > 0)
                    AddStartupStatusWrapped(statusRows, UiCore.SEM_OK, "Изменено: " + string.Join(", ", changedList.ToArray()));
                if (skippedList.Count > 0)
                    AddStartupStatusWrapped(statusRows, UiCore.SEM_WARN, "Отменено: " + string.Join(", ", skippedList.ToArray()));
                if (invalidTokens.Count > 0)
                    AddStartupStatusWrapped(statusRows, UiCore.SEM_WARN, "Не найдено: " + string.Join(", ", invalidTokens.ToArray()));
                if (errorList.Count > 0)
                    AddStartupStatusWrapped(statusRows, UiCore.SEM_ERR, "Ошибки: " + string.Join("; ", errorList.ToArray()));

                string stLog = string.Format("Автозагрузка: успешно={0}, пропущено={1}, ошибок={2}", stOk, stSkipped, stErrors);
                if (changedList.Count > 0) stLog += " | Изменено: " + string.Join(", ", changedList.ToArray());
                if (errorList.Count > 0) SessionLog.Warn("STARTUP", stLog + " | Ошибки: " + string.Join("; ", errorList.ToArray()));
                else SessionLog.Info("STARTUP", stLog);
            }
        }

        // ==================== [7 -> W] ИГРОВОЙ СТОРОЖ (GAME WATCHDOG) И FSO ====================
        const string FSO_TOKEN = "DISABLEDXMAXIMIZEDWINDOWEDMODE";

        static readonly string[] WatchdogExcludedProcs = new string[]
        {
            "idle", "system", "csrss", "lsass", "svchost", "dwm", "explorer", "optimizer",
            "smss", "wininit", "winlogon", "services", "registry", "memory compression",
            "secure system", "fontdrvhost", "conhost", "audiodg", "sihost", "ctfmon",
            "spoolsv", "wmiprvse", "dllhost", "taskhostw", "msmpeng", "nissrv",
            "securityhealthservice", "searchindexer", "runtimebroker", "system idle process"
        };

        static string StripExeSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string t = name.Trim();
            if (t.Equals(".exe", StringComparison.OrdinalIgnoreCase)) return "";
            if (t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && t.Length > 4)
            {
                return t.Substring(0, t.Length - 4);
            }
            return t;
        }

        static bool IsExcludedWatchdogProcess(string procName)
        {
            string baseName = StripExeSuffix(procName);
            if (baseName.Length == 0) return true;

            try
            {
                using (Process cur = Process.GetCurrentProcess())
                {
                    if (baseName.Equals(cur.ProcessName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch { }

            for (int i = 0; i < WatchdogExcludedProcs.Length; i++)
            {
                if (baseName.Equals(WatchdogExcludedProcs[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static bool TryNormalizeGameExe(string raw, out string normalized, out string err)
        {
            normalized = "";
            err = "";
            if (string.IsNullOrEmpty(raw))
            {
                err = "пустое имя файла";
                return false;
            }

            string s = raw.Trim().Trim('"').Trim();
            if (s.Length == 0)
            {
                err = "пустое имя файла";
                return false;
            }

            if (s.IndexOf('\\') >= 0 || s.IndexOf('/') >= 0)
            {
                try { s = Path.GetFileName(s); }
                catch
                {
                    err = "некорректное имя файла";
                    return false;
                }
            }

            if (string.IsNullOrEmpty(s) || s.StartsWith("#", StringComparison.Ordinal))
            {
                err = "некорректное имя процесса";
                return false;
            }

            if (s.IndexOf("..", StringComparison.Ordinal) >= 0 || s.IndexOf('|') >= 0)
            {
                err = "недопустимые символы в имени файла";
                return false;
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] < 32)
                {
                    err = "недопустимые символы в имени файла";
                    return false;
                }
                for (int k = 0; k < invalid.Length; k++)
                {
                    if (s[i] == invalid[k])
                    {
                        err = "недопустимые символы в имени файла";
                        return false;
                    }
                }
            }

            if (!s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                s = s + ".exe";
            }

            if (s.Length > 100)
            {
                err = "имя файла слишком длинное";
                return false;
            }

            string baseName = StripExeSuffix(s);
            if (baseName.Length == 0 || baseName.Trim('.').Length == 0)
            {
                err = "некорректное имя .exe";
                return false;
            }

            if (IsExcludedWatchdogProcess(baseName))
            {
                err = "системный процесс (" + s + ") защищён от добавления в Watchdog";
                return false;
            }

            normalized = s;
            return true;
        }

        static bool LoadWatchdogConfig(out WatchdogConfig cfg, out string error)
        {
            cfg = new WatchdogConfig();
            error = "";

            if (!ValidateProtectedFileSecurity(GamesListPath, "games.txt", out error))
            {
                if (!EnsureProtectedStorageReadyWithPrompt(GamesListPath, "games.txt", out error))
                {
                    return false;
                }
            }

            if (!File.Exists(GamesListPath))
            {
                return true;
            }

            try
            {
                string[] lines = File.ReadAllLines(GamesListPath, Encoding.UTF8);
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    if (l.Length == 0) continue;

                    if (l.StartsWith("#AFFINITY_SKIP_CORE0=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = l.Substring("#AFFINITY_SKIP_CORE0=".Length).Trim();
                        cfg.SkipCore0 = (val == "1");
                        continue;
                    }
                    if (l.StartsWith("#", StringComparison.Ordinal)) continue;

                    string norm, nErr;
                    if (TryNormalizeGameExe(l, out norm, out nErr))
                    {
                        if (seen.Add(norm))
                        {
                            cfg.Games.Add(norm);
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool SaveWatchdogConfig(WatchdogConfig cfg, out string error)
        {
            error = "";
            if (!EnsureProtectedStorageReadyWithPrompt(GamesListPath, "games.txt", out error))
            {
                return false;
            }

            List<string> outLines = new List<string>(cfg.Games.Count + 1);
            outLines.Add("#AFFINITY_SKIP_CORE0=" + (cfg.SkipCore0 ? "1" : "0"));
            for (int i = 0; i < cfg.Games.Count; i++)
            {
                outLines.Add(cfg.Games[i]);
            }

            return WriteProtectedFileAtomic(GamesListPath, outLines, out error);
        }

        static bool HasFsoDisabled(string layersValue)
        {
            if (string.IsNullOrEmpty(layersValue)) return false;
            string[] tokens = layersValue.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string tk = tokens[i];
                if (i == 0 && tk.StartsWith("~", StringComparison.Ordinal))
                {
                    if (tk.Length == 1) continue;
                    tk = tk.Substring(1);
                }
                if (tk.Equals(FSO_TOKEN, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static string ToggleFsoLayersValue(string existingVal, out bool newFsoDisabled)
        {
            bool hadTilde = false;
            bool hadFso = false;
            List<string> otherTokens = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(existingVal))
            {
                string[] parts = existingVal.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string tk = parts[i];
                    if (i == 0 && tk.StartsWith("~", StringComparison.Ordinal))
                    {
                        hadTilde = true;
                        if (tk.Length == 1) continue;
                        tk = tk.Substring(1);
                    }
                    if (tk.Length == 0) continue;

                    if (tk.Equals(FSO_TOKEN, StringComparison.OrdinalIgnoreCase))
                    {
                        hadFso = true;
                    }
                    else if (seen.Add(tk))
                    {
                        otherTokens.Add(tk);
                    }
                }
            }

            if (hadFso)
            {
                newFsoDisabled = false;
                if (otherTokens.Count == 0) return null;
                string joined = string.Join(" ", otherTokens.ToArray());
                return hadTilde ? ("~ " + joined) : joined;
            }

            newFsoDisabled = true;
            otherTokens.Add(FSO_TOKEN);
            return "~ " + string.Join(" ", otherTokens.ToArray());
        }

        static void AddWatchdogResult(List<string> resultRows, Rgb color, string plainText)
        {
            resultRows.Add("  " + UiCore.Fg(color) + UiCore.TruncatePlain(plainText, 78));
        }

        static HashSet<string> CaptureRunningProcessNames()
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Process[] raw = null;
            try
            {
                raw = Process.GetProcesses();
                for (int i = 0; i < raw.Length; i++)
                {
                    Process p = raw[i];
                    if (p == null) continue;
                    try
                    {
                        string pn = p.ProcessName;
                        if (!string.IsNullOrEmpty(pn)) names.Add(pn);
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        try { if (raw[i] != null) raw[i].Dispose(); }
                        catch { }
                    }
                }
            }
            return names;
        }

        static List<ProcMemInfo> CaptureUserProcessesForWatchdog()
        {
            Dictionary<string, long> memByName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            Process[] raw = null;
            try
            {
                raw = Process.GetProcesses();
                for (int i = 0; i < raw.Length; i++)
                {
                    Process p = raw[i];
                    if (p == null) continue;
                    try
                    {
                        string pn = p.ProcessName;
                        if (string.IsNullOrEmpty(pn)) continue;
                        if (IsExcludedWatchdogProcess(pn)) continue;

                        bool isSession0 = false;
                        try { isSession0 = (p.SessionId == 0); }
                        catch { isSession0 = false; }
                        if (isSession0) continue;

                        long ws = 0;
                        try { ws = p.WorkingSet64; }
                        catch { }

                        long prev;
                        if (!memByName.TryGetValue(pn, out prev) || ws > prev)
                        {
                            memByName[pn] = ws;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        try { if (raw[i] != null) raw[i].Dispose(); }
                        catch { }
                    }
                }
            }

            List<ProcMemInfo> list = new List<ProcMemInfo>(memByName.Count);
            foreach (KeyValuePair<string, long> kv in memByName)
            {
                list.Add(new ProcMemInfo { Name = kv.Key, Bytes = kv.Value });
            }
            list.Sort(delegate(ProcMemInfo a, ProcMemInfo b)
            {
                int cmp = b.Bytes.CompareTo(a.Bytes);
                if (cmp != 0) return cmp;
                return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            });
            return list;
        }

        static void HandleWatchdogAddGame(WatchdogConfig cfg, List<string> resultRows)
        {
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Добавление игры в Watchdog:", UiCore.CurrentTheme.Accent, true);
            UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Выбрать из списка запущенных процессов (без системных)", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Ввести имя .exe вручную (например: cs2.exe)", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("    [0] Отмена", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteInlinePrompt("Выбор [0-2] | Esc \u2014 отмена");

            bool mEsc;
            string mRaw = ReadLineOrEsc(out mEsc);
            if (mEsc || mRaw == null) return;
            string mCh = mRaw.Trim();

            if (mCh == "2")
            {
                UiCore.WriteInlinePrompt("Имя процесса (пример: dota2.exe) | Esc \u2014 отмена");
                bool nEsc;
                string nRaw = ReadLineOrEsc(out nEsc);
                if (nEsc || nRaw == null || nRaw.Trim().Length == 0) return;

                string norm, nErr;
                if (!TryNormalizeGameExe(nRaw, out norm, out nErr))
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] " + nErr);
                    return;
                }

                for (int i = 0; i < cfg.Games.Count; i++)
                {
                    if (cfg.Games[i].Equals(norm, StringComparison.OrdinalIgnoreCase))
                    {
                        AddWatchdogResult(resultRows, UiCore.SEM_WARN, norm + " уже есть в списке Watchdog.");
                        return;
                    }
                }

                cfg.Games.Add(norm);
                string sErr;
                if (SaveWatchdogConfig(cfg, out sErr))
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_OK, "[OK] Добавлено в games.txt: " + norm);
                    SessionLog.Info("WATCHDOG", "Добавлена игра: " + norm);
                }
                else
                {
                    cfg.Games.RemoveAt(cfg.Games.Count - 1);
                    AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Не удалось сохранить games.txt: " + sErr);
                    SessionLog.Error("WATCHDOG", "Ошибка сохранения games.txt при добавлении " + norm + ": " + sErr);
                }
                return;
            }

            if (mCh != "1")
            {
                if (mCh != "0" && mCh.Length > 0)
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_ERR, "Неверный ввод. Доступно [0-2] (Esc \u2014 отмена).");
                }
                return;
            }

            string pickErr = "";
            while (true)
            {
                List<ProcMemInfo> procs = CaptureUserProcessesForWatchdog();
                int showCount = Math.Min(24, procs.Count);
                if (showCount == 0)
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_WARN, "Подходящих пользовательских процессов не найдено.");
                    return;
                }

                HashSet<string> existingBases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < cfg.Games.Count; i++)
                {
                    existingBases.Add(StripExeSuffix(cfg.Games[i]));
                }

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(4096);
                UiCore.BeginFrame(sb, 3, false);
                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ВЫБОР ИГРЫ ИЗ ТЕКУЩИХ ПОЛЬЗОВАТЕЛЬСКИХ ПРОЦЕССОВ" + UiCore.Normal());
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Отмена", theme.Name);
                sb.Append(UiCore.CanvasEol());

                List<string> pRows = new List<string>();
                int half = (showCount + 1) / 2;
                for (int r = 0; r < half; r++)
                {
                    ProcMemInfo left = procs[r];
                    bool leftIn = existingBases.Contains(left.Name);
                    string leftIdx = string.Format("[{0,2}]", r + 1);
                    string leftTag = leftIn ? "*" : " ";
                    string leftCol =
                        " " + UiCore.Bold() + UiCore.Fg(theme.Accent) + leftIdx + UiCore.Normal() +
                        UiCore.Fg(leftIn ? UiCore.SEM_OK : UiCore.TEXT_PRIMARY) + leftTag +
                        PadFixed(UiCore.TruncatePlain(left.Name + ".exe", 21), 21) +
                        UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,6:F0} МБ", left.Bytes / 1048576.0);

                    string rightCol = "";
                    int r2 = r + half;
                    if (r2 < showCount)
                    {
                        ProcMemInfo right = procs[r2];
                        bool rightIn = existingBases.Contains(right.Name);
                        string rightIdx = string.Format("[{0,2}]", r2 + 1);
                        string rightTag = rightIn ? "*" : " ";
                        rightCol =
                            UiCore.Bold() + UiCore.Fg(theme.Accent) + rightIdx + UiCore.Normal() +
                            UiCore.Fg(rightIn ? UiCore.SEM_OK : UiCore.TEXT_PRIMARY) + rightTag +
                            PadFixed(UiCore.TruncatePlain(right.Name + ".exe", 21), 21) +
                            UiCore.Fg(UiCore.TEXT_SECONDARY) + string.Format("{0,6:F0} МБ", right.Bytes / 1048576.0);
                    }

                    pRows.Add(
                        UiCore.PadRightAnsi(leftCol, 39) +
                        " " + UiCore.Fg(UiCore.BORDER_MUTED) + UiCore.TH_V + " " +
                        rightCol);
                }
                pRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Символ * означает, что процесс уже добавлен в games.txt.");
                UiCore.DrawStandaloneCard(sb, "ЗАПУЩЕННЫЕ ПРОЦЕССЫ (ТОП-" + showCount + " ПО ОЗУ)", pRows, theme.Accent);
                UiCore.FlushFrame(sb);

                if (pickErr.Length > 0)
                {
                    UiCore.WriteLine("  " + pickErr, UiCore.SEM_ERR, false);
                }

                UiCore.WritePrompt(string.Format("Номера для добавления [1-{0}] (пример: 1, 3) | 0 / Esc \u2014 отмена", showCount));
                bool pEsc;
                string pRaw = ReadLineOrEsc(out pEsc);
                if (pEsc || pRaw == null) return;
                string pTrim = pRaw.Trim();
                if (pTrim == "0") return;
                if (pTrim.Length == 0)
                {
                    pickErr = "";
                    continue;
                }

                string[] tokens = pTrim.Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                List<string> added = new List<string>();
                int validPicked = 0;
                for (int i = 0; i < tokens.Length; i++)
                {
                    int idx;
                    if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) &&
                        idx >= 1 && idx <= showCount)
                    {
                        validPicked++;
                        string norm, nErr;
                        if (TryNormalizeGameExe(procs[idx - 1].Name + ".exe", out norm, out nErr))
                        {
                            bool exists = false;
                            for (int k = 0; k < cfg.Games.Count; k++)
                            {
                                if (cfg.Games[k].Equals(norm, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                            }
                            if (!exists)
                            {
                                cfg.Games.Add(norm);
                                added.Add(norm);
                            }
                        }
                    }
                }

                if (validPicked == 0)
                {
                    pickErr = string.Format("Неверный ввод. Введи номера [1-{0}] или 0 (Esc \u2014 отмена).", showCount);
                    continue;
                }

                if (added.Count == 0)
                {
                    pickErr = "Выбранные процессы уже есть в списке games.txt (0 / Esc \u2014 отмена).";
                    continue;
                }

                string saveErr;
                if (SaveWatchdogConfig(cfg, out saveErr))
                {
                    string addedStr = string.Join(", ", added.ToArray());
                    AddWatchdogResult(resultRows, UiCore.SEM_OK, "[OK] Добавлено: " + addedStr);
                    SessionLog.Info("WATCHDOG", "Добавлены игры: " + addedStr);
                }
                else
                {
                    for (int i = 0; i < added.Count; i++) cfg.Games.Remove(added[i]);
                    AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Не удалось сохранить games.txt: " + saveErr);
                    SessionLog.Error("WATCHDOG", "Ошибка сохранения games.txt: " + saveErr);
                }
                return;
            }
        }

        static void HandleWatchdogRemoveGame(WatchdogConfig cfg, List<string> resultRows)
        {
            if (cfg.Games.Count == 0)
            {
                AddWatchdogResult(resultRows, UiCore.SEM_WARN, "Список games.txt пуст \u2014 удалять нечего.");
                return;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt(string.Format("Номера игр для удаления [1-{0}] (пример: 1, 2) | 0 / Esc \u2014 отмена", cfg.Games.Count));
            bool rEsc;
            string rRaw = ReadLineOrEsc(out rEsc);
            if (rEsc || rRaw == null) return;
            string rTrim = rRaw.Trim();
            if (rTrim == "0" || rTrim.Length == 0) return;

            string[] tokens = rTrim.Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            HashSet<int> toRemoveIdx = new HashSet<int>();
            for (int i = 0; i < tokens.Length; i++)
            {
                int idx;
                if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) &&
                    idx >= 1 && idx <= cfg.Games.Count)
                {
                    toRemoveIdx.Add(idx - 1);
                }
            }

            if (toRemoveIdx.Count == 0)
            {
                AddWatchdogResult(resultRows, UiCore.SEM_WARN, "Некорректные номера \u2014 список не изменён.");
                return;
            }

            List<string> backupList = new List<string>(cfg.Games);
            List<string> removedNames = new List<string>();
            List<string> kept = new List<string>();
            for (int i = 0; i < cfg.Games.Count; i++)
            {
                if (toRemoveIdx.Contains(i)) removedNames.Add(cfg.Games[i]);
                else kept.Add(cfg.Games[i]);
            }

            cfg.Games = kept;
            string sErr;
            if (SaveWatchdogConfig(cfg, out sErr))
            {
                string remStr = string.Join(", ", removedNames.ToArray());
                AddWatchdogResult(resultRows, UiCore.SEM_OK, "[OK] Удалено: " + remStr);
                SessionLog.Info("WATCHDOG", "Удалены игры: " + remStr);
            }
            else
            {
                cfg.Games = backupList;
                AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Не удалось сохранить games.txt: " + sErr);
                SessionLog.Error("WATCHDOG", "Ошибка сохранения games.txt при удалении: " + sErr);
            }
        }

        static List<RunningGameTarget> FindRunningListedGames(WatchdogConfig cfg)
        {
            List<RunningGameTarget> list = new List<RunningGameTarget>();
            if (cfg == null || cfg.Games.Count == 0) return list;

            HashSet<string> wantedBases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cfg.Games.Count; i++)
            {
                wantedBases.Add(StripExeSuffix(cfg.Games[i]));
            }

            Process[] raw = null;
            try
            {
                raw = Process.GetProcesses();
                HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < raw.Length; i++)
                {
                    Process p = raw[i];
                    if (p == null) continue;
                    try
                    {
                        string pn = p.ProcessName;
                        if (string.IsNullOrEmpty(pn) || !wantedBases.Contains(pn)) continue;

                        RunningGameTarget t = new RunningGameTarget();
                        t.ProcessName = pn + ".exe";
                        t.Pid = p.Id;

                        try
                        {
                            string path = p.MainModule.FileName;
                            if (!string.IsNullOrEmpty(path))
                            {
                                t.ExePath = path;
                                t.PathAccessDenied = false;
                                string curLayer = GetRegStr(RegistryHive.CurrentUser, REG_APPCOMPAT_LAYERS, path, "");
                                t.FsoDisabled = HasFsoDisabled(curLayer);
                            }
                            else
                            {
                                t.PathAccessDenied = true;
                            }
                        }
                        catch (Win32Exception)
                        {
                            t.PathAccessDenied = true;
                        }
                        catch (InvalidOperationException)
                        {
                            t.PathAccessDenied = true;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            t.PathAccessDenied = true;
                        }

                        string dedupKey = t.PathAccessDenied ? ("DENIED|" + pn) : ("PATH|" + t.ExePath);
                        if (seenKeys.Add(dedupKey))
                        {
                            list.Add(t);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (raw != null)
                {
                    for (int i = 0; i < raw.Length; i++)
                    {
                        try { if (raw[i] != null) raw[i].Dispose(); }
                        catch { }
                    }
                }
            }

            list.Sort(delegate(RunningGameTarget a, RunningGameTarget b)
            {
                return StringComparer.OrdinalIgnoreCase.Compare(a.ProcessName, b.ProcessName);
            });
            for (int i = 0; i < list.Count; i++) list[i].Index = i + 1;
            return list;
        }

        static void ApplyFsoToggleForPath(string exePath, List<string> resultRows)
        {
            if (!IsValidFsoExeValueName(exePath))
            {
                AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Некорректный путь к .exe файлу.");
                return;
            }

            string bErr;
            if (!EnsureDynamicRegBackup(RegistryHive.CurrentUser, REG_APPCOMPAT_LAYERS, exePath, out bErr))
            {
                AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[БЭКАП] " + bErr + " \u2014 изменение FSO отменено");
                return;
            }

            string existing = GetRegStr(RegistryHive.CurrentUser, REG_APPCOMPAT_LAYERS, exePath, "");
            bool newDisabled;
            string newVal = ToggleFsoLayersValue(existing, out newDisabled);

            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                if (newVal == null)
                {
                    DeleteRegValue(RegistryHive.CurrentUser, REG_APPCOMPAT_LAYERS, exePath);
                }
                else
                {
                    SetRegStrKind(RegistryHive.CurrentUser, REG_APPCOMPAT_LAYERS, exePath, newVal, RegistryValueKind.String);
                }

                string fname = Path.GetFileName(exePath);
                if (newDisabled)
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_OK,
                        "[OK] FSO отключён (" + FSO_TOKEN + ") для " + fname);
                    SessionLog.Info("FSO", "FSO отключён для " + exePath);
                }
                else
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_OK,
                        "[OK] FSO возвращён к стандарту для " + fname + (newVal != null ? " (другие флаги сохранены)" : ""));
                    SessionLog.Info("FSO", "FSO возвращён к стандарту для " + exePath);
                }
            }
            catch (UnauthorizedAccessException)
            {
                AddWatchdogResult(resultRows, UiCore.SEM_WARN, "[НЕТ ПРАВ] Нет доступа к ветке AppCompatFlags\\Layers.");
                SessionLog.Warn("FSO", "Нет доступа к AppCompatFlags\\Layers для " + exePath);
            }
            catch (SecurityException)
            {
                AddWatchdogResult(resultRows, UiCore.SEM_WARN, "[НЕТ ПРАВ] Нет доступа к ветке AppCompatFlags\\Layers.");
                SessionLog.Warn("FSO", "Нет прав к AppCompatFlags\\Layers для " + exePath);
            }
            catch (Exception ex)
            {
                AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Запись FSO: " + ex.Message);
                SessionLog.Error("FSO", "Ошибка записи FSO для " + exePath, ex);
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
        }

        static void HandleWatchdogFsoMenu(WatchdogConfig cfg, List<string> resultRows)
        {
            string fsoStatus = "";
            Rgb fsoStatusCol = UiCore.SEM_ERR;

            while (true)
            {
                List<RunningGameTarget> running = FindRunningListedGames(cfg);

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(4096);
                UiCore.BeginFrame(sb, 3, false);
                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "УПРАВЛЕНИЕ FSO (DisableFullscreenOptimizations)" + UiCore.Normal());
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад", theme.Name);
                sb.Append(UiCore.CanvasEol());

                List<string> fRows = new List<string>();
                if (running.Count == 0)
                {
                    fRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Запущенных игр из games.txt сейчас не обнаружено.");
                    fRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Можно выбрать [P] и указать полный путь к .exe вручную.");
                }
                else
                {
                    fRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        PadFixed("#", 4) + " " +
                        PadFixed("Процесс", 17) + " " +
                        PadFixed("Статус FSO", 20) + " " +
                        "Путь (.exe)");

                    for (int i = 0; i < running.Count; i++)
                    {
                        RunningGameTarget t = running[i];
                        string idxStr = string.Format("[{0}]", t.Index);
                        string stStr;
                        Rgb stCol;
                        string pathDisp;

                        if (t.PathAccessDenied)
                        {
                            stStr = "[НЕТ ДОСТУПА К ПУТИ]";
                            stCol = UiCore.SEM_WARN;
                            pathDisp = "Античит / нет прав (используй [P])";
                        }
                        else if (t.FsoDisabled)
                        {
                            stStr = "[FSO ОТКЛЮЧЁН]";
                            stCol = UiCore.SEM_OK;
                            pathDisp = t.ExePath;
                        }
                        else
                        {
                            stStr = "[СТАНДАРТ ОС]";
                            stCol = UiCore.TEXT_SECONDARY;
                            pathDisp = t.ExePath;
                        }

                        fRows.Add(
                            "  " + UiCore.Bold() + UiCore.Fg(theme.Accent) + PadFixed(idxStr, 4) + UiCore.Normal() +
                            " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(t.ProcessName, 17), 17) +
                            " " + UiCore.Bold() + UiCore.Fg(stCol) + PadFixed(UiCore.TruncatePlain(stStr, 20), 20) + UiCore.Normal() +
                            " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(pathDisp, 35));
                    }
                }
                UiCore.DrawStandaloneCard(sb, "ЗАПУЩЕННЫЕ ИГРЫ ИЗ СПИСКА (HKCU\\...\\AppCompatFlags\\Layers)", fRows, theme.Accent);
                UiCore.FlushFrame(sb);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[P]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Указать полный путь к .exe вручную (переключить FSO)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0] Назад в меню Watchdog", UiCore.TEXT_SECONDARY, false);

                if (fsoStatus.Length > 0)
                {
                    UiCore.WriteLine("  " + UiCore.TruncatePlain(fsoStatus, 78), fsoStatusCol, false);
                }

                string pText = (running.Count > 0)
                    ? string.Format("Номер [1-{0}] | P/\u041F/\u0417 \u2014 путь вручную | 0 / Esc \u2014 назад", running.Count)
                    : "P/\u041F/\u0417 \u2014 путь вручную | 0 / Esc \u2014 назад";
                UiCore.WritePrompt(pText);

                bool escaped;
                string raw = ReadLineOrEsc(out escaped);
                if (escaped || raw == null) return;
                string trim = raw.Trim();
                if (trim == "0") return;
                if (trim.Length == 0)
                {
                    fsoStatus = "";
                    continue;
                }

                fsoStatus = "";
                if (trim.Length == 1 && UiCore.NormalizeWatchdogFsoCommand(trim[0]) == 'p')
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteInlinePrompt("Полный путь к .exe | Esc \u2014 отмена");
                    bool pathEsc;
                    string pathRaw = ReadLineOrEsc(260, out pathEsc);
                    if (pathEsc || pathRaw == null) continue;
                    string cleanPath = pathRaw.Trim().Trim('"').Trim();
                    if (cleanPath.Length == 0) continue;

                    try
                    {
                        cleanPath = Path.GetFullPath(cleanPath);
                    }
                    catch
                    {
                        fsoStatus = "[ОШИБКА] Некорректный формат пути к файлу.";
                        fsoStatusCol = UiCore.SEM_ERR;
                        continue;
                    }

                    if (!IsValidFsoExeValueName(cleanPath))
                    {
                        fsoStatus = "[ОШИБКА] Укажи абсолютный путь вида C:\\...\\game.exe.";
                        fsoStatusCol = UiCore.SEM_ERR;
                        continue;
                    }

                    if (!File.Exists(cleanPath))
                    {
                        fsoStatus = "[НЕ НАЙДЕН] Файл не существует: " + UiCore.TruncatePlain(cleanPath, 44);
                        fsoStatusCol = UiCore.SEM_WARN;
                        continue;
                    }

                    ApplyFsoToggleForPath(cleanPath, resultRows);
                    return;
                }

                int pick;
                if (int.TryParse(trim, NumberStyles.Integer, CultureInfo.InvariantCulture, out pick) &&
                    pick >= 1 && pick <= running.Count)
                {
                    RunningGameTarget target = running[pick - 1];
                    if (target.PathAccessDenied)
                    {
                        fsoStatus = "[НЕТ ДОСТУПА К ПУТИ] " + target.ProcessName + ": античит/права блокируют MainModule (используй [P]).";
                        fsoStatusCol = UiCore.SEM_WARN;
                        continue;
                    }
                    ApplyFsoToggleForPath(target.ExePath, resultRows);
                    return;
                }

                fsoStatus = (running.Count > 0)
                    ? string.Format("Неверный ввод. Доступно [1-{0}], P или 0 (Esc \u2014 назад).", running.Count)
                    : "Неверный ввод. Доступно P или 0 (Esc \u2014 назад).";
                fsoStatusCol = UiCore.SEM_ERR;
            }
        }

        static ulong ReadAffinityUlong(IntPtr ptr)
        {
            if (IntPtr.Size == 8) return unchecked((ulong)ptr.ToInt64());
            return unchecked((uint)ptr.ToInt32());
        }

        static string FormatProcessPriority(ProcessPriorityClass prio)
        {
            switch (prio)
            {
                case ProcessPriorityClass.High:        return "Высокий";
                case ProcessPriorityClass.AboveNormal: return "Выше норм.";
                case ProcessPriorityClass.Normal:      return "Обычный";
                case ProcessPriorityClass.BelowNormal: return "Ниже норм.";
                case ProcessPriorityClass.Idle:        return "Низкий";
                case ProcessPriorityClass.RealTime:    return "Реал.вр.";
                default:                               return "\u2014";
            }
        }

        static string FormatWatchdogCores(ulong curAff, ulong allCoresMask, ulong skipCore0Mask, int physCoreCount)
        {
            if (curAff == 0UL) return "\u2014";
            if (skipCore0Mask != 0UL && curAff == skipCore0Mask && physCoreCount >= 4)
            {
                return string.Format("C1..C{0}", physCoreCount - 1);
            }
            if (allCoresMask != 0UL && curAff == allCoresMask)
            {
                return string.Format("Все ({0})", NativeApi.CountBits(curAff));
            }
            return string.Format("{0} пот.", NativeApi.CountBits(curAff));
        }

        static List<WatchdogRow> PollAndOptimizeWatchdog(
            WatchdogConfig cfg,
            bool effectiveSkipCore0,
            ulong allCoresMask,
            ulong skipCore0Mask,
            IntPtr affinityPtr,
            int physCoreCount,
            out int activeCount)
        {
            activeCount = 0;
            List<WatchdogRow> rows = new List<WatchdogRow>();

            Process[] allProcs = null;
            try
            {
                allProcs = Process.GetProcesses();
                Dictionary<string, List<Process>> byName = new Dictionary<string, List<Process>>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < allProcs.Length; i++)
                {
                    Process p = allProcs[i];
                    if (p == null) continue;
                    string pn = null;
                    try { pn = p.ProcessName; }
                    catch { continue; }
                    if (string.IsNullOrEmpty(pn)) continue;

                    List<Process> bucket;
                    if (!byName.TryGetValue(pn, out bucket))
                    {
                        bucket = new List<Process>();
                        byName[pn] = bucket;
                    }
                    bucket.Add(p);
                }

                for (int g = 0; g < cfg.Games.Count; g++)
                {
                    string gameExe = cfg.Games[g];
                    string baseName = StripExeSuffix(gameExe);

                    List<Process> matches;
                    if (!byName.TryGetValue(baseName, out matches) || matches.Count == 0)
                    {
                        WatchdogRow waitRow = new WatchdogRow();
                        waitRow.GameName = gameExe;
                        waitRow.IsRunning = false;
                        waitRow.Pid = 0;
                        waitRow.PriorityText = "\u2014";
                        waitRow.CoresText = "\u2014";
                        waitRow.RamText = "   \u2014";
                        waitRow.StatusText = "Ожидание...";
                        waitRow.StatusColor = UiCore.TEXT_DIM;
                        rows.Add(waitRow);
                        continue;
                    }

                    for (int m = 0; m < matches.Count; m++)
                    {
                        Process p = matches[m];
                        WatchdogRow row = new WatchdogRow();
                        row.GameName = gameExe;
                        row.IsRunning = true;
                        row.Pid = 0;
                        row.PriorityText = "\u2014";
                        row.CoresText = "\u2014";
                        row.RamText = "   \u2014";

                        try { row.Pid = p.Id; }
                        catch { }

                        try
                        {
                            double mb = p.WorkingSet64 / 1048576.0;
                            row.RamText = string.Format(CultureInfo.InvariantCulture, "{0,6:F0} МБ", mb);
                        }
                        catch { }

                        bool protectedByAc = false;
                        bool exited = false;

                        try
                        {
                            if (p.HasExited)
                            {
                                exited = true;
                            }
                            else
                            {
                                ProcessPriorityClass curPrio = p.PriorityClass;
                                if (curPrio != ProcessPriorityClass.High)
                                {
                                    p.PriorityClass = ProcessPriorityClass.High;
                                    curPrio = ProcessPriorityClass.High;
                                }
                                row.PriorityText = FormatProcessPriority(curPrio);

                                if (effectiveSkipCore0)
                                {
                                    ulong curAff = ReadAffinityUlong(p.ProcessorAffinity);
                                    ulong core0Bits = allCoresMask & ~skipCore0Mask;
                                    ulong targetAff = curAff & ~core0Bits;
                                    if (targetAff != 0UL && curAff != targetAff)
                                    {
                                        IntPtr targetPtr = (IntPtr.Size == 8)
                                            ? new IntPtr(unchecked((long)targetAff))
                                            : new IntPtr(unchecked((int)targetAff));
                                        p.ProcessorAffinity = targetPtr;
                                        curAff = targetAff;
                                    }
                                    row.CoresText = FormatWatchdogCores(curAff, allCoresMask, skipCore0Mask, physCoreCount);
                                }
                                else
                                {
                                    try
                                    {
                                        ulong curAff = ReadAffinityUlong(p.ProcessorAffinity);
                                        row.CoresText = FormatWatchdogCores(curAff, allCoresMask, skipCore0Mask, physCoreCount);
                                    }
                                    catch (Win32Exception) { row.CoresText = "\u2014"; }
                                    catch (UnauthorizedAccessException) { row.CoresText = "\u2014"; }
                                    catch (InvalidOperationException) { exited = true; }
                                }
                            }
                        }
                        catch (Win32Exception)
                        {
                            protectedByAc = true;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            protectedByAc = true;
                        }
                        catch (InvalidOperationException)
                        {
                            bool isEx = true;
                            try { isEx = p.HasExited; }
                            catch { }
                            if (isEx) exited = true;
                            else protectedByAc = true;
                        }

                        if (exited)
                        {
                            row.StatusText = "[ЗАВЕРШЁН]";
                            row.StatusColor = UiCore.TEXT_SECONDARY;
                        }
                        else if (protectedByAc)
                        {
                            activeCount++;
                            row.StatusText = "[ЗАЩИТА А/Ч]";
                            row.StatusColor = UiCore.SEM_WARN;
                        }
                        else
                        {
                            activeCount++;
                            row.StatusText = effectiveSkipCore0 ? "[OK: HIGH, -C0]" : "[OK: HIGH]";
                            row.StatusColor = UiCore.SEM_OK;
                        }

                        rows.Add(row);
                    }
                }
            }
            catch { }
            finally
            {
                if (allProcs != null)
                {
                    for (int i = 0; i < allProcs.Length; i++)
                    {
                        try { if (allProcs[i] != null) allProcs[i].Dispose(); }
                        catch { }
                    }
                }
            }

            return rows;
        }

        static void RunGameWatchdogLive(WatchdogConfig cfg, List<ulong> coreMasks, bool canSkipCore0, ulong allCoresMask, ulong skipCore0Mask)
        {
            if (cfg.Games.Count == 0)
            {
                UiCore.BeginScreen("ЖИВОЙ РЕЖИМ GAME WATCHDOG");
                UiCore.WriteLine("  [!] Список игр games.txt пуст. Сначала добавь хотя бы одну игру в пункте [2].", UiCore.SEM_WARN, true);
                Pause();
                return;
            }

            bool effectiveSkipCore0 = cfg.SkipCore0 && canSkipCore0 && skipCore0Mask != 0UL;
            SessionLog.Info("WATCHDOG", string.Format("Старт живого наблюдения: игр={0}, ОбходЯдра0={1}", cfg.Games.Count, effectiveSkipCore0 ? "ВКЛ" : "ВЫКЛ"));
            IntPtr affinityPtr = (IntPtr.Size == 8)
                ? new IntPtr(unchecked((long)skipCore0Mask))
                : new IntPtr(unchecked((int)skipCore0Mask));

            Stopwatch sw = Stopwatch.StartNew();
            long lastPollMs = -2000;
            int lastWinW = -1;
            int lastWinH = -1;
            bool firstFrame = true;
            bool cursorHidden = false;

            try
            {
                if (UiCore.TrueColorEnabled)
                {
                    UiCore.HideCursor();
                    cursorHidden = true;
                }

                while (true)
                {
                    if (!Console.IsInputRedirected)
                    {
                        while (Console.KeyAvailable)
                        {
                            ConsoleKeyInfo ki = Console.ReadKey(true);
                            if (IsIgnoredSystemKey(ki.Key)) continue;
                            bool hasCtrlOrAlt = (ki.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0;
                            if (ki.Key == ConsoleKey.Escape ||
                                (!hasCtrlOrAlt && UiCore.NormalizeWatchdogLiveCommand(ki.KeyChar) == 'q'))
                            {
                                return;
                            }
                        }
                    }

                    int curW, curH;
                    UiCore.GetWindowSizeSafe(out curW, out curH);
                    bool resized = (curW != lastWinW || curH != lastWinH);
                    long nowMs = sw.ElapsedMilliseconds;

                    if (firstFrame || resized || (nowMs - lastPollMs >= 2000))
                    {
                        lastWinW = curW;
                        lastWinH = curH;
                        lastPollMs = nowMs;

                        int activeCount;
                        List<WatchdogRow> rows = PollAndOptimizeWatchdog(
                            cfg, effectiveSkipCore0, allCoresMask, skipCore0Mask, affinityPtr, coreMasks.Count, out activeCount);

                        UiTheme theme = UiCore.CurrentTheme;
                        StringBuilder sb = new StringBuilder(6144);

                        bool overflowsWindow = (17 + rows.Count >= curH);
                        if (firstFrame || resized || overflowsWindow || !UiCore.TrueColorEnabled)
                        {
                            UiCore.BeginFrame(sb, 4, false);
                            firstFrame = false;
                        }
                        else
                        {
                            HudLayout layout = UiCore.ComputeHudLayout(4, false);
                            sb.Append(UiCore.CanvasBase());
                            sb.Append("\u001b[H");
                            for (int pt = 0; pt < layout.PadTop; pt++)
                            {
                                sb.Append(UiCore.CanvasEol());
                            }
                        }

                        UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                        UiCore.AppendPanelRow(sb, theme,
                            "  " + UiCore.Fg(UiCore.SEM_OK) + UiCore.CH_DOT + " " +
                            UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "GAME WATCHDOG: ЖИВОЕ НАБЛЮДЕНИЕ (ОПРОС 2 СЕК.)" + UiCore.Normal());

                        string affTag = effectiveSkipCore0
                            ? string.Format("Обход Ядра 0: ВКЛ (C1..C{0})", coreMasks.Count - 1)
                            : "Обход Ядра 0: ВЫКЛ";
                        string subInfo = string.Format("  Приоритет: High  \u2022  {0}  \u2022  Активных: {1}  \u2022  {2}",
                            affTag, activeCount, DateTime.Now.ToString("HH:mm:ss"));
                        UiCore.AppendPanelRow(sb, theme, UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(subInfo, 80));
                        UiCore.AppendHudBottom(sb, theme, "Esc / Q / \u0419", "Остановить и выйти", "WATCHDOG LIVE");
                        sb.Append(UiCore.CanvasEol());

                        // Таблица Watchdog (внутренняя ширина 82: 1+18+1+7+1+10+1+10+1+10+1+19 = 80)
                        List<string> tRows = new List<string>(rows.Count + 1);
                        tRows.Add(
                            " " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                            PadFixed("Процесс", 18) + " " +
                            PadFixed("PID", 7) + " " +
                            PadFixed("Приоритет", 10) + " " +
                            PadFixed("Ядра", 10) + " " +
                            PadFixed("ОЗУ", 10) + " " +
                            PadFixed("Статус", 19));

                        for (int i = 0; i < rows.Count; i++)
                        {
                            WatchdogRow r = rows[i];
                            string pidStr = r.IsRunning && r.Pid > 0 ? r.Pid.ToString(CultureInfo.InvariantCulture) : "\u2014";
                            Rgb nameCol = r.IsRunning ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;
                            Rgb dataCol = r.IsRunning ? UiCore.TEXT_PRIMARY : UiCore.TEXT_DIM;

                            tRows.Add(
                                " " + UiCore.Fg(nameCol) + PadFixed(UiCore.TruncatePlain(r.GameName, 18), 18) +
                                " " + UiCore.Fg(dataCol) + PadFixed(pidStr, 7) +
                                " " + UiCore.Fg(dataCol) + PadFixed(UiCore.TruncatePlain(r.PriorityText, 10), 10) +
                                " " + UiCore.Fg(dataCol) + PadFixed(UiCore.TruncatePlain(r.CoresText, 10), 10) +
                                " " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(UiCore.TruncatePlain(r.RamText, 10), 10) +
                                " " + (r.IsRunning ? UiCore.Bold() : "") + UiCore.Fg(r.StatusColor) + PadFixed(UiCore.TruncatePlain(r.StatusText, 19), 19) + UiCore.Normal());
                        }
                        UiCore.DrawStandaloneCard(sb, "МОНИТОРИНГ ПРОЦЕССОВ ИЗ games.txt", tRows, theme.Accent);

                        sb.Append(UiCore.CanvasEol());
                        sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                        sb.Append(UiCore.LeftMargin() + "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                            "Наблюдение работает только пока открыт этот экран. Нажми Esc, Q или \u0419 для выхода.");
                        sb.Append(UiCore.CanvasEol());

                        if (UiCore.TrueColorEnabled)
                        {
                            sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                            sb.Append("\u001b[J");
                        }

                        UiCore.FlushFrame(sb);

                        if (Console.IsInputRedirected) return;
                    }

                    Thread.Sleep(100);
                }
            }
            finally
            {
                SessionLog.Info("WATCHDOG", "Остановка живого наблюдения");
                if (cursorHidden) UiCore.ShowCursor();
                UiCore.RestoreCanvasState();
            }
        }

        static void MenuGameWatchdog()
        {
            List<ulong> coreMasks = NativeApi.GetPhysicalCoreMasks();
            ulong allCoresMask = 0UL;
            for (int i = 0; i < coreMasks.Count; i++) allCoresMask |= coreMasks[i];
            ulong core0Mask = (coreMasks.Count > 0) ? coreMasks[0] : 0UL;
            ulong skipCore0Mask = allCoresMask & ~core0Mask;
            bool canSkipCore0 = (Environment.ProcessorCount <= 64 && coreMasks.Count >= 4 && skipCore0Mask != 0UL);

            List<string> resultRows = new List<string>();

            while (true)
            {
                WatchdogConfig cfg;
                string cfgErr;
                bool cfgOk = LoadWatchdogConfig(out cfg, out cfgErr);
                if (!cfgOk)
                {
                    UiCore.BeginScreen("ИГРОВОЙ СТОРОЖ (GAME WATCHDOG И FSO)");
                    UiCore.WriteLine("  [!] Ошибка безопасности/чтения games.txt: " + cfgErr, UiCore.SEM_ERR, true);
                    Pause();
                    return;
                }

                HashSet<string> runningNames = CaptureRunningProcessNames();

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(6144);
                UiCore.BeginFrame(sb, 4, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ИГРОВОЙ СТОРОЖ (GAME WATCHDOG) И НАСТРОЙКА FSO" + UiCore.Normal());

                string affStatus;
                if (!canSkipCore0)
                {
                    affStatus = (Environment.ProcessorCount > 64)
                        ? "Обход Ядра 0: Н/Д (>64 потоков)"
                        : string.Format("Обход Ядра 0: Н/Д ({0} физ. ядер, нужно >=4)", coreMasks.Count);
                }
                else
                {
                    affStatus = cfg.SkipCore0
                        ? string.Format("Обход Ядра 0: ВКЛ (C1..C{0})", coreMasks.Count - 1)
                        : "Обход Ядра 0: ВЫКЛ";
                }
                string metaLine = string.Format("  Игр в списке: {0}  \u2022  {1}", cfg.Games.Count, affStatus);
                UiCore.AppendPanelRow(sb, theme, UiCore.Fg(UiCore.TEXT_SECONDARY) + UiCore.TruncatePlain(metaLine, 80));
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад в меню [7]", theme.Name);
                sb.Append(UiCore.CanvasEol());

                List<string> gRows = new List<string>();
                if (cfg.Games.Count == 0)
                {
                    gRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Список games.txt пуст. Нажми [2], чтобы добавить игры (.exe).");
                }
                else
                {
                    gRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        PadFixed("#", 5) + " " +
                        PadFixed("Процесс (.exe)", 36) + " " +
                        "Состояние сейчас");
                    for (int i = 0; i < cfg.Games.Count; i++)
                    {
                        string gName = cfg.Games[i];
                        bool isUp = runningNames.Contains(StripExeSuffix(gName));
                        string idxStr = string.Format("[{0,2}]", i + 1);
                        string stStr = isUp ? "[ЗАПУЩЕНА]" : "Ожидание...";
                        Rgb stCol = isUp ? UiCore.SEM_OK : UiCore.TEXT_DIM;

                        gRows.Add(
                            "  " + UiCore.Bold() + UiCore.Fg(theme.Accent) + PadFixed(idxStr, 5) + UiCore.Normal() +
                            " " + UiCore.Fg(UiCore.TEXT_PRIMARY) + PadFixed(UiCore.TruncatePlain(gName, 36), 36) +
                            " " + (isUp ? UiCore.Bold() : "") + UiCore.Fg(stCol) + stStr + UiCore.Normal());
                    }
                }
                UiCore.DrawStandaloneCard(sb, "СПИСОК ИГР (ProgramData\\DerrtyOptimizer\\games.txt)", gRows, theme.Accent);

                if (resultRows.Count > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    UiCore.DrawStandaloneCard(sb, "РЕЗУЛЬТАТ", resultRows, theme.Accent);
                }

                UiCore.FlushFrame(sb);

                string c0ToggleTag = !canSkipCore0 ? "[НЕДОСТУПНО]" : (cfg.SkipCore0 ? "[ВКЛ]" : "[ВЫКЛ]");
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Запуск живого наблюдения Watchdog (High Priority + Affinity)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Добавить игру (вручную .exe или из списка текущих процессов)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Удалить игру из списка", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[4]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Переключить \u00ABОбход Ядра 0 (Affinity)\u00BB  " + c0ToggleTag, UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(theme.Accent) + "[5]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Переключить FSO (DisableFullscreenOptimizations) для игры", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0] Назад в меню [7]", UiCore.TEXT_SECONDARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("WATCHDOG", ConsoleColor.Green, "Без фоновых служб и скрытых процессов: сторож активен только пока открыт экран [1]. Ставит High (никогда RealTime), античиты защищены."));
                tips.Add(MakeTip("FSO", ConsoleColor.Cyan, "Пункт [5] безопасно добавляет/удаляет DISABLEDXMAXIMIZEDWINDOWEDMODE в HKCU\\...\\Layers с сохранением прочих флагов и бэкапом в [10]."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WritePrompt("Выбор [0-5] | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();
                if (ch == "0") return;

                resultRows.Clear();
                if (ch.Length == 0)
                {
                    continue;
                }
                if (ch == "1")
                {
                    RunGameWatchdogLive(cfg, coreMasks, canSkipCore0, allCoresMask, skipCore0Mask);
                }
                else if (ch == "2")
                {
                    HandleWatchdogAddGame(cfg, resultRows);
                }
                else if (ch == "3")
                {
                    HandleWatchdogRemoveGame(cfg, resultRows);
                }
                else if (ch == "4")
                {
                    if (!canSkipCore0)
                    {
                        string reason = (Environment.ProcessorCount > 64)
                            ? "автотопология для >64 потоков не поддерживается"
                            : string.Format("нужно минимум 4 физических ядра (обнаружено: {0})", coreMasks.Count);
                        AddWatchdogResult(resultRows, UiCore.SEM_WARN, "[НЕДОСТУПНО] Обход Ядра 0: " + reason + ".");
                    }
                    else
                    {
                        cfg.SkipCore0 = !cfg.SkipCore0;
                        string sErr;
                        if (SaveWatchdogConfig(cfg, out sErr))
                        {
                            AddWatchdogResult(resultRows, UiCore.SEM_OK,
                                "[OK] Обход Ядра 0 (Affinity) " + UiCore.CH_ARROW + " " + (cfg.SkipCore0 ? "[ВКЛ]" : "[ВЫКЛ]"));
                            SessionLog.Info("WATCHDOG", "Обход Ядра 0 (Affinity) -> " + (cfg.SkipCore0 ? "ВКЛ" : "ВЫКЛ"));
                        }
                        else
                        {
                            cfg.SkipCore0 = !cfg.SkipCore0;
                            AddWatchdogResult(resultRows, UiCore.SEM_ERR, "[ОШИБКА] Не удалось сохранить games.txt: " + sErr);
                            SessionLog.Error("WATCHDOG", "Ошибка переключения Обход Ядра 0: " + sErr);
                        }
                    }
                }
                else if (ch == "5")
                {
                    HandleWatchdogFsoMenu(cfg, resultRows);
                }
                else
                {
                    AddWatchdogResult(resultRows, UiCore.SEM_ERR, "Неверный ввод. Доступно [0-5] (Esc \u2014 назад).");
                }
            }
        }

        // ==================== [8] MSI MODE ====================
        const string REG_ENUM = @"SYSTEM\CurrentControlSet\Enum\";

        static readonly HashSet<string> MsiBackupDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static string MsiDevKey(string id)
        {
            return REG_ENUM + id;
        }

        static string MsiDevParamsKey(string id)
        {
            return REG_ENUM + id + @"\Device Parameters";
        }

        static string MsiPropsKey(string id)
        {
            return REG_ENUM + id + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
        }

        static string MsiAffinityKey(string id)
        {
            return REG_ENUM + id + @"\Device Parameters\Interrupt Management\Affinity Policy";
        }

        static bool IsValidMsiInstanceId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 200) return false;
            if (!id.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) return false;
            if (id.IndexOf('|') >= 0) return false;
            if (id.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (id.IndexOf(@"\\", StringComparison.Ordinal) >= 0) return false;
            if (id.EndsWith(@"\", StringComparison.Ordinal)) return false;

            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!(char.IsLetterOrDigit(c) || c == '\\' || c == '&' || c == '_' || c == '-' || c == '.' || c == '#' || c == '{' || c == '}'))
                    return false;
            }
            return true;
        }

        static void SetMsiAffinityReadError(MsiDevice d)
        {
            d.HasDevicePolicy = false;
            d.DevicePolicy = -1;
            d.DevicePolicyUnsupported = false;
            d.HasAffinityMask = false;
            d.AffinityMask = 0UL;
            d.AffinityMaskUnsupported = false;
            d.AffinityReadError = true;
        }

        static void ReadMsiAffinityState(MsiDevice d)
        {
            d.HasDevicePolicy = false;
            d.DevicePolicy = -1;
            d.DevicePolicyUnsupported = false;
            d.HasAffinityMask = false;
            d.AffinityMask = 0UL;
            d.AffinityMaskUnsupported = false;
            d.AffinityReadError = false;

            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(d.InstanceId), false))
                {
                    if (k == null) return;

                    object polObj = k.GetValue("DevicePolicy", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (polObj != null)
                    {
                        d.HasDevicePolicy = true;
                        RegistryValueKind polKind = k.GetValueKind("DevicePolicy");
                        if (polKind == RegistryValueKind.DWord)
                        {
                            if (polObj is int)
                            {
                                d.DevicePolicy = (int)polObj;
                            }
                            else if (polObj is uint)
                            {
                                d.DevicePolicy = unchecked((int)(uint)polObj);
                            }
                            else
                            {
                                d.DevicePolicyUnsupported = true;
                            }
                            if (!d.DevicePolicyUnsupported && d.DevicePolicy < 0)
                            {
                                d.DevicePolicyUnsupported = true;
                            }
                        }
                        else
                        {
                            d.DevicePolicyUnsupported = true;
                        }
                    }

                    object maskObj = k.GetValue("AssignmentSetOverride", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (maskObj != null)
                    {
                        d.HasAffinityMask = true;
                        RegistryValueKind maskKind = k.GetValueKind("AssignmentSetOverride");
                        if (maskKind == RegistryValueKind.Binary)
                        {
                            byte[] raw = maskObj as byte[];
                            if (raw != null && raw.Length >= 1 && raw.Length <= 8)
                            {
                                ulong m = 0UL;
                                for (int i = 0; i < raw.Length; i++)
                                {
                                    m |= ((ulong)raw[i]) << (i * 8);
                                }
                                d.AffinityMask = m;
                            }
                            else
                            {
                                d.AffinityMaskUnsupported = true;
                            }
                        }
                        else
                        {
                            d.AffinityMaskUnsupported = true;
                        }
                    }
                }
            }
            catch (SecurityException)
            {
                SetMsiAffinityReadError(d);
            }
            catch (UnauthorizedAccessException)
            {
                SetMsiAffinityReadError(d);
            }
            catch (IOException)
            {
                SetMsiAffinityReadError(d);
            }
            catch
            {
                SetMsiAffinityReadError(d);
            }
        }

        static void RefreshMsiState(MsiDevice d)
        {
            d.MsiBranchExists = false;
            d.HasMsiValue = false;
            d.MsiValue = -1;
            d.MsiValueUnsupported = false;
            d.MsiReadError = false;

            bool msiKeyExists;
            int msiRaw;
            RegReadStatus msiStatus = TryReadRegDWord(
                RegistryHive.LocalMachine,
                MsiPropsKey(d.InstanceId),
                "MSISupported",
                out msiKeyExists,
                out msiRaw);
            d.MsiBranchExists = msiKeyExists;
            if (msiStatus == RegReadStatus.Found)
            {
                d.HasMsiValue = true;
                d.MsiValue = msiRaw;
                if (msiRaw != 0 && msiRaw != 1)
                {
                    d.MsiValueUnsupported = true;
                }
            }
            else if (msiStatus == RegReadStatus.Unsupported)
            {
                d.HasMsiValue = true;
                d.MsiValueUnsupported = true;
            }
            else if (msiStatus == RegReadStatus.Error)
            {
                d.MsiReadError = true;
            }

            d.HasPriority = false;
            d.Priority = -1;
            d.PriorityUnsupported = false;
            d.PriorityReadError = false;

            bool prioKeyExists;
            int prioRaw;
            RegReadStatus prioStatus = TryReadRegDWord(
                RegistryHive.LocalMachine,
                MsiAffinityKey(d.InstanceId),
                "DevicePriority",
                out prioKeyExists,
                out prioRaw);
            if (prioStatus == RegReadStatus.Found)
            {
                d.HasPriority = true;
                d.Priority = prioRaw;
                if (prioRaw < 0 || prioRaw > 3)
                {
                    d.PriorityUnsupported = true;
                }
            }
            else if (prioStatus == RegReadStatus.Unsupported)
            {
                d.HasPriority = true;
                d.PriorityUnsupported = true;
            }
            else if (prioStatus == RegReadStatus.Error)
            {
                d.PriorityReadError = true;
            }

            ReadMsiAffinityState(d);
        }

        static string FormatCoreThreads(ulong mask)
        {
            List<int> bits = new List<int>();
            for (int i = 0; i < 64; i++)
            {
                if ((mask & (1UL << i)) != 0UL) bits.Add(i);
            }
            if (bits.Count == 0) return "[-]";
            if (bits.Count <= 3)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append('[');
                for (int i = 0; i < bits.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(bits[i].ToString(CultureInfo.InvariantCulture));
                }
                sb.Append(']');
                return sb.ToString();
            }
            return string.Format("[{0}..{1}]", bits[0], bits[bits.Count - 1]);
        }

        static string FormatCpuTopologyLine(List<ulong> coreMasks)
        {
            int procCount = Environment.ProcessorCount;
            if (procCount > 64)
            {
                return string.Format("ЦП: {0} потоков \u2022 Автотопология для >64 потоков не поддерживается", procCount);
            }
            if (coreMasks == null || coreMasks.Count == 0)
            {
                return string.Format("ЦП: {0} потоков \u2022 Топология физических ядер недоступна", procCount);
            }

            int physCores = coreMasks.Count;
            int totalThreads = 0;
            int minPerCore = int.MaxValue;
            int maxPerCore = 0;
            for (int i = 0; i < physCores; i++)
            {
                int cnt = NativeApi.CountBits(coreMasks[i]);
                totalThreads += cnt;
                if (cnt < minPerCore) minPerCore = cnt;
                if (cnt > maxPerCore) maxPerCore = cnt;
            }
            if (totalThreads <= 0) totalThreads = procCount;

            string smtTag;
            if (maxPerCore > 1 && minPerCore == 1) smtTag = " (SMT/Hybrid)";
            else if (maxPerCore > 1) smtTag = " (SMT)";
            else smtTag = " (без SMT)";

            string core0Threads = FormatCoreThreads(coreMasks[0]);
            return string.Format("ЦП: {0} физ. ядер / {1} потоков{2} \u2022 Ядро 0 = {3} (система)",
                physCores, totalThreads, smtTag, core0Threads);
        }

        static string FormatAffinityCell(MsiDevice d, List<ulong> coreMasks, out bool isCoreZero, out bool isCustom)
        {
            isCoreZero = false;
            isCustom = false;

            if (d.AffinityReadError)
            {
                return "Ошибка";
            }
            if (d.DevicePolicyUnsupported || d.AffinityMaskUnsupported)
            {
                isCustom = true;
                return "Нестанд.";
            }
            if (!d.HasDevicePolicy && !d.HasAffinityMask)
            {
                return "Авто";
            }
            if (!d.HasDevicePolicy && d.HasAffinityMask)
            {
                return "Авто*";
            }
            if (d.DevicePolicy == 0)
            {
                return "Авто";
            }

            isCustom = true;
            if (d.DevicePolicy == 4)
            {
                if (!d.HasAffinityMask || d.AffinityMask == 0UL)
                {
                    return "П#4 (?)";
                }

                bool hasCores = (coreMasks != null && coreMasks.Count > 0);
                if (hasCores)
                {
                    if ((d.AffinityMask & coreMasks[0]) != 0UL) isCoreZero = true;
                    for (int c = 0; c < coreMasks.Count; c++)
                    {
                        int firstCpu = NativeApi.GetLowestBitIndex(coreMasks[c]);
                        ulong firstMask = (firstCpu >= 0) ? (1UL << firstCpu) : 0UL;
                        if (d.AffinityMask == firstMask || d.AffinityMask == coreMasks[c])
                        {
                            return "C" + c.ToString(CultureInfo.InvariantCulture);
                        }
                    }
                }
                else
                {
                    if ((d.AffinityMask & 1UL) != 0UL) isCoreZero = true;
                }

                if (NativeApi.CountBits(d.AffinityMask) == 1)
                {
                    int cpu = NativeApi.GetLowestBitIndex(d.AffinityMask);
                    return "CPU " + cpu.ToString(CultureInfo.InvariantCulture);
                }

                string hex = "0x" + d.AffinityMask.ToString("X", CultureInfo.InvariantCulture);
                return (hex.Length <= 9) ? hex : "Маска";
            }

            if (d.DevicePolicy == 1) return "Ближ.все";
            if (d.DevicePolicy == 2) return "Ближ.1";
            if (d.DevicePolicy == 3) return "Все ядра";
            if (d.DevicePolicy == 5) return "Распр.";
            return "Пол. " + d.DevicePolicy.ToString(CultureInfo.InvariantCulture);
        }

        static string MsiStatusText(MsiDevice d)
        {
            if (d == null || d.MsiReadError) return "[ОШИБКА]";
            if (!d.MsiBranchExists) return "[НЕТ ПОДД.]";
            if (d.MsiValueUnsupported) return "[НЕСТАНД.]";
            return (d.HasMsiValue && d.MsiValue == 1) ? "[ВКЛ]" : "[ВЫКЛ]";
        }

        static string PriorityText(int p)
        {
            if (p <= 0) return "По умолч.";
            if (p == 1) return "Низкий";
            if (p == 2) return "Обычный";
            if (p == 3) return "Высокий";
            return "Код " + p.ToString(CultureInfo.InvariantCulture);
        }

        static string PriorityText(MsiDevice d)
        {
            if (d == null || d.PriorityReadError) return "Ошибка";
            if (d.PriorityUnsupported) return "Нестанд.";
            if (!d.HasPriority || d.Priority == 0) return "По умолч.";
            return PriorityText(d.Priority);
        }

        static List<MsiDevice> LoadMsiDevices(out string error)
        {
            error = "";
            List<MsiDevice> list = new List<MsiDevice>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, PNPClass, PNPDeviceID, Service FROM Win32_PnPEntity WHERE Status='OK'"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string id = mo["PNPDeviceID"] as string ?? "";
                            string cls = mo["PNPClass"] as string ?? "";
                            string name = mo["Name"] as string ?? "";
                            string svc = mo["Service"] as string ?? "";

                            if (!id.StartsWith(@"PCI\VEN_", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!IsValidMsiInstanceId(id)) continue;
                            if (!seen.Add(id)) continue;

                            if (svc.Length == 0)
                            {
                                svc = GetRegStr(RegistryHive.LocalMachine, MsiDevKey(id), "Service", "");
                            }

                            string cat = null;
                            int catOrder = 99;

                            if (cls.Equals("Display", StringComparison.OrdinalIgnoreCase))
                            {
                                cat = "GPU";
                                catOrder = 0;
                            }
                            else if (cls.Equals("Net", StringComparison.OrdinalIgnoreCase))
                            {
                                cat = "Сеть";
                                catOrder = 1;
                            }
                            else if (cls.Equals("USB", StringComparison.OrdinalIgnoreCase))
                            {
                                cat = "USB";
                                catOrder = 2;
                            }
                            else if (cls.Equals("HDC", StringComparison.OrdinalIgnoreCase) ||
                                     cls.Equals("SCSIAdapter", StringComparison.OrdinalIgnoreCase))
                            {
                                if (svc.Equals("stornvme", StringComparison.OrdinalIgnoreCase) ||
                                    name.IndexOf("NVM", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    cat = "NVMe";
                                    catOrder = 3;
                                }
                                else if (svc.Equals("storahci", StringComparison.OrdinalIgnoreCase) ||
                                         svc.StartsWith("iaStor", StringComparison.OrdinalIgnoreCase) ||
                                         name.IndexOf("AHCI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         name.IndexOf("SATA", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    cat = "SATA";
                                    catOrder = 4;
                                }
                                else
                                {
                                    cat = "Хранил.";
                                    catOrder = 5;
                                }
                            }
                            else if (cls.Equals("MEDIA", StringComparison.OrdinalIgnoreCase) ||
                                     (cls.Equals("System", StringComparison.OrdinalIgnoreCase) &&
                                      svc.Equals("HDAudBus", StringComparison.OrdinalIgnoreCase)))
                            {
                                cat = "Аудио";
                                catOrder = 6;
                            }

                            if (cat == null) continue;

                            bool isStorageCritical =
                                cls.Equals("HDC", StringComparison.OrdinalIgnoreCase) ||
                                cls.Equals("SCSIAdapter", StringComparison.OrdinalIgnoreCase);

                            bool isCritical =
                                isStorageCritical ||
                                svc.Equals("USBXHCI", StringComparison.OrdinalIgnoreCase) ||
                                name.IndexOf("xHCI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                name.IndexOf("eXtensible Host", StringComparison.OrdinalIgnoreCase) >= 0;

                            MsiDevice dev = new MsiDevice();
                            dev.InstanceId = id;
                            dev.Name = (name.Length > 0) ? name : id;
                            dev.PnpClass = cls;
                            dev.Service = svc;
                            dev.Category = cat;
                            dev.CategoryOrder = catOrder;
                            dev.IsCritical = isCritical;
                            dev.IsStorageCritical = isStorageCritical;
                            RefreshMsiState(dev);
                            list.Add(dev);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }

            list.Sort(delegate(MsiDevice a, MsiDevice b)
            {
                int cmp = a.CategoryOrder.CompareTo(b.CategoryOrder);
                if (cmp != 0) return cmp;
                return StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            });

            for (int i = 0; i < list.Count; i++)
            {
                list[i].Index = i + 1;
            }

            return list;
        }

        static int WriteMsiSupported(string id, int val, out string err)
        {
            err = "";
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(MsiPropsKey(id), true))
                {
                    if (k == null) return 3;
                    k.SetValue("MSISupported", val, RegistryValueKind.DWord);
                    return 0;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
        }

        static int WriteMsiPriority(string id, int prio, out string err)
        {
            err = "";
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                {
                    if (prio == 0)
                    {
                        using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(id), true))
                        {
                            if (k != null) k.DeleteValue("DevicePriority", false);
                            return 0;
                        }
                    }

                    using (RegistryKey dp = root.OpenSubKey(MsiDevParamsKey(id), true))
                    {
                        if (dp == null) return 3;
                        using (RegistryKey aff = dp.CreateSubKey(@"Interrupt Management\Affinity Policy"))
                        {
                            if (aff == null)
                            {
                                err = "не удалось открыть Affinity Policy";
                                return 2;
                            }
                            aff.SetValue("DevicePriority", prio, RegistryValueKind.DWord);
                            return 0;
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
        }

        static void AddMsiResult(List<string> resultRows, Rgb color, string plainText)
        {
            resultRows.Add("  " + UiCore.Fg(color) + UiCore.TruncatePlain(plainText, 78));
        }

        static OpOutcome HandleMsiToggle(MsiDevice d, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

            if (d.MsiReadError)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": не удалось прочитать ветку MSI (ошибка доступа/чтения)");
                SessionLog.Error("MSI", "Переключение MSI (" + d.Name + "): ошибка чтения ветки");
                return OpOutcome.Error;
            }

            if (!d.MsiBranchExists)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": контроллер/драйвер не поддерживает MSI — включение запрещено");
                SessionLog.Info("MSI", "Переключение MSI (" + d.Name + "): пропуск (нет поддержки)");
                return OpOutcome.Skipped;
            }

            if (d.MsiValueUnsupported)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": нестандартный тип или значение MSISupported — изменение отменено");
                SessionLog.Warn("MSI", "Переключение MSI (" + d.Name + "): нестандартный тип MSISupported");
                return OpOutcome.Error;
            }

            int target = (d.HasMsiValue && d.MsiValue == 1) ? 0 : 1;

            if (target == 0 && d.IsCritical)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] РИСК: \u00AB" + UiCore.TruncatePlain(d.Name, 50) + "\u00BB \u2014 контроллер хранения / USB xHCI.", UiCore.SEM_ERR, true);
                UiCore.WriteLine("      Отключение MSI может нарушить работу диска/USB или загрузку Windows.", UiCore.SEM_ERR, true);
                if (!UiCore.PromptConfirm("Всё равно отключить MSI?", false, true))
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                    SessionLog.Info("MSI", "Отключение MSI для критичного устройства отменено: " + d.Name);
                    return OpOutcome.Skipped;
                }
            }

            string bErr;
            if (!EnsureMsiBackup(d, out bErr))
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": " + bErr + " — изменение отменено");
                SessionLog.Error("MSI", "Ошибка бэкапа MSI (" + d.Name + "): " + bErr);
                return OpOutcome.Error;
            }

            string wErr;
            int rc = WriteMsiSupported(d.InstanceId, target, out wErr);
            if (rc == 0)
            {
                AddMsiResult(resultRows, UiCore.SEM_OK,
                    d.Name + " " + UiCore.CH_ARROW + " " + (target == 1 ? "[ВКЛ]" : "[ВЫКЛ]"));
                SessionLog.Info("MSI", "MSI " + d.Name + " -> " + (target == 1 ? "ВКЛ" : "ВЫКЛ"));
                rebootNote = true;
                return OpOutcome.Ok;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
                SessionLog.Warn("MSI", "MSI " + d.Name + ": ветка защищена (SYSTEM)");
                return OpOutcome.Error;
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": контроллер/драйвер не поддерживает MSI");
                SessionLog.Info("MSI", "MSI " + d.Name + ": пропуск (нет поддержки)");
                return OpOutcome.Skipped;
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
                SessionLog.Error("MSI", "MSI " + d.Name + ": " + wErr);
                return OpOutcome.Error;
            }
        }

        static void HandleMsiPriority(MsiDevice d, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

            if (d.PriorityReadError)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": не удалось прочитать DevicePriority (ошибка доступа/чтения)");
                return;
            }

            if (d.PriorityUnsupported)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": нестандартный тип или значение DevicePriority — изменение отменено");
                return;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Приоритет прерываний: «" + UiCore.TruncatePlain(d.Name, 44) + "» (сейчас: " + PriorityText(d) + ")",
                UiCore.CurrentTheme.Accent, true);
            UiCore.WriteLine("    [0] По умолчанию   [1] Низкий   [2] Обычный   [3] Высокий", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteInlinePrompt("Выбор [0-3] | Esc \u2014 отмена");

            bool pEsc;
            string pRaw = ReadLineOrEsc(out pEsc);
            if (pEsc || pRaw == null)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                return;
            }

            string pTrim = pRaw.Trim();
            int newPrio;
            if (pTrim.Length == 0 ||
                !int.TryParse(pTrim, NumberStyles.Integer, CultureInfo.InvariantCulture, out newPrio) ||
                newPrio < 0 || newPrio > 3)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                return;
            }

            bool same = (newPrio == 0 && (!d.HasPriority || d.Priority == 0)) ||
                        (newPrio > 0 && d.HasPriority && d.Priority == newPrio);
            if (same)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    d.Name + ": приоритет «" + PriorityText(newPrio) + "» — без изменений");
                return;
            }

            string bErr;
            if (!EnsureMsiBackup(d, out bErr))
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": " + bErr + " — изменение отменено");
                return;
            }

            string wErr;
            int rc = WriteMsiPriority(d.InstanceId, newPrio, out wErr);
            if (rc == 0)
            {
                AddMsiResult(resultRows, UiCore.SEM_OK,
                    d.Name + " " + UiCore.CH_ARROW + " приоритет: " + PriorityText(newPrio));
                SessionLog.Info("MSI", "Приоритет " + d.Name + " -> " + PriorityText(newPrio));
                rebootNote = true;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
                SessionLog.Warn("MSI", "Приоритет " + d.Name + ": ветка защищена (SYSTEM)");
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": ветка Device Parameters отсутствует");
                SessionLog.Info("MSI", "Приоритет " + d.Name + ": нет ветки Device Parameters");
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
                SessionLog.Error("MSI", "Приоритет " + d.Name + ": " + wErr);
            }
        }

        static int WriteMsiAffinity(string id, bool resetAuto, int logicalCpu, out string err)
        {
            err = "";
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                if (!resetAuto)
                {
                    if (logicalCpu < 0 || logicalCpu >= 64 || logicalCpu >= Environment.ProcessorCount)
                    {
                        err = "индекс потока ЦП вне допустимого диапазона";
                        return 4;
                    }
                    ulong mask = 1UL << logicalCpu;
                    if (mask == 0UL)
                    {
                        err = "нулевая маска прерываний запрещена";
                        return 4;
                    }

                    using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                    using (RegistryKey dp = root.OpenSubKey(MsiDevParamsKey(id), true))
                    {
                        if (dp == null) return 3;
                        using (RegistryKey aff = dp.CreateSubKey(@"Interrupt Management\Affinity Policy"))
                        {
                            if (aff == null)
                            {
                                err = "не удалось открыть Affinity Policy";
                                return 2;
                            }
                            aff.SetValue("AssignmentSetOverride", BitConverter.GetBytes(mask), RegistryValueKind.Binary);
                            aff.SetValue("DevicePolicy", 4, RegistryValueKind.DWord);
                            return 0;
                        }
                    }
                }

                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(id), true))
                {
                    if (k != null)
                    {
                        k.DeleteValue("DevicePolicy", false);
                        k.DeleteValue("AssignmentSetOverride", false);
                    }
                    return 0;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return 1;
            }
            catch (SecurityException)
            {
                return 1;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return 2;
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
        }

        static void HandleMsiAffinity(MsiDevice d, List<ulong> coreMasks, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

            if (d.AffinityReadError)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": не удалось прочитать Affinity Policy (ошибка доступа/чтения)");
                return;
            }

            if (d.DevicePolicyUnsupported || d.AffinityMaskUnsupported)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": нестандартный тип или значение DevicePolicy/AssignmentSetOverride — изменение отменено");
                return;
            }

            bool curIsZero, curIsCustom;
            string curLabel = FormatAffinityCell(d, coreMasks, out curIsZero, out curIsCustom);
            bool hasCores = (coreMasks != null && coreMasks.Count > 0);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Привязка прерываний (Affinity): \u00AB" + UiCore.TruncatePlain(d.Name, 36) + "\u00BB (сейчас: " + curLabel + ")",
                UiCore.CurrentTheme.Accent, true);
            UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[ 0]" + UiCore.Normal() +
                UiCore.Fg(UiCore.TEXT_PRIMARY) + " Авто (сбросить DevicePolicy и AssignmentSetOverride)", UiCore.TEXT_PRIMARY, false);

            if (hasCores)
            {
                int half = (coreMasks.Count + 1) / 2;
                bool twoCols = (coreMasks.Count >= 4);
                int rowCount = twoCols ? half : coreMasks.Count;

                for (int r = 0; r < rowCount; r++)
                {
                    int leftIdx = r;
                    int leftCpu = NativeApi.GetLowestBitIndex(coreMasks[leftIdx]);
                    string leftThreads = FormatCoreThreads(coreMasks[leftIdx]);
                    string leftTag = (leftIdx == 0) ? " (система)" : "";
                    Rgb leftColor = (leftIdx == 0) ? UiCore.SEM_WARN : UiCore.TEXT_PRIMARY;
                    string leftPlain = string.Format("[{0,2}] Ядро {1,-2} {2,-7} {3} CPU {4}{5}",
                        leftIdx + 1, leftIdx, leftThreads, UiCore.CH_ARROW, leftCpu, leftTag);

                    if (!twoCols)
                    {
                        UiCore.WriteLine("    " + leftPlain, leftColor, leftIdx == 0);
                    }
                    else
                    {
                        int rightIdx = r + half;
                        string line = "  " + UiCore.Fg(leftColor) + PadFixed(leftPlain, 38);
                        if (rightIdx < coreMasks.Count)
                        {
                            int rightCpu = NativeApi.GetLowestBitIndex(coreMasks[rightIdx]);
                            string rightThreads = FormatCoreThreads(coreMasks[rightIdx]);
                            string rightPlain = string.Format("[{0,2}] Ядро {1,-2} {2,-7} {3} CPU {4}",
                                rightIdx + 1, rightIdx, rightThreads, UiCore.CH_ARROW, rightCpu);
                            line += "  " + UiCore.Fg(UiCore.TEXT_PRIMARY) + rightPlain;
                        }
                        UiCore.WriteLine(line, UiCore.TEXT_PRIMARY, false);
                    }
                }
                UiCore.WriteInlinePrompt(string.Format("Выбор ядра [0-{0}] | Esc \u2014 отмена", coreMasks.Count));
            }
            else
            {
                string noTopoMsg = (Environment.ProcessorCount > 64)
                    ? "  [!] Автотопология для >64 потоков не поддерживается (доступен только [0] Авто)."
                    : "  [!] Топология физических ядер недоступна (доступен только [0] Авто).";
                UiCore.WriteLine(noTopoMsg, UiCore.SEM_WARN, false);
                UiCore.WriteInlinePrompt("Выбор [0] | Esc \u2014 отмена");
            }

            bool aEsc;
            string aRaw = ReadLineOrEsc(out aEsc);
            if (aEsc || aRaw == null)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                return;
            }

            string aTrim = aRaw.Trim();
            int choice;
            int maxChoice = hasCores ? coreMasks.Count : 0;
            if (aTrim.Length == 0 ||
                !int.TryParse(aTrim, NumberStyles.Integer, CultureInfo.InvariantCulture, out choice) ||
                choice < 0 || choice > maxChoice)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                return;
            }

            if (choice == 0)
            {
                if (!d.AffinityReadError && !d.DevicePolicyUnsupported && !d.AffinityMaskUnsupported &&
                    !d.HasDevicePolicy && !d.HasAffinityMask)
                {
                    AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                        d.Name + ": привязка \u00ABАвто\u00BB \u2014 без изменений");
                    return;
                }

                string bErr0;
                if (!EnsureMsiBackup(d, true, out bErr0))
                {
                    AddMsiResult(resultRows, UiCore.SEM_ERR,
                        "[БЭКАП] " + d.Name + ": " + bErr0 + " \u2014 изменение отменено");
                    return;
                }

                string wErr0;
                int rc0 = WriteMsiAffinity(d.InstanceId, true, -1, out wErr0);
                if (rc0 == 0)
                {
                    AddMsiResult(resultRows, UiCore.SEM_OK,
                        d.Name + " " + UiCore.CH_ARROW + " ядро: Авто");
                    SessionLog.Info("MSI", "Affinity " + d.Name + " -> Авто");
                    rebootNote = true;
                }
                else if (rc0 == 1)
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN,
                        "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
                    SessionLog.Warn("MSI", "Affinity " + d.Name + " (Авто): ветка защищена");
                }
                else
                {
                    AddMsiResult(resultRows, UiCore.SEM_ERR,
                        "[ОШИБКА] " + d.Name + ": " + wErr0);
                    SessionLog.Error("MSI", "Affinity " + d.Name + " (Авто): " + wErr0);
                }
                return;
            }

            int coreIdx = choice - 1;
            ulong coreMask = coreMasks[coreIdx];
            int logicalCpu = NativeApi.GetLowestBitIndex(coreMask);
            if (logicalCpu < 0 || logicalCpu >= 64 || logicalCpu >= Environment.ProcessorCount)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": недопустимый индекс потока ЦП (" + logicalCpu + ")");
                return;
            }

            ulong targetMask = 1UL << logicalCpu;
            if (targetMask == 0UL)
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": нулевая маска прерываний запрещена");
                return;
            }

            if (!d.AffinityReadError && d.HasDevicePolicy && !d.DevicePolicyUnsupported && d.DevicePolicy == 4 &&
                d.HasAffinityMask && !d.AffinityMaskUnsupported && d.AffinityMask == targetMask)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    string.Format("{0}: привязка C{1} (CPU {2}) \u2014 без изменений", d.Name, coreIdx, logicalCpu));
                return;
            }

            bool warnCore0 = (coreIdx == 0);
            bool warnStorage = d.IsStorageCritical;
            if (warnCore0 || warnStorage)
            {
                UiCore.WriteEmptyLine();
                if (warnStorage)
                {
                    UiCore.WriteLine("  [!] РИСК: \u00AB" + UiCore.TruncatePlain(d.Name, 44) + "\u00BB \u2014 контроллер хранения (" + d.Category + ").", UiCore.SEM_ERR, true);
                    UiCore.WriteLine("      Ручная привязка NVMe/SATA к одному ядру может снизить IOPS или вызвать сбой.", UiCore.SEM_ERR, true);
                }
                if (warnCore0)
                {
                    UiCore.WriteLine("  [!] ВНИМАНИЕ: выбрано Ядро 0 (CPU " + logicalCpu + ") \u2014 системное ядро таймеров и DPC Windows.", warnStorage ? UiCore.SEM_ERR : UiCore.SEM_WARN, true);
                    UiCore.WriteLine("      Привязка устройств к Ядру 0 обычно увеличивает задержки прерываний.", warnStorage ? UiCore.SEM_ERR : UiCore.SEM_WARN, false);
                }
                if (!UiCore.PromptConfirm("Всё равно привязать прерывания к Ядру " + coreIdx + "?", false, true))
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                    return;
                }
            }

            string bErr;
            if (!EnsureMsiBackup(d, true, out bErr))
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": " + bErr + " \u2014 изменение отменено");
                return;
            }

            string wErr;
            int rc = WriteMsiAffinity(d.InstanceId, false, logicalCpu, out wErr);
            if (rc == 0)
            {
                AddMsiResult(resultRows, UiCore.SEM_OK,
                    string.Format("{0} {1} ядро: C{2} (CPU {3})", d.Name, UiCore.CH_ARROW, coreIdx, logicalCpu));
                SessionLog.Info("MSI", string.Format("Affinity {0} -> C{1} (CPU {2})", d.Name, coreIdx, logicalCpu));
                rebootNote = true;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
                SessionLog.Warn("MSI", "Affinity " + d.Name + ": ветка защищена");
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": ветка Device Parameters отсутствует");
                SessionLog.Info("MSI", "Affinity " + d.Name + ": нет ветки Device Parameters");
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
                SessionLog.Error("MSI", "Affinity " + d.Name + ": " + wErr);
            }
        }

        static void MenuMsiMode()
        {
            List<string> resultRows = new List<string>();
            bool rebootNote = false;
            List<ulong> coreMasks = NativeApi.GetPhysicalCoreMasks();
            string topoLine = FormatCpuTopologyLine(coreMasks);
            bool topoOk = (coreMasks != null && coreMasks.Count > 0);

            while (true)
            {
                string loadErr;
                List<MsiDevice> devices = LoadMsiDevices(out loadErr);

                UiTheme theme = UiCore.CurrentTheme;
                StringBuilder sb = new StringBuilder(6144);
                UiCore.BeginFrame(sb, 4, false);

                UiCore.AppendHudTop(sb, theme, theme.HudTitle);
                string hdrInner = "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " +
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + "ПРЕРЫВАНИЯ PCI: MSI MODE, ПРИОРИТЕТ И AFFINITY" + UiCore.Normal();
                UiCore.AppendPanelRow(sb, theme, hdrInner);
                string topoInner = "  " + UiCore.Fg(topoOk ? UiCore.TEXT_SECONDARY : UiCore.SEM_WARN) +
                    UiCore.TruncatePlain(topoLine, 78);
                UiCore.AppendPanelRow(sb, theme, topoInner);
                UiCore.AppendHudBottom(sb, theme, "0 / Esc", "Назад в меню", theme.Name);
                sb.Append(UiCore.CanvasEol());

                List<string> rows = new List<string>();
                if (loadErr.Length > 0)
                {
                    rows.Add("  " + UiCore.Fg(UiCore.SEM_ERR) + UiCore.TruncatePlain("Ошибка чтения PCI-устройств: " + loadErr, 78));
                }

                if (devices.Count == 0)
                {
                    rows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + "Подходящих PCI-устройств (GPU, Сеть, USB, Хранилище, Аудио) не найдено.");
                }
                else
                {
                    rows.Add(
                        " " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        PadFixed("#", 4) + " " +
                        PadFixed("Тип", 7) + " " +
                        PadFixed("Устройство", 35) + " " +
                        PadFixed("MSI", 11) + " " +
                        PadFixed("Приоритет", 9) + " " +
                        PadFixed("Ядро", 9));

                    for (int i = 0; i < devices.Count; i++)
                    {
                        MsiDevice d = devices[i];
                        string idxStr = string.Format("[{0,2}]", d.Index);
                        string status = MsiStatusText(d);
                        string prioText = PriorityText(d);

                        bool affCore0, affCustom;
                        string affText = FormatAffinityCell(d, coreMasks, out affCore0, out affCustom);

                        Rgb catRgb = d.IsCritical ? UiCore.SEM_WARN : UiCore.TEXT_SECONDARY;
                        Rgb nameRgb = (d.MsiBranchExists || d.MsiReadError) ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;
                        string statusCell;
                        if (d.MsiReadError)
                        {
                            statusCell = UiCore.Bold() + UiCore.Fg(UiCore.SEM_ERR) + PadFixed(status, 11) + UiCore.Normal();
                        }
                        else if (d.MsiValueUnsupported)
                        {
                            statusCell = UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + PadFixed(status, 11) + UiCore.Normal();
                        }
                        else if (d.MsiBranchExists && d.HasMsiValue && d.MsiValue == 1)
                        {
                            statusCell = UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + PadFixed(status, 11) + UiCore.Normal();
                        }
                        else
                        {
                            statusCell = UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(status, 11);
                        }

                        Rgb prioRgb;
                        if (d.PriorityReadError) prioRgb = UiCore.SEM_ERR;
                        else if (d.PriorityUnsupported) prioRgb = UiCore.SEM_WARN;
                        else prioRgb = (!d.HasPriority || d.Priority == 0) ? UiCore.TEXT_SECONDARY : UiCore.TEXT_PRIMARY;

                        Rgb affRgb;
                        if (d.AffinityReadError) affRgb = UiCore.SEM_ERR;
                        else if (d.DevicePolicyUnsupported || d.AffinityMaskUnsupported) affRgb = UiCore.SEM_WARN;
                        else affRgb = affCore0 ? UiCore.SEM_WARN : (affCustom ? theme.Accent : UiCore.TEXT_SECONDARY);
                        bool affBold = affCustom || d.AffinityReadError;

                        string row =
                            " " + UiCore.Bold() + UiCore.Fg(theme.Accent) + idxStr + UiCore.Normal() +
                            " " + UiCore.Fg(catRgb) + PadFixed(d.Category, 7) +
                            " " + UiCore.Fg(nameRgb) + PadFixed(UiCore.TruncatePlain(d.Name, 35), 35) +
                            " " + statusCell +
                            " " + UiCore.Fg(prioRgb) + PadFixed(prioText, 9) +
                            " " + (affBold ? UiCore.Bold() : "") + UiCore.Fg(affRgb) + PadFixed(affText, 9) + UiCore.Normal();
                        rows.Add(row);
                    }
                }

                UiCore.DrawStandaloneCard(sb, "УСТРОЙСТВА PCI (MSI / ПРИОРИТЕТ / ЯДРО)", rows, theme.Accent);

                if (rebootNote)
                {
                    sb.Append(UiCore.CanvasEol());
                    sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                    sb.Append(UiCore.LeftMargin() + "  " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + UiCore.CH_SQ +
                        " Изменения MSI, приоритета и Affinity вступят в силу после перезагрузки!" + UiCore.Normal());
                    sb.Append(UiCore.CanvasEol());
                }

                if (resultRows.Count > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    UiCore.DrawStandaloneCard(sb, "РЕЗУЛЬТАТ", resultRows, theme.Accent);
                }

                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("УПРАВЛЕНИЕ", Accent, "Номер (1, 3) \u2014 MSI ВКЛ/ВЫКЛ. p/\u043F/\u0437 N \u2014 приоритет. a/\u0430/\u0444 N \u2014 привязка к физ. ядру ЦП (Affinity). 0 / Esc \u2014 назад."));
                tips.Add(MakeTip("AFFINITY", ConsoleColor.Cyan, "GPU/Сеть/USB иногда разводят по отдельным свободным ядрам (не Ядро 0). Для отмены привязки выбери [0] Авто или откат в [10]."));
                tips.Add(MakeTip("РИСК", ConsoleColor.Yellow, "NVMe/SATA/USB xHCI критичны: отключение MSI и привязка контроллеров хранения (или выбор Ядра 0) требуют подтверждения."));
                DrawAdviceBox("СОВЕТ", tips);

                string msiPrompt = (devices.Count > 0)
                    ? string.Format("MSI [1-{0}] | p/\u043F/\u0437 N \u2014 приор. | a/\u0430/\u0444 N \u2014 ядро | 0 / Esc \u2014 назад", devices.Count)
                    : "0 / Esc \u2014 назад";
                UiCore.WritePrompt(msiPrompt);
                bool escaped;
                string rawInput = ReadLineOrEsc(out escaped);
                if (escaped || rawInput == null)
                {
                    return;
                }

                string trimmed = rawInput.Trim();
                if (trimmed == "0")
                {
                    return;
                }

                resultRows.Clear();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                char msiCmd = UiCore.NormalizeMsiCommand(trimmed[0]);
                if (msiCmd == 'p')
                {
                    if (devices.Count == 0)
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR, "Список PCI-устройств пуст.");
                        continue;
                    }

                    string arg = trimmed.Substring(1).Trim();
                    int pNum;
                    if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out pNum) ||
                        pNum < 1 || pNum > devices.Count)
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR,
                            "Неверный ввод: введи p <номер> от 1 до " + devices.Count + ".");
                        continue;
                    }

                    HandleMsiPriority(devices[pNum - 1], resultRows, ref rebootNote);
                    continue;
                }

                if (msiCmd == 'a')
                {
                    if (devices.Count == 0)
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR, "Список PCI-устройств пуст.");
                        continue;
                    }

                    string arg = trimmed.Substring(1).Trim();
                    int aNum;
                    if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out aNum) ||
                        aNum < 1 || aNum > devices.Count)
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR,
                            "Неверный ввод: введи a <номер> от 1 до " + devices.Count + ".");
                        continue;
                    }

                    HandleMsiAffinity(devices[aNum - 1], coreMasks, resultRows, ref rebootNote);
                    continue;
                }

                string[] tokens = trimmed.Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                List<int> selectedIndices = new List<int>();
                HashSet<int> seenIdx = new HashSet<int>();
                List<string> invalidTokens = new List<string>();
                bool exitRequested = false;

                for (int i = 0; i < tokens.Length; i++)
                {
                    int num;
                    if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out num))
                    {
                        if (num == 0 && tokens.Length == 1)
                        {
                            exitRequested = true;
                            break;
                        }
                        if (num >= 1 && num <= devices.Count)
                        {
                            if (seenIdx.Add(num)) selectedIndices.Add(num);
                        }
                        else
                        {
                            invalidTokens.Add(tokens[i]);
                        }
                    }
                    else
                    {
                        invalidTokens.Add(tokens[i]);
                    }
                }

                if (exitRequested) return;

                if (selectedIndices.Count == 0)
                {
                    if (devices.Count == 0)
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR, "Список PCI-устройств пуст.");
                    }
                    else
                    {
                        AddMsiResult(resultRows, UiCore.SEM_ERR,
                            "Неверный ввод. Введи номера от 1 до " + devices.Count + " (или p/\u043F/\u0437 N, a/\u0430/\u0444 N, 0 / Esc).");
                    }
                    continue;
                }

                int msiOk = 0;
                int msiSkipped = invalidTokens.Count;
                int msiErrors = 0;

                if (invalidTokens.Count > 0)
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN,
                        "Не найдено: " + string.Join(", ", invalidTokens.ToArray()));
                }

                for (int i = 0; i < selectedIndices.Count; i++)
                {
                    OpOutcome res = HandleMsiToggle(devices[selectedIndices[i] - 1], resultRows, ref rebootNote);
                    if (res == OpOutcome.Ok) msiOk++;
                    else if (res == OpOutcome.Skipped) msiSkipped++;
                    else msiErrors++;
                }

                if (selectedIndices.Count > 1 || invalidTokens.Count > 0)
                {
                    resultRows.Add(UiCore.BuildOperationSummaryLine("Итог MSI", msiOk, msiSkipped, msiErrors));
                    string msiBatchLog = string.Format("Пакетный MSI: успешно={0}, пропущено={1}, ошибок={2}", msiOk, msiSkipped, msiErrors);
                    if (msiErrors > 0) SessionLog.Warn("MSI", msiBatchLog);
                    else SessionLog.Info("MSI", msiBatchLog);
                }
            }
        }

        // ==================== [9] ПИТАНИЕ, БУСТ ЦП, ТАЙМЕР И STANDBY LIST ====================
        static void RunTimerJitterTest()
        {
            UiCore.BeginScreen("МОНИТОР ТАЙМЕРА И ДЖИТТЕРА ПЛАНИРОВЩИКА ОС");
            UiTheme theme = UiCore.CurrentTheme;

            double minResMs, maxResMs, curResMs;
            bool hasRes = NativeApi.TryQueryTimerResolutionMs(out minResMs, out maxResMs, out curResMs);

            StringBuilder resSb = new StringBuilder(1024);
            List<string> resRows = new List<string>();
            if (hasRes)
            {
                resRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Мин. разрешение (грубый шаг):", 32) +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("{0:F3} мс", minResMs));
                resRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Макс. разрешение (точный шаг):", 32) +
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("{0:F3} мс", maxResMs));
                resRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Текущее разрешение ОС:", 32) +
                    UiCore.Bold() + UiCore.Fg(theme.Accent) + string.Format("{0:F3} мс", curResMs) + UiCore.Normal());
            }
            else
            {
                resRows.Add("  " + UiCore.Fg(UiCore.SEM_WARN) + "Не удалось прочитать параметры NtQueryTimerResolution.");
            }
            UiCore.DrawStandaloneCard(resSb, "СИСТЕМНЫЙ ТАЙМЕР (NtQueryTimerResolution)", resRows, theme.Accent);
            UiCore.FlushFrame(resSb);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Выполняю 150 замеров Thread.Sleep(1) через Stopwatch.GetTimestamp()...", UiCore.TEXT_SECONDARY, false);

            const int SAMPLE_COUNT = 150;
            double[] samples = new double[SAMPLE_COUNT];
            double tickToMs = 1000.0 / (double)Stopwatch.Frequency;

            // Короткий прогрев JIT без влияния на замеры
            for (int w = 0; w < 2; w++)
            {
                long wt0 = Stopwatch.GetTimestamp();
                Thread.Sleep(1);
                long wt1 = Stopwatch.GetTimestamp();
                if (wt1 < wt0) break;
            }

            double sum = 0.0;
            double maxMs = 0.0;
            for (int i = 0; i < SAMPLE_COUNT; i++)
            {
                long t0 = Stopwatch.GetTimestamp();
                Thread.Sleep(1);
                long t1 = Stopwatch.GetTimestamp();
                double dt = (t1 - t0) * tickToMs;
                if (dt < 0.0) dt = 0.0;
                samples[i] = dt;
                sum += dt;
                if (dt > maxMs) maxMs = dt;
            }

            double avgMs = sum / (double)SAMPLE_COUNT;

            double sumSq = 0.0;
            for (int i = 0; i < SAMPLE_COUNT; i++)
            {
                double diff = samples[i] - avgMs;
                sumSq += diff * diff;
            }
            double jitterMs = Math.Sqrt(sumSq / (double)SAMPLE_COUNT);

            double[] sorted = new double[SAMPLE_COUNT];
            Array.Copy(samples, sorted, SAMPLE_COUNT);
            Array.Sort(sorted);
            int p95Idx = (int)Math.Ceiling(0.95 * SAMPLE_COUNT) - 1;
            if (p95Idx < 0) p95Idx = 0;
            if (p95Idx >= SAMPLE_COUNT) p95Idx = SAMPLE_COUNT - 1;
            double p95Ms = sorted[p95Idx];

            double spikeDelta = maxMs - avgMs;
            double p95Delta = p95Ms - avgMs;

            string verdict;
            Rgb verdictRgb;
            if (jitterMs > 3.0 || spikeDelta > 15.0 || p95Delta > 6.0)
            {
                verdict = "Есть микрофризы планировщика (высокий джиттер / всплески)";
                verdictRgb = UiCore.SEM_ERR;
            }
            else if (jitterMs > 1.2 || spikeDelta > 6.0 || p95Delta > 2.5)
            {
                verdict = "Умеренный джиттер (фоновая нагрузка или драйверы)";
                verdictRgb = UiCore.SEM_WARN;
            }
            else
            {
                verdict = "Стабильно (ровный отклик планировщика ОС)";
                verdictRgb = UiCore.SEM_OK;
            }

            StringBuilder statSb = new StringBuilder(1024);
            statSb.Append(UiCore.CanvasEol());
            List<string> statRows = new List<string>();
            statRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Средний шаг (Avg):", 32) +
                UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("{0:F2} мс", avgMs) + UiCore.Normal());
            statRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("95-й перцентиль (P95):", 32) +
                UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("{0:F2} мс", p95Ms));
            statRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Макс. всплеск (Max):", 32) +
                UiCore.Fg(spikeDelta > 15.0 ? UiCore.SEM_ERR : (spikeDelta > 6.0 ? UiCore.SEM_WARN : UiCore.TEXT_PRIMARY)) +
                string.Format("{0:F2} мс", maxMs));
            statRows.Add("  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed("Джиттер (отклонение):", 32) +
                UiCore.Bold() + UiCore.Fg(verdictRgb) + string.Format("{0:F2} мс", jitterMs) + UiCore.Normal());
            UiCore.DrawStandaloneCard(statSb, "ЗАМЕРЫ ПЛАНИРОВЩИКА (150 x Thread.Sleep(1))", statRows, theme.Accent);
            UiCore.FlushFrame(statSb);

            UiCore.DrawResultBox("ВЕРДИКТ ПЛАНИРОВЩИКА", new string[]
            {
                UiCore.Bold() + UiCore.Fg(verdictRgb) + verdict + UiCore.Normal()
            }, verdictRgb);
            SessionLog.Info("POWER", string.Format("Тест таймера: Avg={0:F2} мс, P95={1:F2} мс, Max={2:F2} мс, Jitter={3:F2} мс", avgMs, p95Ms, maxMs, jitterMs));

            List<AdviceItem> tips = new List<AdviceItem>();
            if (hasRes && curResMs >= 10.0)
            {
                tips.Add(MakeTip("РЕЖИМ ПРОСТОЯ", ConsoleColor.Cyan, "В простое Windows держит шаг таймера ~15.6 мс для экономии энергии \u2014 это норма. При запуске игр ОС сама ускоряет его до 0.5-1.0 мс."));
            }
            if (verdictRgb.R == UiCore.SEM_ERR.R && verdictRgb.G == UiCore.SEM_ERR.G && verdictRgb.B == UiCore.SEM_ERR.B)
            {
                tips.Add(MakeTip("ЧТО ПРОВЕРИТЬ", ConsoleColor.Yellow, "Закрой фоновые программы (пункт [7]) и проверь режим прерываний MSI/Affinity сетевой карты и GPU в пункте [8]."));
            }
            else
            {
                tips.Add(MakeTip("БЕЗ ПРАВОК ОС", ConsoleColor.Green, "Тест выполняется только на чтение и не меняет реестр или системный таймер (без фоновых служб и постоянных перехватов)."));
            }
            DrawAdviceBox("ПОЯСНЕНИЕ", tips);

            Pause();
        }

        static void RunStandbyListPurge()
        {
            UiCore.BeginScreen("ОЧИСТКА КЭШИРОВАННОЙ ПАМЯТИ (STANDBY LIST)");

            double beforeMb = NativeApi.GetStandbyMemoryMb();
            if (beforeMb >= 0.0)
            {
                UiCore.WriteLine(string.Format("  Standby List до очистки:     {0:F1} МБ", beforeMb), UiCore.TEXT_PRIMARY, false);
            }
            else
            {
                UiCore.WriteLine("  Standby List до очистки:     Недоступно (запрос отклонён ОС)", UiCore.SEM_WARN, false);
            }

            UiCore.WriteLine("  Выполняю MemoryPurgeStandbyList (NtSetSystemInformation)...", UiCore.TEXT_SECONDARY, false);

            string purgeErr;
            bool ok = NativeApi.PurgeStandbyList(out purgeErr);
            if (!ok)
            {
                SessionLog.Error("POWER", "Ошибка очистки Standby List: " + purgeErr);
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [ERR] Не удалось очистить Standby List: " + purgeErr, UiCore.SEM_ERR, true);

                List<AdviceItem> errTips = new List<AdviceItem>();
                errTips.Add(MakeTip("ПРИЧИНА", ConsoleColor.Yellow, "Операция требует прав Администратора и привилегии SeProfileSingleProcessPrivilege."));
                DrawAdviceBox("СОВЕТ", errTips);
                Pause();
                return;
            }

            Thread.Sleep(150);
            double afterMb = NativeApi.GetStandbyMemoryMb();

            if (beforeMb >= 0.0 && afterMb >= 0.0)
            {
                double freedMb = beforeMb - afterMb;
                if (freedMb < 0.0) freedMb = 0.0;

                SessionLog.Info("POWER", string.Format("Очистка Standby List: до={0:F1} МБ, после={1:F1} МБ, освобождено={2:F1} МБ", beforeMb, afterMb, freedMb));
                UiCore.WriteLine(string.Format("  Standby List после очистки:  {0:F1} МБ", afterMb), UiCore.SEM_OK, false);

                UiCore.DrawResultBox("ИТОГ ОЧИСТКИ STANDBY LIST", new string[]
                {
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("До: {0:F1} МБ   {1}   После: {2:F1} МБ", beforeMb, UiCore.CH_ARROW, afterMb),
                    UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + string.Format("Освобождено кэша ОЗУ: {0:F1} МБ", freedMb) + UiCore.Normal()
                }, UiCore.SEM_OK);
            }
            else
            {
                SessionLog.Info("POWER", "Очистка Standby List выполнена (счётчик объёма недоступен)");
                string detail = (afterMb >= 0.0)
                    ? string.Format("Текущий объём Standby List: {0:F1} МБ", afterMb)
                    : "Счётчик объёма Standby List недоступен в текущей конфигурации ОС";
                UiCore.DrawResultBox("ИТОГ ОЧИСТКИ STANDBY LIST", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + "Команда MemoryPurgeStandbyList выполнена успешно" + UiCore.Normal(),
                    UiCore.Fg(UiCore.TEXT_SECONDARY) + detail
                }, UiCore.SEM_OK);
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Очищен только резервный файловый кэш ОЗУ (Standby List) в памяти \u2014 реестр, файлы и работающие программы не затрагиваются."));
            tips.Add(MakeTip("КОГДА ПОЛЕЗНО", Accent, "Помогает убрать микрофризы перед запуском тяжёлых игр, когда кэш Windows занимает почти всю свободную ОЗУ."));
            DrawAdviceBox("СОВЕТ", tips);

            Pause();
        }

        static void MenuPowerAndTimer()
        {
            string statusMsg = "";
            Rgb statusRgb = UiCore.SEM_OK;

            while (true)
            {
                UiCore.BeginScreen("ПИТАНИЕ, БУСТ ЦП, ТАЙМЕР И STANDBY LIST");

                string schemeName = UiCore.TruncatePlain(GetActivePowerSchemeName(), 54);
                string acStatus = UiCore.TruncatePlain(FormatAcPowerStatus(), 54);
                string boostStatus = UiCore.TruncatePlain(FormatBoostStatus(true), 54);

                double minResMs, maxResMs, curResMs;
                bool hasTimerRes = NativeApi.TryQueryTimerResolutionMs(out minResMs, out maxResMs, out curResMs);
                string timerLine = hasTimerRes
                    ? string.Format("{0:F3} мс  (Мин: {1:F3} / Макс: {2:F3} мс)", curResMs, minResMs, maxResMs)
                    : "Недоступно";

                double standbyMb = NativeApi.GetStandbyMemoryMb();
                string standbyLine = (standbyMb >= 0.0)
                    ? string.Format("{0:F1} МБ (кэшированная ОЗУ Windows)", standbyMb)
                    : "Недоступно";

                UiCore.WriteLine("  Схема питания:      " + schemeName, UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  От сети (AC):       " + acStatus, UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  Буст процессора:    " + boostStatus, UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("  Таймер ОС (NT):     " + timerLine, UiCore.CurrentTheme.Accent, true);
                UiCore.WriteLine("  Standby List:       " + standbyLine, UiCore.TEXT_PRIMARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!IsLaptop)
                {
                    tips.Add(MakeTip("БУСТ ЦП", ConsoleColor.Green, "Для ПК оставь [1] Агрессивный и схему «Сбалансированная» \u2014 процессор сам разгоняется в играх и отдыхает в простое."));
                }
                else
                {
                    tips.Add(MakeTip("БУСТ ЦП", ConsoleColor.Yellow, "При сильном нагреве ЦП под нагрузкой пробуй [2] Умеренный или [3] Отключён (только от сети AC, с бэкапом)."));
                }
                tips.Add(MakeTip("ТАЙМЕР / ОЗУ", Accent, "[4] проверяет стабильность планировщика ОС (150 замеров, P95, джиттер). [5] очищает Standby List без изменения реестра."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Управление питанием, таймером и кэшем ОЗУ:", UiCore.TEXT_PRIMARY, true);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Буст ЦП: Агрессивный  \u2014 максимум частоты в играх (стандарт)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Буст ЦП: Умеренный    \u2014 плавный разгон (Enabled)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Буст ЦП: Отключён     \u2014 снижает перегрев 90+ C (ноутбук)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[4]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Тест таймера и джиттера ОС (150 замеров по 1 мс)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[5]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Очистка кэшированной памяти (Standby List Purge)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    [0] Назад в меню", UiCore.TEXT_SECONDARY, false);

                if (statusMsg.Length > 0)
                {
                    UiCore.WriteLine("  " + statusMsg, statusRgb, false);
                }

                UiCore.WritePrompt("Выбор [0-5] | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "0") return;
                if (ch.Length == 0)
                {
                    statusMsg = "";
                    continue;
                }

                statusMsg = "";
                if (ch == "4")
                {
                    RunTimerJitterTest();
                    continue;
                }
                if (ch == "5")
                {
                    RunStandbyListPurge();
                    continue;
                }

                if (ch == "1" || ch == "2" || ch == "3")
                {
                    try
                    {
                        string bErr;
                        if (!EnsureBackupWithAclPrompt(out bErr))
                        {
                            throw new InvalidOperationException("Бэкап не создан: " + bErr);
                        }
                        Guid scheme;
                        if (!TryGetActiveSchemeGuid(out scheme))
                        {
                            throw new InvalidOperationException("Не удалось получить активную схему питания.");
                        }
                        uint target = (ch == "1") ? 2u : (ch == "2" ? 1u : 0u);
                        bool prevCritical = CriticalWorkRunning;
                        CriticalWorkRunning = true;
                        try
                        {
                            UnhideBoostSettingOrThrow();
                            WritePowerAcOrThrow(scheme, GUID_SUB_CPU, GUID_SET_BOOST, target);
                            if (!TryApplyActiveScheme(scheme))
                            {
                                throw new InvalidOperationException("Не удалось применить активную схему питания.");
                            }
                        }
                        finally
                        {
                            CriticalWorkRunning = prevCritical;
                        }
                        statusMsg = "Применено: " + BoostCodeToName(target) + ".";
                        statusRgb = UiCore.SEM_OK;
                        SessionLog.Info("POWER", "Буст ЦП (AC) -> " + BoostCodeToName(target));
                    }
                    catch (Exception ex)
                    {
                        SessionLog.Error("POWER", "Ошибка изменения буста ЦП", ex);
                        statusMsg = UiCore.TruncatePlain("Ошибка применения буста: " + ex.Message.Replace("\r", " ").Replace("\n", " "), 78);
                        statusRgb = UiCore.SEM_ERR;
                    }
                }
                else
                {
                    statusMsg = "Неверный ввод. Доступно [0-5] (Esc \u2014 назад).";
                    statusRgb = UiCore.SEM_ERR;
                }
            }
        }

        // ==================== НАТИВНЫЙ WIN32 POWER API (POWRPROF.DLL) ====================
        static bool TryGetActiveSchemeGuid(out Guid schemeGuid)
        {
            schemeGuid = Guid.Empty;
            IntPtr ptr = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out ptr) != 0 || ptr == IntPtr.Zero)
                    return false;
                schemeGuid = (Guid)Marshal.PtrToStructure(ptr, typeof(Guid));
                return true;
            }
            catch { return false; }
            finally
            {
                if (ptr != IntPtr.Zero) LocalFree(ptr);
            }
        }

        static bool TryApplyActiveScheme(Guid schemeGuid)
        {
            try
            {
                return PowerSetActiveScheme(IntPtr.Zero, ref schemeGuid) == 0;
            }
            catch { return false; }
        }

        static bool TryReadPowerIndex(Guid schemeGuid, Guid subGuid, Guid setGuid, bool isAc, out uint val)
        {
            val = 0;
            try
            {
                uint err = isAc
                    ? PowerReadACValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, out val)
                    : PowerReadDCValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, out val);
                return err == 0;
            }
            catch { return false; }
        }

        static void WritePowerAcOrThrow(Guid schemeGuid, Guid subGuid, Guid setGuid, uint val)
        {
            uint err = PowerWriteACValueIndex(IntPtr.Zero, ref schemeGuid, ref subGuid, ref setGuid, val);
            if (err != 0)
            {
                throw new InvalidOperationException("PowerWriteACValueIndex вернул код ошибки " + err);
            }
        }

        static bool IsBoostSettingUnhidden()
        {
            try
            {
                Guid set = GUID_SET_BOOST;
                uint attrs = PowerReadSettingAttributes(IntPtr.Zero, ref set);
                if (HasModernStandby)
                {
                    return (attrs & POWER_ATTRIBUTE_HIDE) == 0 && (attrs & POWER_ATTRIBUTE_SHOW_AOAC) != 0;
                }
                return (attrs & POWER_ATTRIBUTE_HIDE) == 0;
            }
            catch
            {
                return false;
            }
        }

        static uint ReadBoostAttributes()
        {
            try
            {
                Guid sub = GUID_SUB_CPU;
                Guid set = GUID_SET_BOOST;
                return PowerReadSettingAttributes(ref sub, ref set);
            }
            catch
            {
                return 0;
            }
        }

        static bool PowerSchemeExists(Guid schemeGuid)
        {
            try
            {
                uint size = 0;
                uint err = PowerReadFriendlyName(IntPtr.Zero, ref schemeGuid, IntPtr.Zero, IntPtr.Zero, null, ref size);
                return (err == 0 || err == 234) && size > 0;
            }
            catch { return false; }
        }

        static string GetActivePowerSchemeName()
        {
            Guid scheme;
            if (!TryGetActiveSchemeGuid(out scheme)) return "Не определена";
            try
            {
                uint size = 0;
                uint err = PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
                if ((err == 0 || err == 234) && size > 0 && size < 4096)
                {
                    byte[] buf = new byte[size];
                    if (PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, buf, ref size) == 0)
                    {
                        string name = Encoding.Unicode.GetString(buf, 0, (int)size).TrimEnd('\0').Trim();
                        if (name.Length > 0) return name;
                    }
                }
            }
            catch { }
            return scheme.ToString();
        }

        static string FormatAcPowerStatus()
        {
            Guid scheme;
            if (!TryGetActiveSchemeGuid(out scheme)) return "Н/Д";

            uint usb, pcie, hdd;
            bool okU = TryReadPowerIndex(scheme, GUID_SUB_USB, GUID_SET_USB, true, out usb);
            bool okP = TryReadPowerIndex(scheme, GUID_SUB_PCIE, GUID_SET_PCIE, true, out pcie);
            bool okH = TryReadPowerIndex(scheme, GUID_SUB_HDD, GUID_SET_HDD, true, out hdd);

            string sUsb  = !okU ? "Н/Д" : (usb == 0 ? "Выкл" : "Вкл");
            string sPcie = !okP ? "Н/Д" : (pcie == 0 ? "Выкл" : "Вкл");
            string sHdd  = !okH ? "Н/Д" : (hdd == 0 ? "Никогда" : (hdd + " сек."));

            return string.Format("Сон USB: {0} | Сон PCIe: {1} | Диски: {2}", sUsb, sPcie, sHdd);
        }

        static string FormatBoostStatus(bool isAc)
        {
            Guid scheme;
            uint code;
            if (!TryGetActiveSchemeGuid(out scheme) || !TryReadPowerIndex(scheme, GUID_SUB_CPU, GUID_SET_BOOST, isAc, out code))
            {
                return "Недоступно";
            }
            return BoostCodeToName(code);
        }

        static string BoostCodeToName(uint code)
        {
            switch (code)
            {
                case 0: return "Отключён (Disabled)";
                case 1: return "Умеренный (Enabled)";
                case 2: return "Агрессивный (Aggressive)";
                case 3: return "Эффективный (Efficient Enabled)";
                case 4: return "Эффективный агрессивный";
                case 5: return "Агрессивный с гарантией";
                case 6: return "Эффективный агрессивный с гарантией";
                default: return "Код " + code;
            }
        }
    }
}
