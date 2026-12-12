using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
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
        public int MsiValue;
        public int Priority;
        public bool HasDevicePolicy;
        public int DevicePolicy;
        public bool DevicePolicyUnsupported;
        public bool HasAffinityMask;
        public ulong AffinityMask;
        public bool AffinityMaskUnsupported;
        public bool IsCritical;
        public bool IsStorageCritical;
    }

    partial class Program
    {
        // ==================== [1] ВЫБОР РЕЖИМА ОПТИМИЗАЦИИ ====================
        static void MenuOptimizationModes()
        {
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";
            UiTheme theme = UiCore.CurrentTheme;

            while (true)
            {
                StringBuilder sb = new StringBuilder(4096);
                UiCore.BeginFrame(sb, 12, false);

                UiCore.AppendHudTop(sb, theme, "РЕЖИМЫ ОПТИМИЗАЦИИ // " + devTag);
                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendPanelRow(sb, theme,
                    "  " + UiCore.Fg(theme.Accent) + UiCore.CH_SQ + " " + UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) +
                    "ВЫБЕРИТЕ ПРОФИЛЬ АУДИТА И ОПТИМИЗАЦИИ WINDOWS" + UiCore.Normal());
                UiCore.AppendPanelEmpty(sb, theme);

                UiCore.AppendHalfCardPair(
                    sb, theme,
                    "1", "BASELINE", "", false,
                    "Базовая очистка ОС",
                    "Реклама, GameDVR, эффекты",
                    "2", "PRO GAMING", "РЕКОМ.", true,
                    "100% проверенный стек",
                    IsLaptop ? "Game Mode + меню Turbo Boost" : "AC питание, Game Mode, твики");

                UiCore.AppendPanelEmpty(sb, theme);
                UiCore.AppendHudBottom(sb, theme, "0", "Назад в главное меню", devTag);
                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!IsLaptop)
                {
                    tips.Add(MakeTip("ДЛЯ ИГР", Accent, "Выбирай [2] PRO GAMING — только 100% проверенные настройки Windows (питание AC, Game Mode, GameDVR, отключение рекламы и Fast Startup)."));
                    tips.Add(MakeTip("ДЛЯ УЧЁБЫ / РАБОТЫ", ConsoleColor.Cyan, "Если почти не играешь — хватит [1] BASELINE. Уберёт рекламу Windows, фоновую запись, прозрачность и лишний мусор."));
                    if (HasModernStandby)
                    {
                        tips.Add(MakeTip("MODERN STANDBY", ConsoleColor.Yellow, "На системе обнаружен Modern Standby (S0ix) — сон USB и PCIe ASPM автоматически защищены и меняться не будут."));
                    }
                    else
                    {
                        tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Без плацебо-правок, HAGS не форсируется, службы не вырезаются. Перед правками создаётся защищённый бэкап (откат в [10])."));
                    }
                }
                else
                {
                    tips.Add(MakeTip("ДЛЯ ИГР ОТ СЕТИ", Accent, "Выбирай [2] PRO GAMING — настраивает Game Mode, GameDVR, убирает рекламу/прозрачность и открывает меню Turbo Boost в [9]."));
                    tips.Add(MakeTip("ЗАЩИТА НОУТБУКА", ConsoleColor.Green, "Сон USB, PCIe ASPM (Modern Standby S0ix) и режим от батареи (DC) не трогаются — NVMe и батарея под защитой."));
                    tips.Add(MakeTip("ДЛЯ РАБОТЫ", ConsoleColor.Cyan, "Для тихой повседневной работы без игр выбери [1] BASELINE."));
                }
                DrawAdviceBox("ЧТО ВЫБРАТЬ", tips);

                UiCore.WritePrompt("Выберите режим [0-2]");
                string rawCh = Console.ReadLine();
                if (rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "1")
                {
                    RunOptimizationProfile(false);
                }
                else if (ch == "2")
                {
                    RunOptimizationProfile(true);
                }
                else if (ch == "0" || ch == "")
                {
                    return;
                }
                else
                {
                    UiCore.WriteLine("  Введи 1, 2 или 0.", UiCore.SEM_ERR, false);
                    Thread.Sleep(700);
                }
            }
        }

        static void RunOptimizationProfile(bool isProGaming)
        {
            string profileName = isProGaming ? "PRO GAMING" : "BASELINE";
            string devTag = IsLaptop ? "LAPTOP" : "DESKTOP";

            UiCore.BeginScreen("АУДИТ: " + profileName + "  //  " + devTag);
            UiCore.WriteLine("  Сканирую параметры системы...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

            List<CheckItem> checks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int score = PrintAuditResults(checks);

            if (isProGaming) CheckExtraWarnings();

            if (score == checks.Count)
            {
                List<AdviceItem> doneTips = new List<AdviceItem>();
                doneTips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "В режиме " + profileName + " все проверенные параметры уже в идеале — менять ничего не нужно."));
                if (isProGaming && IsLaptop)
                {
                    doneTips.Add(MakeTip("НАГРЕВ", Accent, "Если ноутбук греется до 90-95 C в играх, зайди в пункт [9] и попробуй снизить режим Turbo Boost."));
                }
                DrawAdviceBox("СОВЕТ", doneTips);

                if (!isProGaming)
                {
                    OfferQuickTempClean();
                }

                Pause();
                return;
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Будут применены следующие безопасные правки:", UiCore.CurrentTheme.Accent, true);
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    UiCore.WriteLine("    \u2022 " + checks[i].FixDescription, UiCore.TEXT_PRIMARY, false);
                }
            }

            List<AdviceItem> applyTips = new List<AdviceItem>();
            applyTips.Add(MakeTip("ЧТО НАЖАТЬ", ConsoleColor.Green, "Жми Y для применения. Программа сама сохранит исходное состояние в защищённый бэкап (откат в пункте [10])."));
            if (IsLaptopProtected() || HasModernStandby)
            {
                applyTips.Add(MakeTip("ЗАЩИТА СНА", ConsoleColor.Yellow, "Modern Standby (PCIe ASPM / USB) и параметры от батареи (DC) не затрагиваются."));
            }
            if (isProGaming && DetectedLaptop && ForceDesktopOverride)
            {
                applyTips.Add(MakeTip("ВНИМАНИЕ", ConsoleColor.Yellow, "Обнаружен ноутбук, но вы подтвердили режим DESKTOP — настройки ПК применяются по вашему выбору."));
            }
            DrawAdviceBox("СОВЕТ", applyTips);

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Применить режим " + profileName + "? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                UiCore.WriteLine("  Отменено. Ничего не изменено.", UiCore.TEXT_SECONDARY, false);
                Pause();
                return;
            }

            string bErr;
            if (!EnsureBackupWithAclPrompt(out bErr))
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Остановка: не удалось создать или проверить защищённый бэкап (" + bErr + ").", UiCore.SEM_ERR, true);
                Pause();
                return;
            }
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Резервная копия проверена: " + BackupPath, UiCore.TEXT_SECONDARY, false);

            bool needsReboot = false;
            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Применяю настройки...", UiCore.TEXT_PRIMARY, false);
            for (int i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Passed && checks[i].ApplyFix != null)
                {
                    try
                    {
                        checks[i].ApplyFix();
                        if (checks[i].NeedsReboot) needsReboot = true;
                        UiCore.WriteLine("    [OK] " + checks[i].Name, UiCore.SEM_OK, false);
                    }
                    catch (Exception ex)
                    {
                        UiCore.WriteLine("    [ERR] " + checks[i].Name + ": " + ex.Message, UiCore.SEM_ERR, false);
                    }
                }
            }

            Guid curScheme;
            if (TryGetActiveSchemeGuid(out curScheme))
            {
                TryApplyActiveScheme(curScheme);
            }

            if (!isProGaming)
            {
                OfferQuickTempClean();
            }

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Повторная проверка системы...", UiCore.TEXT_SECONDARY, false);
            Thread.Sleep(500);
            UiCore.BeginScreen("ИТОГ РЕЖИМА " + profileName + "  //  " + devTag);

            List<CheckItem> afterChecks = isProGaming ? RunProGamingChecks() : RunBaselineChecks();
            int newScore = PrintAuditResults(afterChecks);

            UiCore.DrawResultBox("ИТОГ ОПТИМИЗАЦИИ", new string[]
            {
                UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("РЕЗУЛЬТАТ ({0}):  {1} / {2}", profileName, newScore, afterChecks.Count) + UiCore.Normal(),
                UiCore.Fg(UiCore.SEM_OK) + (isProGaming ? "Система настроена под игры — приятной игры!" : "Базовая оптимизация завершена!")
            }, UiCore.SEM_OK);

            List<AdviceItem> postTips = new List<AdviceItem>();
            if (needsReboot)
            {
                postTips.Add(MakeTip("ПЕРЕЗАГРУЗКА", ConsoleColor.Yellow, "Перезагрузи компьютер один раз, чтобы все новые настройки вступили в силу."));
            }
            if (isProGaming && IsLaptop)
            {
                postTips.Add(MakeTip("НАГРЕВ", Accent, "Если процессор греется выше 90 C в играх, зайди в пункт [9] для управления Turbo Boost."));
            }
            if (postTips.Count > 0)
            {
                DrawAdviceBox("ЧТО СДЕЛАТЬ ДАЛЬШЕ", postTips);
            }

            Pause();
        }

        static void OfferQuickTempClean()
        {
            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Заодно очистить старые временные файлы (>24 ч. в Temp)? [Y/N]: ");
            if (IsYesInput(Console.ReadLine()))
            {
                long freedBytes = 0;
                int deletedFiles = 0;
                DateTime cutoff = DateTime.UtcNow.AddHours(-24);
                string userTemp = GetSafeUserTempDir();
                if (!string.IsNullOrEmpty(userTemp))
                {
                    CleanFolderSafe(userTemp, cutoff, ref freedBytes, ref deletedFiles);
                }
                CleanFolderSafe(WindowsTempDir, cutoff, ref freedBytes, ref deletedFiles);
                UiCore.WriteLine(string.Format("  Очищено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0), UiCore.SEM_OK, false);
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
                FixDescription = "Убрать рекламные предложения и всплывающие советы в меню Пуск и Параметрах",
                ApplyFix = delegate { DisableCdmSuggestions(); }
            });

            int adId = GetRegInt(RegistryHive.CurrentUser, REG_ADINFO, "Enabled", 1);
            int tailored = GetRegInt(RegistryHive.CurrentUser, REG_PRIVACY, "TailoredExperiencesWithDiagnosticDataEnabled", 1);
            list.Add(new CheckItem
            {
                Name = "Рекламный ID и персонализация",
                Passed = (adId == 0 && tailored == 0),
                CurrentState = (adId == 0 && tailored == 0 ? "Отключены" : "Активны"),
                FixDescription = "Отключить рекламный идентификатор и персонализацию на основе диагностики",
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
                    FixDescription = "Отключить временное отключение USB-портов (убирает задержку пробуждения периферии)",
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
                    FixDescription = "Официально открыть скрытую настройку Turbo Boost (Win32 API, управление в [9])",
                    ApplyFix = delegate { UnhideBoostSettingOrThrow(); }
                });
            }

            return list;
        }

        static void UnhideBoostSettingOrThrow()
        {
            Guid sub = GUID_SUB_CPU;
            Guid set = GUID_SET_BOOST;
            uint curAttrs = PowerReadSettingAttributes(ref sub, ref set);
            uint newAttrs = curAttrs & ~POWER_ATTRIBUTE_HIDE;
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
        static void MenuTempCleaner()
        {
            UiCore.BeginScreen("БЕЗОПАСНАЯ ОЧИСТКА ВРЕМЕННЫХ ФАЙЛОВ");
            string userTemp = GetSafeUserTempDir();
            UiCore.WriteLine("  Папки: " + (string.IsNullOrEmpty(userTemp) ? "(недоступна)" : userTemp), UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("         " + WindowsTempDir, UiCore.TEXT_PRIMARY, false);
            UiCore.WriteLine("  Фильтр: только файлы старше 24 ч. (создание и изменение), без Junction.", UiCore.TEXT_SECONDARY, false);

            List<AdviceItem> tips = new List<AdviceItem>();
            tips.Add(MakeTip("ЧТО УДАЛИТСЯ", ConsoleColor.Green, "Только старый временный мусор Windows. Игры, кэш шейдеров, свежие установщики и личные файлы не пострадают."));
            tips.Add(MakeTip("КОГДА ЧИСТИТЬ", Accent, "Запускай раз в 2-4 недели. Перед нажатием Y лучше закрыть браузер и игры, чтобы очистилось больше файлов."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Начать очистку? [Y/N]: ");
            if (!IsYesInput(Console.ReadLine()))
            {
                Pause();
                return;
            }

            long freedBytes = 0;
            int deletedFiles = 0;
            DateTime cutoff = DateTime.UtcNow.AddHours(-24);

            if (!string.IsNullOrEmpty(userTemp))
            {
                CleanFolderSafe(userTemp, cutoff, ref freedBytes, ref deletedFiles);
            }
            CleanFolderSafe(WindowsTempDir, cutoff, ref freedBytes, ref deletedFiles);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine(string.Format("  Готово! Удалено файлов: {0}, освобождено: {1:F1} МБ.", deletedFiles, freedBytes / 1048576.0), UiCore.SEM_OK, true);
            Pause();
        }

        static string GetSafeUserTempDir()
        {
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(localApp)) return null;
                string tempDir = Path.Combine(localApp, "Temp");
                if (!Directory.Exists(tempDir)) return null;
                if (HasReparsePointInPath(tempDir)) return null;
                return tempDir;
            }
            catch { return null; }
        }

        static bool HasReparsePointInPath(string fullPath)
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

        static void CleanFolderSafe(string rootPath, DateTime cutoffUtc, ref long freed, ref int count)
        {
            if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath)) return;
            if (HasReparsePointInPath(rootPath)) return;

            const int MAX_DEPTH = 64;
            Stack<DirEntry> stack = new Stack<DirEntry>();
            stack.Push(new DirEntry(rootPath, 0));

            while (stack.Count > 0)
            {
                DirEntry entry = stack.Pop();
                string curPath = entry.Path;

                if (!entry.ChildrenQueued)
                {
                    try
                    {
                        if ((File.GetAttributes(curPath) & FileAttributes.ReparsePoint) != 0)
                            continue;
                    }
                    catch { continue; }

                    string[] files;
                    try { files = Directory.GetFiles(curPath); }
                    catch { files = new string[0]; }

                    for (int i = 0; i < files.Length; i++)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(files[i]);
                            if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                            if (fi.LastWriteTimeUtc >= cutoffUtc || fi.CreationTimeUtc >= cutoffUtc) continue;
                            if ((fi.Attributes & FileAttributes.ReadOnly) != 0)
                            {
                                fi.Attributes = fi.Attributes & ~FileAttributes.ReadOnly;
                            }
                            long len = fi.Length;
                            fi.Delete();
                            freed += len;
                            count++;
                        }
                        catch { }
                    }

                    if (entry.Depth > 0)
                    {
                        entry.ChildrenQueued = true;
                        stack.Push(entry);
                    }

                    if (entry.Depth < MAX_DEPTH)
                    {
                        string[] dirs;
                        try { dirs = Directory.GetDirectories(curPath); }
                        catch { dirs = new string[0]; }

                        for (int i = 0; i < dirs.Length; i++)
                        {
                            try
                            {
                                if ((File.GetAttributes(dirs[i]) & FileAttributes.ReparsePoint) != 0) continue;
                                stack.Push(new DirEntry(dirs[i], entry.Depth + 1));
                            }
                            catch { }
                        }
                    }
                }
                else
                {
                    try
                    {
                        if ((File.GetAttributes(curPath) & FileAttributes.ReparsePoint) != 0) continue;
                        if (Directory.GetFiles(curPath).Length == 0 && Directory.GetDirectories(curPath).Length == 0)
                        {
                            DirectoryInfo di = new DirectoryInfo(curPath);
                            if (di.LastWriteTimeUtc < cutoffUtc && di.CreationTimeUtc < cutoffUtc)
                            {
                                Directory.Delete(curPath, false);
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        // ==================== [6] СЕТЬ И ПИНГ ====================
        static void MenuNetworkCheck()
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
            }

            List<AdviceItem> tips = new List<AdviceItem>();
            if (lost > 0)
            {
                tips.Add(MakeTip("ПОТЕРИ ПАКЕТОВ", ConsoleColor.Red, "Есть потери! В онлайн-играх будут лаги. Перейди с Wi-Fi на кабель, проверь провод и перезагрузи роутер."));
            }
            else if (times.Count > 0 && (max - min) > 15)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Yellow, "Пинг прыгает (разброс " + (max - min) + " мс). Закрой торренты и загрузки в фоне, по возможности подключи кабель."));
            }
            else if (times.Count > 0)
            {
                tips.Add(MakeTip("СТАБИЛЬНОСТЬ", ConsoleColor.Green, "Отличная связь: 0 потерь и ровный пинг — с интернетом всё в порядке."));
            }
            else
            {
                tips.Add(MakeTip("СЕТЬ", ConsoleColor.Red, "Сервер 1.1.1.1 не отвечает — проверь подключение к интернету или брандмауэр."));
            }
            tips.Add(MakeTip("СБРОС DNS", Accent, "Нажми Y, если сайты открываются долго или игра не пускает на сервер. Это безопасно и занимает секунду."));
            DrawAdviceBox("СОВЕТ", tips);

            UiCore.WriteEmptyLine();
            UiCore.WriteInlinePrompt("Сбросить кэш DNS (ipconfig /flushdns)? [Y/N]: ");
            if (IsYesInput(Console.ReadLine()))
            {
                string flushOut = TrimLinesRight(RunCmd(ExeIpConfig, "/flushdns"));
                string[] fLines = flushOut.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < fLines.Length; i++)
                {
                    UiCore.WriteLine("  " + fLines[i], UiCore.SEM_OK, false);
                }
            }

            Pause();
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

        static void MenuStartupAndProcesses()
        {
            string statusBanner = "";
            Rgb statusColor = UiCore.SEM_OK;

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
                        "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) +
                        "#    Статус  Источник  Программа");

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
                            "  " + UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(it.SourceTag, 7) +
                            " " + UiCore.Fg(nameRgb) + dispName + sysTag;
                        stRows.Add(row);
                    }
                }
                UiCore.DrawStandaloneCard(sb, "АВТОЗАГРУЗКА WINDOWS (StartupApproved)", stRows, theme.Accent);

                if (statusBanner.Length > 0)
                {
                    sb.Append(UiCore.CanvasEol());
                    sb.Append(UiCore.Bg(UiCore.BG_CANVAS));
                    sb.Append(UiCore.LeftMargin() + "  " + UiCore.Bold() + UiCore.Fg(statusColor) + UiCore.CH_SQ + " " + statusBanner + UiCore.Normal());
                    sb.Append(UiCore.CanvasEol());
                }

                UiCore.FlushFrame(sb);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("УПРАВЛЕНИЕ", Accent, "Введи номер (3) или несколько через запятую/пробел (2, 5, 6) для переключения. 0 или Esc — возврат в меню."));
                tips.Add(MakeTip("БЕЗОПАСНОСТЬ", ConsoleColor.Green, "Ключи реестра и ярлыки не удаляются — используется штатный StartupApproved (полная синхронизация с Диспетчером задач)."));
                tips.Add(MakeTip("СИСТЕМА", ConsoleColor.Yellow, "Элементы [СИСТЕМА] (защита, аудио, GPU, тачпад) защищены дополнительным подтверждением Y/Д перед отключением."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WritePrompt("Номера для переключения (пример: 2, 5) | 0 или Esc — назад");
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
                    statusBanner = "";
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

                if (selectedIndices.Count == 0)
                {
                    statusBanner = "Неверный ввод. Введи номера от 1 до " + startupItems.Count + " (или 0 / Esc для выхода).";
                    statusColor = UiCore.SEM_ERR;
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
                        UiCore.WriteLine("  [!] «" + target.Name + "» помечен как [СИСТЕМА] (защита или драйвер).", UiCore.SEM_WARN, true);
                        UiCore.WriteInlinePrompt("Отключить этот системный элемент? [Y/Д — да, любая другая — отмена]: ");
                        bool confEsc;
                        string confRaw = ReadLineOrEsc(out confEsc);
                        if (confEsc || !IsYesInput(confRaw))
                        {
                            skippedList.Add(target.Name);
                            continue;
                        }
                    }

                    try
                    {
                        SetStartupApprovedState(target, targetEnable);
                        changedList.Add(target.Name + " " + UiCore.CH_ARROW + " " + (targetEnable ? "[ВКЛ]" : "[ВЫКЛ]"));
                    }
                    catch (Exception ex)
                    {
                        errorList.Add(target.Name + " (" + ex.Message + ")");
                    }
                }

                List<string> summaryParts = new List<string>();
                if (changedList.Count > 0) summaryParts.Add("Изменено: " + string.Join(", ", changedList.ToArray()));
                if (skippedList.Count > 0) summaryParts.Add("Отменено: " + string.Join(", ", skippedList.ToArray()));
                if (invalidTokens.Count > 0) summaryParts.Add("Не найдено: " + string.Join(", ", invalidTokens.ToArray()));
                if (errorList.Count > 0) summaryParts.Add("Ошибки: " + string.Join("; ", errorList.ToArray()));

                statusBanner = UiCore.TruncatePlain(string.Join(" | ", summaryParts.ToArray()), 70);
                statusColor = (errorList.Count > 0) ? UiCore.SEM_ERR : ((changedList.Count > 0) ? UiCore.SEM_OK : UiCore.SEM_WARN);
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

        static void ReadMsiAffinityState(MsiDevice d)
        {
            d.HasDevicePolicy = false;
            d.DevicePolicy = -1;
            d.DevicePolicyUnsupported = false;
            d.HasAffinityMask = false;
            d.AffinityMask = 0UL;
            d.AffinityMaskUnsupported = false;

            try
            {
                using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(d.InstanceId)))
                {
                    if (k == null) return;

                    object polObj = k.GetValue("DevicePolicy", null);
                    if (polObj != null)
                    {
                        d.HasDevicePolicy = true;
                        RegistryValueKind polKind = k.GetValueKind("DevicePolicy");
                        if (polKind == RegistryValueKind.DWord)
                        {
                            d.DevicePolicy = Convert.ToInt32(polObj);
                            if (d.DevicePolicy < 0)
                            {
                                d.DevicePolicyUnsupported = true;
                            }
                        }
                        else
                        {
                            d.DevicePolicyUnsupported = true;
                        }
                    }

                    object maskObj = k.GetValue("AssignmentSetOverride", null);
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
            catch { }
        }

        static void RefreshMsiState(MsiDevice d)
        {
            d.MsiBranchExists = RegKeyExists(RegistryHive.LocalMachine, MsiPropsKey(d.InstanceId));
            d.MsiValue = GetRegInt(RegistryHive.LocalMachine, MsiPropsKey(d.InstanceId), "MSISupported", -1);
            d.Priority = GetRegInt(RegistryHive.LocalMachine, MsiAffinityKey(d.InstanceId), "DevicePriority", -1);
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

            if (!d.HasDevicePolicy && !d.HasAffinityMask)
            {
                return "Авто";
            }
            if (d.DevicePolicyUnsupported || d.AffinityMaskUnsupported)
            {
                isCustom = true;
                return "Нестанд.";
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
            if (!d.MsiBranchExists) return "[НЕТ ПОДД.]";
            return (d.MsiValue == 1) ? "[ВКЛ]" : "[ВЫКЛ]";
        }

        static string PriorityText(int p)
        {
            if (p <= 0) return "По умолч.";
            if (p == 1) return "Низкий";
            if (p == 2) return "Обычный";
            if (p == 3) return "Высокий";
            return "Код " + p.ToString(CultureInfo.InvariantCulture);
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
        }

        static int WriteMsiPriority(string id, int prio, out string err)
        {
            err = "";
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
        }

        static void AddMsiResult(List<string> resultRows, Rgb color, string plainText)
        {
            resultRows.Add("  " + UiCore.Fg(color) + UiCore.TruncatePlain(plainText, 78));
        }

        static void HandleMsiToggle(MsiDevice d, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

            if (!d.MsiBranchExists)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": контроллер/драйвер не поддерживает MSI — включение запрещено");
                return;
            }

            int target = (d.MsiValue == 1) ? 0 : 1;

            if (target == 0 && d.IsCritical)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] РИСК: «" + UiCore.TruncatePlain(d.Name, 50) + "» — контроллер хранения / USB xHCI.", UiCore.SEM_ERR, true);
                UiCore.WriteLine("      Отключение MSI может вызвать отвал диска/USB или незагружаемую Windows.", UiCore.SEM_ERR, true);
                UiCore.WriteInlinePrompt("Всё равно отключить MSI? [Y/Д — да, любая другая — отмена]: ");
                bool confEsc;
                string confRaw = ReadLineOrEsc(out confEsc);
                if (confEsc || !IsYesInput(confRaw))
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN, "Отменено: " + d.Name);
                    return;
                }
            }

            string bErr;
            if (!EnsureMsiBackup(d, out bErr))
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[БЭКАП] " + d.Name + ": " + bErr + " — изменение отменено");
                return;
            }

            string wErr;
            int rc = WriteMsiSupported(d.InstanceId, target, out wErr);
            if (rc == 0)
            {
                AddMsiResult(resultRows, UiCore.SEM_OK,
                    d.Name + " " + UiCore.CH_ARROW + " " + (target == 1 ? "[ВКЛ]" : "[ВЫКЛ]"));
                rebootNote = true;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": контроллер/драйвер не поддерживает MSI");
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
            }
        }

        static void HandleMsiPriority(MsiDevice d, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

            UiCore.WriteEmptyLine();
            UiCore.WriteLine("  Приоритет прерываний: «" + UiCore.TruncatePlain(d.Name, 44) + "» (сейчас: " + PriorityText(d.Priority) + ")",
                UiCore.CurrentTheme.Accent, true);
            UiCore.WriteLine("    [0] По умолчанию   [1] Низкий   [2] Обычный   [3] Высокий", UiCore.TEXT_PRIMARY, false);
            UiCore.WriteInlinePrompt("Выбор [0-3], Esc — отмена: ");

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

            bool same = (newPrio == 0 && d.Priority <= 0) || (newPrio > 0 && d.Priority == newPrio);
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
                rebootNote = true;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": ветка Device Parameters отсутствует");
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
            }
        }

        static int WriteMsiAffinity(string id, bool resetAuto, int logicalCpu, out string err)
        {
            err = "";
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
                            aff.SetValue("DevicePolicy", 4, RegistryValueKind.DWord);
                            aff.SetValue("AssignmentSetOverride", BitConverter.GetBytes(mask), RegistryValueKind.Binary);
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
        }

        static void HandleMsiAffinity(MsiDevice d, List<ulong> coreMasks, List<string> resultRows, ref bool rebootNote)
        {
            RefreshMsiState(d);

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
                UiCore.WriteInlinePrompt(string.Format("Выбор ядра [0-{0}], Esc \u2014 отмена: ", coreMasks.Count));
            }
            else
            {
                string noTopoMsg = (Environment.ProcessorCount > 64)
                    ? "  [!] Автотопология для >64 потоков не поддерживается (доступен только [0] Авто)."
                    : "  [!] Топология физических ядер недоступна (доступен только [0] Авто).";
                UiCore.WriteLine(noTopoMsg, UiCore.SEM_WARN, false);
                UiCore.WriteInlinePrompt("Выбор [0], Esc \u2014 отмена: ");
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
                if (!d.HasDevicePolicy && !d.HasAffinityMask)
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
                    rebootNote = true;
                }
                else if (rc0 == 1)
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN,
                        "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
                }
                else
                {
                    AddMsiResult(resultRows, UiCore.SEM_ERR,
                        "[ОШИБКА] " + d.Name + ": " + wErr0);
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

            if (d.HasDevicePolicy && !d.DevicePolicyUnsupported && d.DevicePolicy == 4 &&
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
                UiCore.WriteInlinePrompt("Всё равно привязать прерывания к Ядру " + coreIdx + "? [Y/Д \u2014 да, любая другая \u2014 отмена]: ");
                bool confEsc;
                string confRaw = ReadLineOrEsc(out confEsc);
                if (confEsc || !IsYesInput(confRaw))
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
                rebootNote = true;
            }
            else if (rc == 1)
            {
                AddMsiResult(resultRows, UiCore.SEM_WARN,
                    "[НЕТ ПРАВ] " + d.Name + ": ветка защищена (SYSTEM), изменение невозможно");
            }
            else if (rc == 3)
            {
                AddMsiResult(resultRows, UiCore.TEXT_SECONDARY,
                    "[НЕТ ПОДД.] " + d.Name + ": ветка Device Parameters отсутствует");
            }
            else
            {
                AddMsiResult(resultRows, UiCore.SEM_ERR,
                    "[ОШИБКА] " + d.Name + ": " + wErr);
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
                        string prioText = PriorityText(d.Priority);

                        bool affCore0, affCustom;
                        string affText = FormatAffinityCell(d, coreMasks, out affCore0, out affCustom);

                        Rgb catRgb = d.IsCritical ? UiCore.SEM_WARN : UiCore.TEXT_SECONDARY;
                        Rgb nameRgb = d.MsiBranchExists ? UiCore.TEXT_PRIMARY : UiCore.TEXT_SECONDARY;
                        bool msiOn = d.MsiBranchExists && d.MsiValue == 1;
                        string statusCell = msiOn
                            ? (UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + PadFixed(status, 11) + UiCore.Normal())
                            : (UiCore.Fg(UiCore.TEXT_SECONDARY) + PadFixed(status, 11));
                        Rgb prioRgb = (d.Priority <= 0) ? UiCore.TEXT_SECONDARY : UiCore.TEXT_PRIMARY;
                        Rgb affRgb = affCore0 ? UiCore.SEM_WARN : (affCustom ? theme.Accent : UiCore.TEXT_SECONDARY);

                        string row =
                            " " + UiCore.Bold() + UiCore.Fg(theme.Accent) + idxStr + UiCore.Normal() +
                            " " + UiCore.Fg(catRgb) + PadFixed(d.Category, 7) +
                            " " + UiCore.Fg(nameRgb) + PadFixed(UiCore.TruncatePlain(d.Name, 35), 35) +
                            " " + statusCell +
                            " " + UiCore.Fg(prioRgb) + PadFixed(prioText, 9) +
                            " " + (affCustom ? UiCore.Bold() : "") + UiCore.Fg(affRgb) + PadFixed(affText, 9) + UiCore.Normal();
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
                tips.Add(MakeTip("УПРАВЛЕНИЕ", Accent, "Номер (1, 3) \u2014 MSI ВКЛ/ВЫКЛ. p N (п N) \u2014 приоритет. a N (а N) \u2014 привязка к физ. ядру ЦП (Affinity). 0 / Esc \u2014 назад."));
                tips.Add(MakeTip("AFFINITY", ConsoleColor.Cyan, "GPU/Сеть/USB иногда разводят по отдельным свободным ядрам (не Ядро 0). Для отмены привязки выбери [0] Авто или откат в [10]."));
                tips.Add(MakeTip("РИСК", ConsoleColor.Yellow, "NVMe/SATA/USB xHCI критичны: отключение MSI и привязка контроллеров хранения (или выбор Ядра 0) требуют подтверждения Y/Д."));
                DrawAdviceBox("СОВЕТ", tips);

                UiCore.WritePrompt("MSI (1, 3) | p N \u2014 приор. | a N \u2014 ядро | 0 / Esc \u2014 назад");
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

                string lower = trimmed.ToLowerInvariant();
                if (lower[0] == 'p' || lower[0] == '\u043F')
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

                if (lower[0] == 'a' || lower[0] == '\u0430')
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
                            "Неверный ввод. Введи номера от 1 до " + devices.Count + " (или p N, a N, 0 / Esc).");
                    }
                    continue;
                }

                if (invalidTokens.Count > 0)
                {
                    AddMsiResult(resultRows, UiCore.SEM_WARN,
                        "Не найдено: " + string.Join(", ", invalidTokens.ToArray()));
                }

                for (int i = 0; i < selectedIndices.Count; i++)
                {
                    HandleMsiToggle(devices[selectedIndices[i] - 1], resultRows, ref rebootNote);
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
                tips.Add(MakeTip("БЕЗ ПРАВОК ОС", ConsoleColor.Green, "Тест выполняется только на чтение и не меняет реестр или системный таймер (никаких фоновых костылей)."));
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

                UiCore.WriteLine(string.Format("  Standby List после очистки:  {0:F1} МБ", afterMb), UiCore.SEM_OK, false);

                UiCore.DrawResultBox("ИТОГ ОЧИСТКИ STANDBY LIST", new string[]
                {
                    UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("До: {0:F1} МБ   {1}   После: {2:F1} МБ", beforeMb, UiCore.CH_ARROW, afterMb),
                    UiCore.Bold() + UiCore.Fg(UiCore.SEM_OK) + string.Format("Освобождено кэша ОЗУ: {0:F1} МБ", freedMb) + UiCore.Normal()
                }, UiCore.SEM_OK);
            }
            else
            {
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
                    tips.Add(MakeTip("БУСТ ЦП", ConsoleColor.Yellow, "При нагреве до 90-95 C пробуй [2] Умеренный или [3] Отключён (влияет только на работу от сети AC, бэкап создаётся автоматически)."));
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

                UiCore.WritePrompt("Выбор [0-5] | Esc \u2014 назад");
                bool escaped;
                string rawCh = ReadLineOrEsc(out escaped);
                if (escaped || rawCh == null) return;
                string ch = rawCh.Trim();

                if (ch == "0" || ch == "") return;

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
                        UnhideBoostSettingOrThrow();
                        WritePowerAcOrThrow(scheme, GUID_SUB_CPU, GUID_SET_BOOST, target);
                        if (!TryApplyActiveScheme(scheme))
                        {
                            throw new InvalidOperationException("Не удалось применить активную схему питания.");
                        }
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Применено: " + BoostCodeToName(target) + "!", UiCore.SEM_OK, true);
                    }
                    catch (Exception ex)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Ошибка применения буста: " + ex.Message, UiCore.SEM_ERR, true);
                    }
                    Thread.Sleep(900);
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
                Guid sub = GUID_SUB_CPU;
                Guid set = GUID_SET_BOOST;
                uint attrs = PowerReadSettingAttributes(ref sub, ref set);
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
