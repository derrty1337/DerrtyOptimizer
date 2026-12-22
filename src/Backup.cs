using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace DerrtyOptimizer
{
    partial class Program
    {
        // ==================== [10] БЭКАП И ОТКАТ ====================
        static void MenuBackupAndRollback()
        {
            string statusMsg = "";
            Rgb statusCol = UiCore.SEM_ERR;

            while (true)
            {
                UiCore.BeginScreen("БЭКАП, ОТКАТ И ТОЧКА ВОССТАНОВЛЕНИЯ");

                string secErr;
                bool secOk = ValidateExistingBackupSecurity(out secErr);
                bool canRepairAcl = !secOk && CanRepairBackupAcl();
                string valErr = "";
                bool hasValid = secOk && HasValidBackup(out valErr);

                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[1]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Откатить настройки оптимизатора (вернуть как было)", UiCore.TEXT_PRIMARY, false);
                UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.CurrentTheme.Accent) + "[2]" + UiCore.Normal() + UiCore.Fg(UiCore.TEXT_PRIMARY) + " Создать точку восстановления Windows", UiCore.TEXT_PRIMARY, false);
                if (canRepairAcl)
                {
                    UiCore.WriteLine("    " + UiCore.Bold() + UiCore.Fg(UiCore.SEM_WARN) + "[3]" + UiCore.Normal() + UiCore.Fg(UiCore.SEM_WARN) + " Починить права доступа (ACL) папки бэкапа", UiCore.SEM_WARN, false);
                }
                UiCore.WriteLine("    [0] Назад в меню", UiCore.TEXT_SECONDARY, false);

                List<AdviceItem> tips = new List<AdviceItem>();
                if (!secOk)
                {
                    string aclMsg = "Папка или файл бэкапа не прошли проверку безопасности: " + secErr + ".";
                    if (canRepairAcl) aclMsg += " Владелец — Администратор/SYSTEM, нажми [3] для безопасной починки прав ACL.";
                    tips.Add(MakeTip("ОШИБКА ДОСТУПА", ConsoleColor.Red, aclMsg));
                }
                else if (hasValid)
                {
                    tips.Add(MakeTip("ОТКАТ", ConsoleColor.Green, "Защищённая резервная копия найдена (" + BackupPath + "). Нажми [1], чтобы вернуть всё как было."));
                }
                else if (File.Exists(BackupPath))
                {
                    tips.Add(MakeTip("ПОВРЕЖДЕНИЕ", ConsoleColor.Red, "Файл бэкапа повреждён (" + valErr + "). Откат заблокирован для защиты системы."));
                }
                else
                {
                    tips.Add(MakeTip("ОТКАТ", ConsoleColor.Yellow, "Резервная копия ещё не создана \u2014 она появится автоматически при первом применении настроек в [1], [6], [7], [8] или [9]."));
                }
                tips.Add(MakeTip("ТОЧКА WINDOWS", Accent, "Нажми [2] перед установкой драйверов или обновлений, чтобы сохранить резервную точку ОС."));
                DrawAdviceBox("СОВЕТ", tips);

                if (statusMsg.Length > 0)
                {
                    UiCore.WriteLine("  " + statusMsg, statusCol, false);
                }

                string rangeText = canRepairAcl ? "[0-3]" : "[0-2]";
                UiCore.WritePrompt("Выбор " + rangeText + " | Esc \u2014 назад");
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
                if (ch == "1")
                {
                    if (!secOk)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  " + UiCore.TruncatePlain("Откат заблокирован проверкой безопасности: " + secErr, 78), UiCore.SEM_ERR, true);
                        Pause();
                    }
                    else if (!hasValid)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  " + UiCore.TruncatePlain("Файл резервной копии не найден или повреждён" + (valErr.Length > 0 ? (" (" + valErr + ").") : "."), 78), UiCore.SEM_WARN, false);
                        Pause();
                    }
                    else
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  [!] Будут восстановлены исходные параметры реестра, питания и MSI из бэкапа.", UiCore.SEM_WARN, true);
                        if (!UiCore.PromptConfirm("Выполнить полный откат настроек оптимизатора?", false, true))
                        {
                            statusMsg = "Отменено. Ничего не изменено.";
                            statusCol = UiCore.TEXT_SECONDARY;
                            continue;
                        }

                        int restored, skipped, errors, msiMissing;
                        SessionLog.Info("BACKUP", "Запуск полного отката настроек из бэкапа");
                        RestoreBackup(out restored, out skipped, out errors, out msiMissing);
                        UiCore.WriteEmptyLine();
                        if (restored > 0 && errors == 0)
                        {
                            UiCore.WriteLine("  Откат завершён. Перезагрузи ПК для применения изменений.", UiCore.SEM_OK, true);
                        }
                        else if (restored == 0 && errors == 0 && skipped > 0)
                        {
                            UiCore.WriteLine("  Все параметры уже совпадают с бэкапом (изменений не потребовалось).", UiCore.SEM_OK, true);
                        }
                        else if (restored > 0)
                        {
                            UiCore.WriteLine("  Откат завершён частично (есть ошибки). Перезагрузи систему.", UiCore.SEM_WARN, true);
                        }
                        else
                        {
                            UiCore.WriteLine("  Не удалось восстановить параметры.", UiCore.SEM_ERR, true);
                        }
                        UiCore.WriteOperationSummary("Итог отката", restored, skipped, errors);
                        if (msiMissing > 0)
                        {
                            UiCore.WriteLine("  Пропущено PCI-устройств из бэкапа MSI (нет в системе): " + msiMissing + ".", UiCore.TEXT_SECONDARY, false);
                        }
                        string logRestore = string.Format(
                            "Откат завершён: успешно={0}, пропущено={1}, ошибок={2}, msiMissing={3}",
                            restored, skipped, errors, msiMissing);
                        if (errors > 0) SessionLog.Warn("BACKUP", logRestore);
                        else SessionLog.Info("BACKUP", logRestore);
                        Pause();
                    }
                }
                else if (ch == "2")
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Включаю Защиту системы (если выключена) и создаю точку восстановления для " + SystemDriveRoot + "...", UiCore.TEXT_PRIMARY, false);
                    UiCore.WriteLine("  Это может занять 10-30 секунд...", UiCore.TEXT_SECONDARY, false);

                    string safeDrive = SystemDriveRoot.Replace("'", "");
                    string psArgs = "-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; $w=$null; " +
                        "Enable-ComputerRestore -Drive '" + safeDrive + "'; " +
                        "Checkpoint-Computer -Description 'DERRTY Optimizer Backup' -RestorePointType 'MODIFY_SETTINGS' -WarningVariable w; " +
                        "if ($w -and $w.Count -gt 0) { Write-Output ('WARN:' + ($w -join ' ')); exit 2 }; " +
                        "Write-Output 'RP_OK'\"";

                    int rpCode;
                    string rpErr;
                    SessionLog.Info("BACKUP", "Создание точки восстановления Windows для " + SystemDriveRoot);
                    string rpOut = RunCmdFull(ExePowerShell, psArgs, 120000, out rpCode, out rpErr).Trim();

                    if (rpCode == 0 && rpOut.IndexOf("RP_OK", StringComparison.Ordinal) >= 0)
                    {
                        SessionLog.Info("BACKUP", "Точка восстановления Windows успешно создана");
                        UiCore.WriteLine("  Точка восстановления Windows создана.", UiCore.SEM_OK, true);
                    }
                    else if (rpCode == 2)
                    {
                        string warnText = rpOut;
                        int wi = warnText.IndexOf("WARN:", StringComparison.Ordinal);
                        if (wi >= 0) warnText = warnText.Substring(wi + 5).Trim();
                        SessionLog.Warn("BACKUP", "Точка восстановления не создана (лимит 24 ч.): " + warnText);
                        UiCore.WriteLine("  Точка восстановления не создана (ограничение Windows: не чаще 1 раза в 24 ч.):", UiCore.SEM_WARN, true);
                        if (warnText.Length > 0) UiCore.WriteLine("  " + UiCore.TruncatePlain(warnText.Replace("\r", " ").Replace("\n", " "), 78), UiCore.SEM_WARN, false);
                    }
                    else
                    {
                        string detail = !string.IsNullOrEmpty(rpErr.Trim()) ? rpErr.Trim() : rpOut;
                        SessionLog.Error("BACKUP", "Ошибка создания точки восстановления (код " + rpCode + "): " + detail);
                        UiCore.WriteLine("  Не удалось создать точку восстановления (код " + rpCode + ").", UiCore.SEM_ERR, true);
                        if (detail.Length > 0) UiCore.WriteLine("  " + UiCore.TruncatePlain(detail.Replace("\r", " ").Replace("\n", " "), 78), UiCore.SEM_ERR, false);
                    }
                    Pause();
                }
                else if (ch == "3" && canRepairAcl)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  [!] Права ACL папки и файлов бэкапа будут сброшены на Administrators/SYSTEM.", UiCore.SEM_WARN, true);
                    if (!UiCore.PromptConfirm("Починить права доступа (ACL) папки бэкапа сейчас?", false, true))
                    {
                        statusMsg = "Отменено. Ничего не изменено.";
                        statusCol = UiCore.TEXT_SECONDARY;
                        continue;
                    }

                    string repErr;
                    UiCore.WriteEmptyLine();
                    if (TryRepairBackupAcl(out repErr))
                    {
                        SessionLog.Info("BACKUP", "Права доступа (ACL) папки и файла бэкапа исправлены");
                        UiCore.WriteLine("  Права доступа (ACL) папки и файла бэкапа исправлены.", UiCore.SEM_OK, true);
                    }
                    else
                    {
                        SessionLog.Error("BACKUP", "Не удалось починить права доступа (ACL) бэкапа: " + repErr);
                        UiCore.WriteLine("  " + UiCore.TruncatePlain("Не удалось починить права доступа: " + repErr, 78), UiCore.SEM_ERR, true);
                    }
                    Pause();
                }
                else
                {
                    statusMsg = "Неверный ввод. Доступно " + rangeText + " (Esc \u2014 назад).";
                    statusCol = UiCore.SEM_ERR;
                }
            }
        }

        internal static bool IsPrivilegedSid(IdentityReference idRef)
        {
            SecurityIdentifier sid = idRef as SecurityIdentifier;
            if (sid == null) return false;
            return sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) ||
                   sid.IsWellKnown(WellKnownSidType.LocalSystemSid);
        }

        internal static bool HasNonAdminWriteRules(FileSystemSecurity fsSec)
        {
            const uint DANGEROUS_RIGHTS =
                (uint)(FileSystemRights.WriteData |
                       FileSystemRights.AppendData |
                       FileSystemRights.WriteExtendedAttributes |
                       FileSystemRights.DeleteSubdirectoriesAndFiles |
                       FileSystemRights.WriteAttributes |
                       FileSystemRights.Delete |
                       FileSystemRights.ChangePermissions |
                       FileSystemRights.TakeOwnership) |
                0x10000000u | // GENERIC_ALL
                0x40000000u;  // GENERIC_WRITE

            AuthorizationRuleCollection rules = fsSec.GetAccessRules(true, true, typeof(SecurityIdentifier));
            foreach (AuthorizationRule r in rules)
            {
                FileSystemAccessRule far = r as FileSystemAccessRule;
                if (far == null) continue;
                if (far.AccessControlType != AccessControlType.Allow) continue;
                if ((far.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
                if (IsPrivilegedSid(far.IdentityReference)) continue;
                if ((((uint)far.FileSystemRights) & DANGEROUS_RIGHTS) != 0)
                    return true;
            }
            return false;
        }

        internal static DirectorySecurity BuildAdminOnlyDirectorySecurity()
        {
            SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            DirectorySecurity ds = new DirectorySecurity();
            ds.SetOwner(admins);
            ds.SetAccessRuleProtection(true, false);
            ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            return ds;
        }

        internal static FileSecurity BuildAdminOnlyFileSecurity()
        {
            SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            FileSecurity fs = new FileSecurity();
            fs.SetOwner(admins);
            fs.SetAccessRuleProtection(true, false);
            fs.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
            fs.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
            return fs;
        }

        static bool ValidateExistingBackupSecurity(out string error)
        {
            error = "";
            try
            {
                if (Directory.Exists(BackupDir))
                {
                    if (HasReparsePointInPath(BackupDir))
                    {
                        error = "обнаружен ReparsePoint в пути бэкапа";
                        return false;
                    }
                    DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                    if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец папки бэкапа не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(ds))
                    {
                        error = "папка бэкапа доступна на запись обычным пользователям";
                        return false;
                    }
                }

                if (Directory.Exists(BackupPath))
                {
                    error = "путь файла бэкапа занят папкой";
                    return false;
                }

                if (File.Exists(BackupPath))
                {
                    if ((File.GetAttributes(BackupPath) & FileAttributes.ReparsePoint) != 0)
                    {
                        error = "файл бэкапа является ссылкой (ReparsePoint)";
                        return false;
                    }
                    FileSecurity fs = File.GetAccessControl(BackupPath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец файла бэкапа не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(fs))
                    {
                        error = "файл бэкапа доступен на запись обычным пользователям";
                        return false;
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

        static bool CanRepairBackupAcl()
        {
            try
            {
                if (!Directory.Exists(BackupDir)) return false;
                if (HasReparsePointInPath(BackupDir)) return false;
                DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier)))) return false;

                if (Directory.Exists(BackupPath)) return false;

                if (File.Exists(BackupPath))
                {
                    if ((File.GetAttributes(BackupPath) & FileAttributes.ReparsePoint) != 0) return false;
                    FileSecurity fs = File.GetAccessControl(BackupPath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier)))) return false;
                }
                return true;
            }
            catch { return false; }
        }

        static bool TryRepairBackupAcl(out string error)
        {
            error = "";
            try
            {
                if (!CanRepairBackupAcl())
                {
                    error = "починка возможна только при владельце Administrators/SYSTEM и без ReparsePoint";
                    return false;
                }

                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);

                DirectorySecurity ds = new DirectorySecurity();
                ds.SetOwner(admins);
                ds.SetAccessRuleProtection(true, false);
                ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(BackupDir, ds);

                if (File.Exists(BackupPath))
                {
                    FileSecurity fs = new FileSecurity();
                    fs.SetOwner(admins);
                    fs.SetAccessRuleProtection(true, false);
                    fs.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                    fs.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                    File.SetAccessControl(BackupPath, fs);
                }

                if (File.Exists(GamesListPath))
                {
                    if ((File.GetAttributes(GamesListPath) & FileAttributes.ReparsePoint) == 0)
                    {
                        FileSecurity gfsExisting = File.GetAccessControl(GamesListPath);
                        if (IsPrivilegedSid(gfsExisting.GetOwner(typeof(SecurityIdentifier))))
                        {
                            FileSecurity gfs = new FileSecurity();
                            gfs.SetOwner(admins);
                            gfs.SetAccessRuleProtection(true, false);
                            gfs.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                            gfs.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                            File.SetAccessControl(GamesListPath, gfs);
                        }
                    }
                }

                return ValidateExistingBackupSecurity(out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool ValidateProtectedFileSecurity(string filePath, string fileLabel, out string error)
        {
            error = "";
            try
            {
                if (Directory.Exists(BackupDir))
                {
                    if (HasReparsePointInPath(BackupDir))
                    {
                        error = "обнаружен ReparsePoint в пути " + fileLabel;
                        return false;
                    }
                    DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                    if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец папки ProgramData\\DerrtyOptimizer не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(ds))
                    {
                        error = "папка ProgramData\\DerrtyOptimizer доступна на запись обычным пользователям";
                        return false;
                    }
                }

                if (Directory.Exists(filePath))
                {
                    error = "путь файла " + fileLabel + " занят папкой";
                    return false;
                }

                if (File.Exists(filePath))
                {
                    if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0)
                    {
                        error = "файл " + fileLabel + " является ссылкой (ReparsePoint)";
                        return false;
                    }
                    FileSecurity fs = File.GetAccessControl(filePath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец файла " + fileLabel + " не Administrators/SYSTEM";
                        return false;
                    }
                    if (HasNonAdminWriteRules(fs))
                    {
                        error = "файл " + fileLabel + " доступен на запись обычным пользователям";
                        return false;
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

        static bool CanRepairProtectedFileAcl(string filePath)
        {
            try
            {
                if (!Directory.Exists(BackupDir)) return false;
                if (HasReparsePointInPath(BackupDir)) return false;
                DirectorySecurity ds = Directory.GetAccessControl(BackupDir);
                if (!IsPrivilegedSid(ds.GetOwner(typeof(SecurityIdentifier)))) return false;

                if (Directory.Exists(filePath)) return false;

                if (File.Exists(filePath))
                {
                    if ((File.GetAttributes(filePath) & FileAttributes.ReparsePoint) != 0) return false;
                    FileSecurity fs = File.GetAccessControl(filePath);
                    if (!IsPrivilegedSid(fs.GetOwner(typeof(SecurityIdentifier)))) return false;
                }
                return true;
            }
            catch { return false; }
        }

        static bool TryRepairProtectedFileAcl(string filePath, string fileLabel, out string error)
        {
            error = "";
            try
            {
                if (!CanRepairProtectedFileAcl(filePath))
                {
                    error = "починка возможна только при владельце Administrators/SYSTEM и без ReparsePoint";
                    return false;
                }

                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);

                DirectorySecurity ds = new DirectorySecurity();
                ds.SetOwner(admins);
                ds.SetAccessRuleProtection(true, false);
                ds.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                ds.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(BackupDir, ds);

                if (File.Exists(filePath))
                {
                    FileSecurity fs = new FileSecurity();
                    fs.SetOwner(admins);
                    fs.SetAccessRuleProtection(true, false);
                    fs.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                    fs.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                    File.SetAccessControl(filePath, fs);
                }

                return ValidateProtectedFileSecurity(filePath, fileLabel, out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool EnsureProtectedStorageReadyWithPrompt(string filePath, string fileLabel, out string error)
        {
            error = "";
            try
            {
                bool createdBaseDir = false;
                DirectorySecurity createdDirSec = null;
                if (!Directory.Exists(BackupDir))
                {
                    string parentDir = Path.GetDirectoryName(BackupDir);
                    if (string.IsNullOrEmpty(parentDir) || HasReparsePointInPath(parentDir))
                    {
                        error = "обнаружен ReparsePoint в ProgramData";
                        return false;
                    }
                    createdDirSec = BuildAdminOnlyDirectorySecurity();
                    Directory.CreateDirectory(BackupDir, createdDirSec);
                    createdBaseDir = true;
                }

                if (createdBaseDir)
                {
                    if (HasReparsePointInPath(BackupDir))
                    {
                        error = "обнаружен ReparsePoint в пути " + fileLabel;
                        return false;
                    }
                    DirectorySecurity checkDs = Directory.GetAccessControl(BackupDir);
                    if (!IsPrivilegedSid(checkDs.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец папки ProgramData\\DerrtyOptimizer не Administrators/SYSTEM";
                        return false;
                    }
                    Directory.SetAccessControl(BackupDir, createdDirSec);
                }

                if (ValidateProtectedFileSecurity(filePath, fileLabel, out error))
                {
                    return true;
                }

                if (CanRepairProtectedFileAcl(filePath))
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  [!] " + error + ".", UiCore.SEM_WARN, true);
                    UiCore.WriteLine("      Владелец \u2014 Администратор/SYSTEM, права ACL можно безопасно исправить.", UiCore.SEM_WARN, false);
                    if (UiCore.PromptConfirm("Починить права доступа (ACL) папки/файла " + fileLabel + " сейчас?", false, true))
                    {
                        string repErr;
                        if (TryRepairProtectedFileAcl(filePath, fileLabel, out repErr))
                        {
                            SessionLog.Info("BACKUP", "Исправлены права доступа (ACL) для " + fileLabel);
                            UiCore.WriteLine("  Права доступа (ACL) исправлены.", UiCore.SEM_OK, true);
                            error = "";
                            return true;
                        }
                        SessionLog.Error("BACKUP", "Не удалось починить ACL для " + fileLabel + ": " + repErr);
                        error = repErr;
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool WriteProtectedFileAtomic(string filePath, List<string> lines, out string error)
        {
            error = "";
            string tmpPath = null;
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                tmpPath = Path.Combine(BackupDir, "tmp_" + Path.GetRandomFileName() + ".dat");
                using (FileStream fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    for (int i = 0; i < lines.Count; i++) sw.WriteLine(lines[i]);
                    sw.Flush();
                    fs.Flush(true);
                }

                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                FileSecurity fsec = new FileSecurity();
                fsec.SetOwner(admins);
                fsec.SetAccessRuleProtection(true, false);
                fsec.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                fsec.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                File.SetAccessControl(tmpPath, fsec);

                if (File.Exists(filePath))
                {
                    File.Replace(tmpPath, filePath, null, true);
                }
                else
                {
                    File.Move(tmpPath, filePath);
                }
                tmpPath = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
                CriticalWorkRunning = prevCritical;
            }
        }

        static bool EnsureBackupDirReady(out string error)
        {
            error = "";
            try
            {
                bool createdBaseDir = false;
                DirectorySecurity createdDirSec = null;
                if (!Directory.Exists(BackupDir))
                {
                    string parentDir = Path.GetDirectoryName(BackupDir);
                    if (string.IsNullOrEmpty(parentDir) || HasReparsePointInPath(parentDir))
                    {
                        error = "обнаружен ReparsePoint в ProgramData";
                        return false;
                    }
                    createdDirSec = BuildAdminOnlyDirectorySecurity();
                    Directory.CreateDirectory(BackupDir, createdDirSec);
                    createdBaseDir = true;
                }

                if (createdBaseDir)
                {
                    if (HasReparsePointInPath(BackupDir))
                    {
                        error = "обнаружен ReparsePoint в пути бэкапа";
                        return false;
                    }
                    DirectorySecurity checkDs = Directory.GetAccessControl(BackupDir);
                    if (!IsPrivilegedSid(checkDs.GetOwner(typeof(SecurityIdentifier))))
                    {
                        error = "владелец папки бэкапа не Administrators/SYSTEM";
                        return false;
                    }
                    Directory.SetAccessControl(BackupDir, createdDirSec);
                }
                return ValidateExistingBackupSecurity(out error);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static string ComputeBackupSha256(List<string> dataLines)
        {
            StringBuilder payload = new StringBuilder();
            for (int i = 0; i < dataLines.Count; i++)
            {
                payload.Append(dataLines[i]);
                payload.Append('\n');
            }
            byte[] bytes = Encoding.UTF8.GetBytes(payload.ToString());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    hex.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        static bool RequiresSha256ForMetaVersion(string metaVersion)
        {
            if (string.IsNullOrEmpty(metaVersion)) return true;
            string s = metaVersion.Trim();
            if (!s.StartsWith("VERSION=", StringComparison.OrdinalIgnoreCase)) return true;

            string verPart = s.Substring(8).Trim();
            if (verPart.EndsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                verPart = verPart.Substring(0, verPart.Length - 1).Trim();
            }

            string[] segs = verPart.Split('.');
            if (segs.Length < 2 || segs.Length > 4) return true;

            int major, minor;
            if (!int.TryParse(segs[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major) ||
                !int.TryParse(segs[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor))
            {
                return true;
            }
            if (major < 0 || minor < 0) return true;

            // Без SHA-256 допускаются только исторические бэкапы старее 0.7v (0.1v–0.6v).
            // Для 0.7v, 0.8v, 0.9v, 1.0v, 1.1v, 1.2v и всех будущих версий SHA-256 обязателен.
            if (major == 0 && minor >= 1 && minor <= 6) return false;
            return true;
        }

        static bool IsValidBackupPowerValueToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            if (token == "SKIP" || token == "ABSENT") return true;
            if (token.Length < 1 || token.Length > 8) return false;
            uint parsed;
            return uint.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out parsed);
        }

        static bool IsValidBackupBase64(string payload)
        {
            if (payload == null) return false;
            try
            {
                Convert.FromBase64String(payload);
                return true;
            }
            catch
            {
                return false;
            }
        }

        static bool IsValidBackupDataRecord(string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            string[] parts = line.Split('|');
            if (parts[0] == "PWR")
            {
                if (parts.Length == 5)
                {
                    Guid g0, g1, g2;
                    return Guid.TryParse(parts[1], out g0) &&
                           Guid.TryParse(parts[2], out g1) &&
                           Guid.TryParse(parts[3], out g2) &&
                           IsValidBackupPowerValueToken(parts[4]);
                }
                if (parts.Length == 4)
                {
                    Guid g1, g2;
                    return Guid.TryParse(parts[1], out g1) &&
                           Guid.TryParse(parts[2], out g2) &&
                           IsValidBackupPowerValueToken(parts[3]);
                }
                return false;
            }
            if (parts[0] == "REG")
            {
                if (parts.Length != 6) return false;
                if (!IsValidBackupRegHiveTag(parts[1])) return false;
                if (string.IsNullOrEmpty(parts[2]) || string.IsNullOrEmpty(parts[3])) return false;
                string kind = parts[4];
                string val = parts[5];
                if (kind == "ABSENT" || kind == "SKIP")
                {
                    return val.Length == 0;
                }
                if (kind == "DWord")
                {
                    int iv;
                    return int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv);
                }
                if (kind == "QWord")
                {
                    long lv;
                    return long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv);
                }
                if (kind == "StringB64" || kind == "ExpandStringB64" || kind == "BinaryB64")
                {
                    return IsValidBackupBase64(val);
                }
                return false;
            }
            if (parts[0] == "MSI")
            {
                if ((parts.Length != 4 && parts.Length != 6) || !IsValidMsiInstanceId(parts[1]))
                    return false;
                if (parts[2] != "ABSENT" && parts[2] != "0" && parts[2] != "1")
                    return false;
                if (parts[3] != "ABSENT")
                {
                    int prio;
                    if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out prio) || prio < 0 || prio > 3)
                        return false;
                }
                if (parts.Length == 6)
                {
                    if (parts[4] != "ABSENT")
                    {
                        int pol;
                        if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out pol) || pol < 0)
                            return false;
                    }
                    if (parts[5] != "ABSENT")
                    {
                        ulong mask;
                        if (parts[5].Length < 1 || parts[5].Length > 16 ||
                            !ulong.TryParse(parts[5], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out mask))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
            return false;
        }

        static bool ValidateBackupFile(out string[] lines, out bool hasSha256, out string error)
        {
            return ValidateBackupFileAtPath(BackupPath, out lines, out hasSha256, out error);
        }

        static bool ValidateBackupFileAtPath(string filePath, out string[] lines, out bool hasSha256, out string error)
        {
            lines = null;
            hasSha256 = false;
            error = "";
            try
            {
                if (string.IsNullOrEmpty(filePath) || Directory.Exists(filePath) || !File.Exists(filePath))
                {
                    error = "файл бэкапа не найден";
                    return false;
                }

                lines = File.ReadAllLines(filePath, Encoding.UTF8);
                int entries = 0;
                int expectedCount = -1;
                bool hasMeta = false;
                bool hasScheme = false;
                bool hasEnd = false;
                bool hasCount = false;
                string metaVersion = "";
                string expectedSha = "";
                List<string> hashLines = new List<string>();

                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    if (l.Length == 0) continue;

                    if (hasEnd)
                    {
                        error = "обнаружены данные после маркера END в файле бэкапа";
                        return false;
                    }

                    if (l.StartsWith("META|", StringComparison.Ordinal))
                    {
                        if (hasMeta || hasScheme || entries > 0)
                        {
                            error = "дублирующийся или смещённый заголовок META в файле бэкапа";
                            return false;
                        }
                        metaVersion = l.Substring(5).Trim();
                        if (!metaVersion.StartsWith("VERSION=", StringComparison.OrdinalIgnoreCase) ||
                            metaVersion.Substring(8).Trim().Length == 0)
                        {
                            error = "некорректный заголовок META в файле бэкапа";
                            return false;
                        }
                        hasMeta = true;
                    }
                    else if (l.StartsWith("SCHEME|", StringComparison.Ordinal))
                    {
                        if (!hasMeta || hasScheme)
                        {
                            error = "нарушена структура заголовка SCHEME в файле бэкапа";
                            return false;
                        }
                        Guid schemeGuid;
                        if (!Guid.TryParse(l.Substring(7).Trim(), out schemeGuid))
                        {
                            error = "повреждённый GUID схемы питания в файле бэкапа";
                            return false;
                        }
                        hasScheme = true;
                        hashLines.Add(l);
                    }
                    else if (l.StartsWith("REG|", StringComparison.Ordinal) ||
                             l.StartsWith("PWR|", StringComparison.Ordinal) ||
                             l.StartsWith("MSI|", StringComparison.Ordinal))
                    {
                        if (!hasMeta || !IsValidBackupDataRecord(l))
                        {
                            error = "повреждённая запись в файле бэкапа";
                            return false;
                        }
                        entries++;
                        hashLines.Add(l);
                    }
                    else if (l.StartsWith("END|", StringComparison.Ordinal))
                    {
                        if (!hasMeta)
                        {
                            error = "отсутствует заголовок META в файле бэкапа";
                            return false;
                        }
                        hasEnd = true;
                        string[] endParts = l.Split('|');
                        if (endParts.Length < 2)
                        {
                            error = "нарушена структура маркера END в файле бэкапа";
                            return false;
                        }
                        for (int k = 1; k < endParts.Length; k++)
                        {
                            if (endParts[k].StartsWith("COUNT=", StringComparison.Ordinal))
                            {
                                if (hasCount ||
                                    !int.TryParse(endParts[k].Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out expectedCount))
                                {
                                    error = "некорректный счётчик COUNT в файле бэкапа";
                                    return false;
                                }
                                hasCount = true;
                            }
                            else if (endParts[k].StartsWith("SHA256=", StringComparison.Ordinal))
                            {
                                if (hasSha256)
                                {
                                    error = "дублирующееся поле SHA256 в файле бэкапа";
                                    return false;
                                }
                                expectedSha = endParts[k].Substring(7).Trim();
                                if (expectedSha.Length != 64)
                                {
                                    error = "некорректная контрольная сумма SHA-256";
                                    return false;
                                }
                                hasSha256 = true;
                            }
                            else
                            {
                                error = "неизвестное поле в маркере END файла бэкапа";
                                return false;
                            }
                        }
                    }
                    else
                    {
                        error = "неизвестная строка в файле бэкапа";
                        return false;
                    }
                }

                if (!hasMeta || !hasEnd || !hasCount || expectedCount <= 0 || entries != expectedCount)
                {
                    error = "нарушена структура или счётчик записей";
                    return false;
                }

                if (hasSha256)
                {
                    string actualSha = ComputeBackupSha256(hashLines);
                    if (!actualSha.Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
                    {
                        error = "контрольная сумма SHA-256 не совпадает";
                        return false;
                    }
                }
                else if (RequiresSha256ForMetaVersion(metaVersion))
                {
                    error = "отсутствует контрольная сумма SHA-256";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static bool HasValidBackup(out string error)
        {
            string[] lines;
            bool hasSha;
            return ValidateBackupFile(out lines, out hasSha, out error);
        }

        static bool EnsureBackupWithAclPrompt(out string error)
        {
            return EnsureBackupWithAclPromptEx(null, null, out error);
        }

        static bool EnsureBackupWithAclPromptEx(string pendingMsiLine, out string error)
        {
            return EnsureBackupWithAclPromptEx(pendingMsiLine, null, out error);
        }

        static bool EnsureBackupWithAclPromptEx(string pendingMsiLine, List<string> pendingRegLines, out string error)
        {
            if (EnsureBackupExistsEx(pendingMsiLine, pendingRegLines, out error)) return true;

            string secErr;
            if (!ValidateExistingBackupSecurity(out secErr) && CanRepairBackupAcl())
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  [!] " + secErr + ".", UiCore.SEM_WARN, true);
                UiCore.WriteLine("      Владелец \u2014 Администратор/SYSTEM, права ACL можно безопасно исправить.", UiCore.SEM_WARN, false);
                if (UiCore.PromptConfirm("Починить права доступа (ACL) папки бэкапа сейчас?", false, true))
                {
                    string repErr;
                    if (TryRepairBackupAcl(out repErr))
                    {
                        SessionLog.Info("BACKUP", "Исправлены права доступа (ACL) папки и файла бэкапа");
                        UiCore.WriteLine("  Права доступа (ACL) исправлены.", UiCore.SEM_OK, true);
                        return EnsureBackupExistsEx(pendingMsiLine, pendingRegLines, out error);
                    }
                    SessionLog.Error("BACKUP", "Не удалось починить ACL бэкапа: " + repErr);
                    error = repErr;
                }
            }
            return false;
        }

        static bool EnsureBackupExistsEx(string pendingMsiLine, List<string> pendingRegLines, out string error)
        {
            if (!EnsureBackupDirReady(out error)) return false;

            if (File.Exists(BackupPath))
            {
                string[] existingLines;
                bool hasSha256;
                if (!ValidateBackupFile(out existingLines, out hasSha256, out error))
                {
                    return false;
                }
                return SaveOrMergeBackup(existingLines, hasSha256, pendingMsiLine, pendingRegLines, out error);
            }

            return SaveOrMergeBackup(null, false, pendingMsiLine, pendingRegLines, out error);
        }

        static bool HasInvalidBackupFieldChars(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '|' || c == '\r' || c == '\n' || c == '\0') return true;
            }
            return false;
        }

        static string GetCurrentUserSidString()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    if (id != null && id.User != null && !string.IsNullOrEmpty(id.User.Value))
                    {
                        return id.User.Value;
                    }
                }
            }
            catch { }
            return "";
        }

        static string GetRegHiveTag(RegistryHive hive)
        {
            if (hive == RegistryHive.LocalMachine) return "HKLM";
            string curSid = GetCurrentUserSidString();
            return (curSid.Length > 0) ? ("HKCU:" + curSid) : "HKCU";
        }

        static bool IsValidBackupRegHiveTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            if (tag == "HKLM" || tag == "HKCU") return true;
            if (tag.StartsWith("HKCU:", StringComparison.Ordinal))
            {
                string sid = tag.Substring(5);
                return sid.Length > 0 && !HasInvalidBackupFieldChars(sid);
            }
            return false;
        }

        static bool EnsureDynamicRegBackup(RegistryHive hive, string subKey, string valName, out string error)
        {
            List<RegSpec> single = new List<RegSpec>(1);
            single.Add(new RegSpec(hive, subKey, valName));
            return EnsureDynamicRegBackups(single, out error);
        }

        static bool EnsureDynamicRegBackups(List<RegSpec> specs, out string error)
        {
            error = "";
            if (specs == null || specs.Count == 0) return true;

            List<string> pendingRegLines = new List<string>(specs.Count);
            HashSet<string> dedup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < specs.Count; i++)
            {
                RegSpec rs = specs[i];
                if (rs == null) continue;
                if (rs.Hive != RegistryHive.LocalMachine && rs.Hive != RegistryHive.CurrentUser)
                {
                    error = "неподдерживаемый корень реестра";
                    return false;
                }
                if (HasInvalidBackupFieldChars(rs.SubKey) || HasInvalidBackupFieldChars(rs.ValueName))
                {
                    error = "недопустимые символы в пути/имени параметра реестра";
                    return false;
                }
                if (!IsAllowedRegSpec(rs.Hive, rs.SubKey, rs.ValueName))
                {
                    error = "параметр реестра не входит в белый список бэкапа (" + rs.ValueName + ")";
                    return false;
                }

                string hiveTag = GetRegHiveTag(rs.Hive);
                string key = hiveTag + "|" + rs.SubKey + "|" + rs.ValueName;
                if (!dedup.Add(key)) continue;

                string kindStr, valStr;
                RegReadStatus st = TryReadRegTyped(rs.Hive, rs.SubKey, rs.ValueName, out kindStr, out valStr);
                if (st == RegReadStatus.Found)
                {
                    pendingRegLines.Add(string.Format("REG|{0}|{1}|{2}|{3}|{4}", hiveTag, rs.SubKey, rs.ValueName, kindStr, valStr));
                }
                else if (st == RegReadStatus.NotFound)
                {
                    pendingRegLines.Add(string.Format("REG|{0}|{1}|{2}|ABSENT|", hiveTag, rs.SubKey, rs.ValueName));
                }
                else if (st == RegReadStatus.Unsupported)
                {
                    error = "нестандартный тип исходного значения реестра (" + rs.ValueName + ")";
                    return false;
                }
                else
                {
                    error = "не удалось прочитать исходное значение реестра (" + rs.ValueName + ")";
                    return false;
                }
            }

            if (pendingRegLines.Count == 0) return true;
            return EnsureBackupWithAclPromptEx(null, pendingRegLines, out error);
        }

        static bool TryGetBackedUpRegEntry(RegistryHive hive, string subKey, string valName, out string kindStr, out string valData)
        {
            kindStr = "";
            valData = "";
            if (hive != RegistryHive.LocalMachine && hive != RegistryHive.CurrentUser) return false;
            if (string.IsNullOrEmpty(subKey) || string.IsNullOrEmpty(valName)) return false;

            string secErr;
            if (!ValidateExistingBackupSecurity(out secErr)) return false;

            string[] lines;
            bool hasSha;
            string vErr;
            if (!ValidateBackupFile(out lines, out hasSha, out vErr) || lines == null) return false;

            string hiveTag = GetRegHiveTag(hive);
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (!l.StartsWith("REG|", StringComparison.Ordinal)) continue;
                string[] parts = l.Split('|');
                if (parts.Length != 6) continue;
                bool hiveMatches = parts[1].Equals(hiveTag, StringComparison.OrdinalIgnoreCase) ||
                    (hive == RegistryHive.CurrentUser && parts[1].Equals("HKCU", StringComparison.OrdinalIgnoreCase));
                if (hiveMatches &&
                    parts[2].Equals(subKey, StringComparison.OrdinalIgnoreCase) &&
                    parts[3].Equals(valName, StringComparison.OrdinalIgnoreCase))
                {
                    kindStr = parts[4];
                    valData = parts[5];
                    return true;
                }
            }
            return false;
        }

        static bool EnsureMsiBackup(MsiDevice d, out string error)
        {
            return EnsureMsiBackup(d, false, out error);
        }

        static bool HasSixFieldMsiBackupRecord(string[] lines, string instanceId)
        {
            if (lines == null || string.IsNullOrEmpty(instanceId)) return false;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (!l.StartsWith("MSI|", StringComparison.Ordinal)) continue;
                string[] parts = l.Split('|');
                if (parts.Length == 6 && parts[1].Equals(instanceId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        static bool EnsureMsiBackup(MsiDevice d, bool forAffinity, out string error)
        {
            error = "";
            if (d == null || !IsValidMsiInstanceId(d.InstanceId))
            {
                error = "некорректный идентификатор устройства";
                return false;
            }
            if (MsiBackupDone.Contains(d.InstanceId))
            {
                string[] cachedLines;
                bool cachedSha;
                if (File.Exists(BackupPath) &&
                    ValidateExistingBackupSecurity(out error) &&
                    ValidateBackupFile(out cachedLines, out cachedSha, out error) &&
                    HasSixFieldMsiBackupRecord(cachedLines, d.InstanceId))
                {
                    return true;
                }
                MsiBackupDone.Remove(d.InstanceId);
                error = "";
            }

            RefreshMsiState(d);

            if (d.MsiReadError)
            {
                error = "не удалось прочитать исходное значение MSISupported (ошибка доступа/чтения)";
                return false;
            }
            if (d.MsiValueUnsupported)
            {
                error = "нестандартный тип или значение MSISupported";
                return false;
            }
            string msiStr;
            if (!d.HasMsiValue) msiStr = "ABSENT";
            else if (d.MsiValue == 0 || d.MsiValue == 1) msiStr = d.MsiValue.ToString(CultureInfo.InvariantCulture);
            else
            {
                error = "нестандартный тип или значение MSISupported";
                return false;
            }

            if (d.PriorityReadError)
            {
                error = "не удалось прочитать исходное значение DevicePriority (ошибка доступа/чтения)";
                return false;
            }
            if (d.PriorityUnsupported)
            {
                error = "нестандартный тип или значение DevicePriority";
                return false;
            }
            string prioStr;
            if (!d.HasPriority) prioStr = "ABSENT";
            else if (d.Priority >= 0 && d.Priority <= 3) prioStr = d.Priority.ToString(CultureInfo.InvariantCulture);
            else
            {
                error = "нестандартный тип или значение DevicePriority";
                return false;
            }

            bool affinitySupported = !d.AffinityReadError &&
                                     !d.DevicePolicyUnsupported &&
                                     !d.AffinityMaskUnsupported &&
                                     (!d.HasDevicePolicy || d.DevicePolicy >= 0);

            if (!affinitySupported)
            {
                if (forAffinity)
                {
                    error = d.AffinityReadError
                        ? "не удалось прочитать исходные значения DevicePolicy/AssignmentSetOverride (ошибка доступа/чтения)"
                        : "нестандартный тип или значение DevicePolicy/AssignmentSetOverride";
                    return false;
                }

                string legacyLine = "MSI|" + d.InstanceId + "|" + msiStr + "|" + prioStr;
                return EnsureBackupWithAclPromptEx(legacyLine, out error);
            }

            string policyStr = d.HasDevicePolicy
                ? d.DevicePolicy.ToString(CultureInfo.InvariantCulture)
                : "ABSENT";
            string maskStr = d.HasAffinityMask
                ? d.AffinityMask.ToString("X16", CultureInfo.InvariantCulture)
                : "ABSENT";

            string line = "MSI|" + d.InstanceId + "|" + msiStr + "|" + prioStr + "|" + policyStr + "|" + maskStr;
            if (!EnsureBackupWithAclPromptEx(line, out error))
            {
                return false;
            }

            MsiBackupDone.Add(d.InstanceId);
            return true;
        }

        static bool SaveOrMergeBackup(string[] existingLines, bool hadSha256, string pendingMsiLine, List<string> pendingRegLines, out string error)
        {
            error = "";
            string tmpPath = null;
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                if (!EnsureBackupDirReady(out error)) return false;

                List<string> dataLines = new List<string>();
                HashSet<string> existingPwrKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> existingRegKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, int> existingMsiLineIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, int> existingMsiFieldCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                bool modified = (existingLines == null) || !hadSha256;
                int entryCount = 0;

                Guid legacyScheme = Guid.Empty;
                bool hasLegacyScheme = false;

                if (existingLines != null)
                {
                    for (int i = 0; i < existingLines.Length; i++)
                    {
                        string l = existingLines[i].Trim();
                        if (l.StartsWith("SCHEME|"))
                        {
                            Guid g;
                            if (!Guid.TryParse(l.Substring(7).Trim(), out g))
                            {
                                error = "повреждённый GUID схемы питания в существующем бэкапе";
                                return false;
                            }
                            legacyScheme = g;
                            hasLegacyScheme = true;
                            break;
                        }
                    }

                    for (int i = 0; i < existingLines.Length; i++)
                    {
                        string l = existingLines[i].Trim();
                        if (l.Length == 0 || l.StartsWith("META|") || l.StartsWith("SCHEME|") || l.StartsWith("END|"))
                            continue;

                        if (!IsValidBackupDataRecord(l))
                        {
                            error = "повреждённая запись в существующем бэкапе";
                            return false;
                        }

                        string[] parts = l.Split('|');
                        if (parts[0] == "PWR" && parts.Length == 5)
                        {
                            Guid schG, subG, setG;
                            if (Guid.TryParse(parts[1], out schG) && Guid.TryParse(parts[2], out subG) && Guid.TryParse(parts[3], out setG))
                            {
                                string key = schG.ToString("D") + "|" + subG.ToString("D") + "|" + setG.ToString("D");
                                if (existingPwrKeys.Add(key))
                                {
                                    dataLines.Add(l);
                                    entryCount++;
                                }
                            }
                        }
                        else if (parts[0] == "PWR" && parts.Length == 4)
                        {
                            Guid subG, setG;
                            if (Guid.TryParse(parts[1], out subG) && Guid.TryParse(parts[2], out setG))
                            {
                                if (hasLegacyScheme)
                                {
                                    string key = legacyScheme.ToString("D") + "|" + subG.ToString("D") + "|" + setG.ToString("D");
                                    if (existingPwrKeys.Add(key))
                                    {
                                        dataLines.Add(string.Format("PWR|{0}|{1}|{2}|{3}",
                                            legacyScheme.ToString("D"), subG.ToString("D"), setG.ToString("D"), parts[3]));
                                        entryCount++;
                                        modified = true;
                                    }
                                }
                                else
                                {
                                    dataLines.Add(l);
                                    entryCount++;
                                }
                            }
                        }
                        else if (parts[0] == "REG" && parts.Length == 6)
                        {
                            string key = parts[1] + "|" + parts[2] + "|" + parts[3];
                            if (existingRegKeys.Add(key))
                            {
                                dataLines.Add(l);
                                entryCount++;
                            }
                        }
                        else if (parts[0] == "MSI" && (parts.Length == 4 || parts.Length == 6) && IsValidMsiInstanceId(parts[1]))
                        {
                            if (!existingMsiLineIdx.ContainsKey(parts[1]))
                            {
                                existingMsiLineIdx[parts[1]] = dataLines.Count;
                                existingMsiFieldCount[parts[1]] = parts.Length;
                                dataLines.Add(l);
                                entryCount++;
                            }
                        }
                        else
                        {
                            error = "повреждённая запись в существующем бэкапе";
                            return false;
                        }
                    }
                }

                Guid curScheme;
                bool hasCurScheme = TryGetActiveSchemeGuid(out curScheme);
                if (hasCurScheme)
                {
                    string schStr = curScheme.ToString("D");
                    for (int i = 0; i < ManagedPowerSpecs.Length; i++)
                    {
                        PowerSpec ps = ManagedPowerSpecs[i];
                        string subStr = ps.SubGuid.ToString("D");
                        string setStr = ps.SetGuid.ToString("D");
                        string key = schStr + "|" + subStr + "|" + setStr;
                        if (existingPwrKeys.Contains(key)) continue;

                        uint val;
                        if (TryReadPowerIndex(curScheme, ps.SubGuid, ps.SetGuid, true, out val))
                        {
                            dataLines.Add(string.Format("PWR|{0}|{1}|{2}|{3:X8}", schStr, subStr, setStr, val));
                        }
                        else
                        {
                            dataLines.Add(string.Format("PWR|{0}|{1}|{2}|SKIP", schStr, subStr, setStr));
                        }
                        existingPwrKeys.Add(key);
                        entryCount++;
                        modified = true;
                    }
                }

                for (int i = 0; i < ManagedRegSpecs.Length; i++)
                {
                    RegSpec rs = ManagedRegSpecs[i];
                    string hiveTag = GetRegHiveTag(rs.Hive);
                    string key = hiveTag + "|" + rs.SubKey + "|" + rs.ValueName;
                    if (existingRegKeys.Contains(key)) continue;
                    if (rs.Hive == RegistryHive.CurrentUser && existingRegKeys.Contains("HKCU|" + rs.SubKey + "|" + rs.ValueName)) continue;

                    string kindStr, valStr;
                    RegReadStatus st = TryReadRegTyped(rs.Hive, rs.SubKey, rs.ValueName, out kindStr, out valStr);
                    if (st == RegReadStatus.Found)
                    {
                        dataLines.Add(string.Format("REG|{0}|{1}|{2}|{3}|{4}", hiveTag, rs.SubKey, rs.ValueName, kindStr, valStr));
                    }
                    else if (st == RegReadStatus.NotFound)
                    {
                        dataLines.Add(string.Format("REG|{0}|{1}|{2}|ABSENT|", hiveTag, rs.SubKey, rs.ValueName));
                    }
                    else if (st == RegReadStatus.Unsupported)
                    {
                        error = "нестандартный тип исходного значения реестра (" + rs.ValueName + ")";
                        return false;
                    }
                    else
                    {
                        error = "не удалось прочитать исходное значение реестра (" + rs.ValueName + ")";
                        return false;
                    }
                    existingRegKeys.Add(key);
                    entryCount++;
                    modified = true;
                }

                if (pendingRegLines != null && pendingRegLines.Count > 0)
                {
                    for (int i = 0; i < pendingRegLines.Count; i++)
                    {
                        string regLine = pendingRegLines[i];
                        if (string.IsNullOrEmpty(regLine)) continue;
                        string[] rParts = regLine.Split('|');
                        if (rParts.Length == 6 && rParts[0] == "REG" && IsValidBackupRegHiveTag(rParts[1]))
                        {
                            string rKey = rParts[1] + "|" + rParts[2] + "|" + rParts[3];
                            if (rParts[1].StartsWith("HKCU:", StringComparison.Ordinal) &&
                                existingRegKeys.Contains("HKCU|" + rParts[2] + "|" + rParts[3]))
                            {
                                continue;
                            }
                            if (existingRegKeys.Add(rKey))
                            {
                                dataLines.Add(regLine);
                                entryCount++;
                                modified = true;
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(pendingMsiLine))
                {
                    string[] pParts = pendingMsiLine.Split('|');
                    if ((pParts.Length == 4 || pParts.Length == 6) && pParts[0] == "MSI" && IsValidMsiInstanceId(pParts[1]))
                    {
                        int existIdx;
                        if (!existingMsiLineIdx.TryGetValue(pParts[1], out existIdx))
                        {
                            existingMsiLineIdx[pParts[1]] = dataLines.Count;
                            existingMsiFieldCount[pParts[1]] = pParts.Length;
                            dataLines.Add(pendingMsiLine);
                            entryCount++;
                            modified = true;
                        }
                        else if (existingMsiFieldCount[pParts[1]] == 4 && pParts.Length == 6)
                        {
                            dataLines[existIdx] = dataLines[existIdx] + "|" + pParts[4] + "|" + pParts[5];
                            existingMsiFieldCount[pParts[1]] = 6;
                            modified = true;
                        }
                    }
                }

                if (!modified)
                {
                    return true;
                }

                string shaHex = ComputeBackupSha256(dataLines);
                List<string> outLines = new List<string>(dataLines.Count + 2);
                outLines.Add("META|VERSION=" + APP_VERSION);
                for (int i = 0; i < dataLines.Count; i++) outLines.Add(dataLines[i]);
                outLines.Add("END|COUNT=" + entryCount.ToString(CultureInfo.InvariantCulture) + "|SHA256=" + shaHex);

                tmpPath = Path.Combine(BackupDir, "tmp_" + Path.GetRandomFileName() + ".bak");
                using (FileStream fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    for (int i = 0; i < outLines.Count; i++) sw.WriteLine(outLines[i]);
                    sw.Flush();
                    fs.Flush(true);
                }

                SecurityIdentifier admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                SecurityIdentifier system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                FileSecurity fsec = new FileSecurity();
                fsec.SetOwner(admins);
                fsec.SetAccessRuleProtection(true, false);
                fsec.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
                fsec.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
                File.SetAccessControl(tmpPath, fsec);

                if (File.Exists(BackupPath))
                {
                    File.Replace(tmpPath, BackupPath, null, true);
                }
                else
                {
                    File.Move(tmpPath, BackupPath);
                }
                tmpPath = null;
                SessionLog.Info("BACKUP", "Бэкап сохранён/обновлён (записей: " + entryCount.ToString(CultureInfo.InvariantCulture) + ")");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                SessionLog.Error("BACKUP", "Ошибка сохранения бэкапа", ex);
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(tmpPath))
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                }
                CriticalWorkRunning = prevCritical;
            }
        }

        static void RestoreBackup(out int restored, out int skipped, out int errors, out int msiMissing)
        {
            restored = 0;
            skipped = 0;
            errors = 0;
            msiMissing = 0;
            Guid legacyScheme = Guid.Empty;
            bool hasLegacyScheme = false;
            bool anyPowerRestored = false;
            string[] lines;
            bool hasSha;
            string vErr;

            string secErr;
            if (!ValidateExistingBackupSecurity(out secErr))
            {
                SessionLog.Error("BACKUP", "Откат остановлен: проверка безопасности бэкапа не пройдена (" + secErr + ")");
                errors = 1;
                return;
            }

            if (!ValidateBackupFile(out lines, out hasSha, out vErr))
            {
                SessionLog.Error("BACKUP", "Откат остановлен: проверка бэкапа не пройдена (" + vErr + ")");
                errors = 1;
                return;
            }

            string curUserSid = GetCurrentUserSidString();
            bool prevCritical = CriticalWorkRunning;
            CriticalWorkRunning = true;
            try
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i].Trim();
                    if (l.StartsWith("SCHEME|"))
                    {
                        Guid g;
                        if (Guid.TryParse(l.Substring(7).Trim(), out g))
                        {
                            legacyScheme = g;
                            hasLegacyScheme = true;
                        }
                        else
                        {
                            errors++;
                        }
                        break;
                    }
                }

                if (!hasLegacyScheme)
                {
                    hasLegacyScheme = TryGetActiveSchemeGuid(out legacyScheme);
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("META|") || line.StartsWith("SCHEME|") || line.StartsWith("END|")) continue;

                    string[] parts = line.Split('|');
                    try
                    {
                        if (parts[0] == "PWR" && (parts.Length == 5 || parts.Length == 4))
                        {
                            Guid targetScheme;
                            Guid subG, setG;
                            string rawVal;

                            if (parts.Length == 5)
                            {
                                if (!Guid.TryParse(parts[1], out targetScheme) || !Guid.TryParse(parts[2], out subG) || !Guid.TryParse(parts[3], out setG))
                                {
                                    errors++;
                                    continue;
                                }
                                rawVal = parts[4];
                            }
                            else
                            {
                                if (!hasLegacyScheme || !Guid.TryParse(parts[1], out subG) || !Guid.TryParse(parts[2], out setG))
                                {
                                    errors++;
                                    continue;
                                }
                                targetScheme = legacyScheme;
                                rawVal = parts[3];
                            }

                            if (!IsAllowedPowerSpec(subG, setG)) { errors++; continue; }
                            if (rawVal == "SKIP" || rawVal == "ABSENT") { skipped++; continue; }
                            if (!PowerSchemeExists(targetScheme)) { skipped++; continue; }

                            uint pVal;
                            if (uint.TryParse(rawVal, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out pVal))
                            {
                                uint curVal;
                                if (TryReadPowerIndex(targetScheme, subG, setG, true, out curVal) && curVal == pVal)
                                {
                                    skipped++;
                                }
                                else
                                {
                                    WritePowerAcOrThrow(targetScheme, subG, setG, pVal);
                                    restored++;
                                    anyPowerRestored = true;
                                }
                            }
                            else
                            {
                                errors++;
                            }
                        }
                        else if (parts[0] == "REG" && parts.Length == 6)
                        {
                            RegistryHive hive;
                            if (parts[1] == "HKLM") hive = RegistryHive.LocalMachine;
                            else if (parts[1] == "HKCU") hive = RegistryHive.CurrentUser;
                            else if (parts[1].StartsWith("HKCU:", StringComparison.Ordinal))
                            {
                                string entrySid = parts[1].Substring(5);
                                if (entrySid.Length == 0 || !entrySid.Equals(curUserSid, StringComparison.OrdinalIgnoreCase))
                                {
                                    skipped++;
                                    continue;
                                }
                                hive = RegistryHive.CurrentUser;
                            }
                            else { errors++; continue; }

                            string subKey = parts[2];
                            string valName = parts[3];
                            string kindStr = parts[4];
                            string valData = parts[5];

                            if (!IsAllowedRegSpec(hive, subKey, valName)) { errors++; continue; }
                            if (kindStr == "SKIP") { skipped++; continue; }
                            if (IsDynamicHardwareRegKey(hive, subKey) && !RegKeyExists(hive, subKey)) { skipped++; continue; }

                            if (kindStr == "ABSENT")
                            {
                                string curKind, curVal;
                                RegReadStatus curSt = TryReadRegTyped(hive, subKey, valName, out curKind, out curVal);
                                if (curSt == RegReadStatus.NotFound)
                                {
                                    skipped++;
                                }
                                else
                                {
                                    DeleteRegValue(hive, subKey, valName);
                                    restored++;
                                }
                            }
                            else if (kindStr == "DWord")
                            {
                                int iv;
                                if (int.TryParse(valData, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv))
                                {
                                    string curKind, curVal;
                                    RegReadStatus curSt = TryReadRegTyped(hive, subKey, valName, out curKind, out curVal);
                                    if (curSt == RegReadStatus.Found &&
                                        curKind == "DWord" &&
                                        curVal == iv.ToString(CultureInfo.InvariantCulture))
                                    {
                                        skipped++;
                                    }
                                    else
                                    {
                                        SetRegInt(hive, subKey, valName, iv);
                                        restored++;
                                    }
                                }
                                else errors++;
                            }
                            else if (kindStr == "QWord")
                            {
                                long lv;
                                if (long.TryParse(valData, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv))
                                {
                                    string curKind, curVal;
                                    RegReadStatus curSt = TryReadRegTyped(hive, subKey, valName, out curKind, out curVal);
                                    if (curSt == RegReadStatus.Found &&
                                        curKind == "QWord" &&
                                        curVal == lv.ToString(CultureInfo.InvariantCulture))
                                    {
                                        skipped++;
                                    }
                                    else
                                    {
                                        SetRegQWord(hive, subKey, valName, lv);
                                        restored++;
                                    }
                                }
                                else errors++;
                            }
                            else if (kindStr == "StringB64" || kindStr == "ExpandStringB64")
                            {
                                string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(valData));
                                string normB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(decoded));
                                string curKind, curVal;
                                RegReadStatus curSt = TryReadRegTyped(hive, subKey, valName, out curKind, out curVal);
                                if (curSt == RegReadStatus.Found &&
                                    curKind == kindStr &&
                                    curVal == normB64)
                                {
                                    skipped++;
                                }
                                else
                                {
                                    RegistryValueKind rk = (kindStr == "ExpandStringB64") ? RegistryValueKind.ExpandString : RegistryValueKind.String;
                                    SetRegStrKind(hive, subKey, valName, decoded, rk);
                                    restored++;
                                }
                            }
                            else if (kindStr == "BinaryB64")
                            {
                                byte[] rawBytes = Convert.FromBase64String(valData);
                                string normB64 = Convert.ToBase64String(rawBytes);
                                string curKind, curVal;
                                RegReadStatus curSt = TryReadRegTyped(hive, subKey, valName, out curKind, out curVal);
                                if (curSt == RegReadStatus.Found &&
                                    curKind == "BinaryB64" &&
                                    curVal == normB64)
                                {
                                    skipped++;
                                }
                                else
                                {
                                    using (RegistryKey root = OpenBase(hive))
                                    using (RegistryKey k = root.CreateSubKey(subKey))
                                    {
                                        if (k != null) k.SetValue(valName, rawBytes, RegistryValueKind.Binary);
                                    }
                                    restored++;
                                }
                            }
                            else
                            {
                                errors++;
                            }
                        }
                        else if (parts[0] == "MSI" && (parts.Length == 4 || parts.Length == 6))
                        {
                            if (!IsValidMsiInstanceId(parts[1]))
                            {
                                errors++;
                            }
                            else
                            {
                                bool hasAff = (parts.Length == 6);
                                string origPolicy = hasAff ? parts[4] : null;
                                string origMaskHex = hasAff ? parts[5] : null;
                                RestoreMsiEntry(parts[1], parts[2], parts[3], hasAff, origPolicy, origMaskHex, ref restored, ref skipped, ref errors, ref msiMissing);
                            }
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    catch
                    {
                        errors++;
                    }
                }

                if (anyPowerRestored)
                {
                    Guid curScheme;
                    if (TryGetActiveSchemeGuid(out curScheme))
                    {
                        if (!TryApplyActiveScheme(curScheme))
                        {
                            errors++;
                        }
                    }
                }
                NotifyThemeChanged();
            }
            finally
            {
                CriticalWorkRunning = prevCritical;
            }
        }

        static bool WriteMsiAffinityRestoreValue(string id, bool affinityKeyExists, string valName, object valData, RegistryValueKind kind)
        {
            using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
            {
                if (affinityKeyExists)
                {
                    using (RegistryKey affExisting = root.OpenSubKey(MsiAffinityKey(id), true))
                    {
                        if (affExisting != null)
                        {
                            affExisting.SetValue(valName, valData, kind);
                            return true;
                        }
                    }
                }

                using (RegistryKey dp = root.OpenSubKey(MsiDevParamsKey(id), true))
                {
                    if (dp == null) return false;
                    using (RegistryKey aff = dp.CreateSubKey(@"Interrupt Management\Affinity Policy"))
                    {
                        if (aff == null) return false;
                        aff.SetValue(valName, valData, kind);
                        return true;
                    }
                }
            }
        }

        static void RestoreMsiEntry(
            string id,
            string origMsi,
            string origPrio,
            bool hasAffinity,
            string origPolicy,
            string origMaskHex,
            ref int restored,
            ref int skipped,
            ref int errors,
            ref int msiMissing)
        {
            if (!RegKeyExists(RegistryHive.LocalMachine, MsiDevKey(id)))
            {
                msiMissing++;
                skipped++;
                return;
            }

            try
            {
                if (origMsi == "ABSENT")
                {
                    bool msiKeyExists;
                    int curMsi;
                    RegReadStatus msiSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiPropsKey(id), "MSISupported", out msiKeyExists, out curMsi);
                    if (msiSt == RegReadStatus.NotFound)
                    {
                        skipped++;
                    }
                    else
                    {
                        using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                        using (RegistryKey k = root.OpenSubKey(MsiPropsKey(id), true))
                        {
                            if (k != null)
                            {
                                k.DeleteValue("MSISupported", false);
                                restored++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                }
                else if (origMsi == "0" || origMsi == "1")
                {
                    int mv = (origMsi == "1") ? 1 : 0;
                    bool msiKeyExists;
                    int curMsi;
                    RegReadStatus msiSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiPropsKey(id), "MSISupported", out msiKeyExists, out curMsi);
                    bool alreadyMatches = (msiSt == RegReadStatus.Found && curMsi == mv);
                    bool branchMissing = (msiSt == RegReadStatus.NotFound && !msiKeyExists);
                    if (alreadyMatches || branchMissing)
                    {
                        skipped++;
                    }
                    else
                    {
                        using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                        using (RegistryKey k = root.OpenSubKey(MsiPropsKey(id), true))
                        {
                            if (k != null)
                            {
                                k.SetValue("MSISupported", mv, RegistryValueKind.DWord);
                                restored++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                }
                else
                {
                    errors++;
                }
            }
            catch
            {
                errors++;
            }

            try
            {
                if (origPrio == "ABSENT")
                {
                    bool prioKeyExists;
                    int curPrio;
                    RegReadStatus prioSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiAffinityKey(id), "DevicePriority", out prioKeyExists, out curPrio);
                    if (prioSt == RegReadStatus.NotFound)
                    {
                        skipped++;
                    }
                    else
                    {
                        using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                        using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(id), true))
                        {
                            if (k != null)
                            {
                                k.DeleteValue("DevicePriority", false);
                                restored++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                }
                else
                {
                    int pv;
                    if (int.TryParse(origPrio, NumberStyles.Integer, CultureInfo.InvariantCulture, out pv) && pv >= 0 && pv <= 3)
                    {
                        bool prioKeyExists;
                        int curPrio;
                        RegReadStatus prioSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiAffinityKey(id), "DevicePriority", out prioKeyExists, out curPrio);
                        if (prioSt == RegReadStatus.Found && curPrio == pv)
                        {
                            skipped++;
                        }
                        else if (WriteMsiAffinityRestoreValue(id, prioKeyExists, "DevicePriority", pv, RegistryValueKind.DWord))
                        {
                            restored++;
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    else
                    {
                        errors++;
                    }
                }
            }
            catch
            {
                errors++;
            }

            if (!hasAffinity) return;

            try
            {
                if (origPolicy == "ABSENT")
                {
                    bool polKeyExists;
                    int curPol;
                    RegReadStatus polSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiAffinityKey(id), "DevicePolicy", out polKeyExists, out curPol);
                    if (polSt == RegReadStatus.NotFound)
                    {
                        skipped++;
                    }
                    else
                    {
                        using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                        using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(id), true))
                        {
                            if (k != null)
                            {
                                k.DeleteValue("DevicePolicy", false);
                                restored++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                }
                else
                {
                    int pol;
                    if (int.TryParse(origPolicy, NumberStyles.Integer, CultureInfo.InvariantCulture, out pol) && pol >= 0)
                    {
                        bool polKeyExists;
                        int curPol;
                        RegReadStatus polSt = TryReadRegDWord(RegistryHive.LocalMachine, MsiAffinityKey(id), "DevicePolicy", out polKeyExists, out curPol);
                        if (polSt == RegReadStatus.Found && curPol == pol)
                        {
                            skipped++;
                        }
                        else if (WriteMsiAffinityRestoreValue(id, polKeyExists, "DevicePolicy", pol, RegistryValueKind.DWord))
                        {
                            restored++;
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    else
                    {
                        errors++;
                    }
                }
            }
            catch
            {
                errors++;
            }

            try
            {
                if (origMaskHex == "ABSENT")
                {
                    bool maskKeyExists;
                    ulong curMask;
                    RegReadStatus maskSt = TryReadRegBinaryMask(RegistryHive.LocalMachine, MsiAffinityKey(id), "AssignmentSetOverride", out maskKeyExists, out curMask);
                    if (maskSt == RegReadStatus.NotFound)
                    {
                        skipped++;
                    }
                    else
                    {
                        using (RegistryKey root = OpenBase(RegistryHive.LocalMachine))
                        using (RegistryKey k = root.OpenSubKey(MsiAffinityKey(id), true))
                        {
                            if (k != null)
                            {
                                k.DeleteValue("AssignmentSetOverride", false);
                                restored++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                    }
                }
                else
                {
                    ulong origMask;
                    if (ulong.TryParse(origMaskHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out origMask))
                    {
                        bool maskKeyExists;
                        ulong curMask;
                        RegReadStatus maskSt = TryReadRegBinaryMask(RegistryHive.LocalMachine, MsiAffinityKey(id), "AssignmentSetOverride", out maskKeyExists, out curMask);
                        if (maskSt == RegReadStatus.Found && curMask == origMask)
                        {
                            skipped++;
                        }
                        else if (WriteMsiAffinityRestoreValue(id, maskKeyExists, "AssignmentSetOverride", BitConverter.GetBytes(origMask), RegistryValueKind.Binary))
                        {
                            restored++;
                        }
                        else
                        {
                            errors++;
                        }
                    }
                    else
                    {
                        errors++;
                    }
                }
            }
            catch
            {
                errors++;
            }
        }

        static bool IsAllowedPowerSpec(Guid sub, Guid set)
        {
            for (int i = 0; i < ManagedPowerSpecs.Length; i++)
            {
                if (ManagedPowerSpecs[i].SubGuid == sub && ManagedPowerSpecs[i].SetGuid == set)
                    return true;
            }
            return false;
        }

        static bool IsValidNicClassSubKey(string subKey)
        {
            if (string.IsNullOrEmpty(subKey)) return false;
            string prefix = REG_NET_CLASS + @"\";
            if (!subKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string idx = subKey.Substring(prefix.Length);
            if (idx.Length < 4 || idx.Length > 6) return false;
            for (int i = 0; i < idx.Length; i++)
            {
                if (idx[i] < '0' || idx[i] > '9') return false;
            }
            return true;
        }

        static bool IsManagedNicParam(string valName)
        {
            if (string.IsNullOrEmpty(valName)) return false;
            if (valName.Equals(NIC_PARAM_INT_MOD, StringComparison.OrdinalIgnoreCase)) return true;
            for (int i = 0; i < ManagedNicPowerParams.Length; i++)
            {
                if (ManagedNicPowerParams[i].Equals(valName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static bool IsValidTcpInterfaceSubKey(string subKey)
        {
            if (string.IsNullOrEmpty(subKey)) return false;
            string prefix = REG_TCPIP_INTERFACES + @"\";
            if (!subKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string guidPart = subKey.Substring(prefix.Length);
            if (guidPart.Length != 38 || guidPart[0] != '{' || guidPart[37] != '}') return false;
            if (guidPart.IndexOf('\\') >= 0) return false;
            Guid g;
            return Guid.TryParse(guidPart, out g);
        }

        static bool IsManagedTcpParam(string valName)
        {
            if (string.IsNullOrEmpty(valName)) return false;
            return valName.Equals("TcpAckFrequency", StringComparison.OrdinalIgnoreCase) ||
                   valName.Equals("TCPNoDelay", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsValidFsoExeValueName(string valName)
        {
            if (string.IsNullOrEmpty(valName) || valName.Length < 8 || valName.Length > 320) return false;
            if (HasInvalidBackupFieldChars(valName)) return false;
            char drive = valName[0];
            bool isAsciiLetter = (drive >= 'A' && drive <= 'Z') || (drive >= 'a' && drive <= 'z');
            if (!isAsciiLetter || valName[1] != ':' || valName[2] != '\\') return false;
            if (!valName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (valName.IndexOf(@"\..\", StringComparison.Ordinal) >= 0) return false;
            for (int i = 3; i < valName.Length; i++)
            {
                char c = valName[i];
                if (c < 32 || c == '<' || c == '>' || c == '"' || c == '/' || c == '*' || c == '?' || c == ':')
                    return false;
            }
            int lastSlash = valName.LastIndexOf('\\');
            if (lastSlash < 2 || valName.Length - lastSlash - 1 <= 4) return false;
            return true;
        }

        static bool IsDynamicHardwareRegKey(RegistryHive hive, string subKey)
        {
            if (hive != RegistryHive.LocalMachine) return false;
            return IsValidNicClassSubKey(subKey) || IsValidTcpInterfaceSubKey(subKey);
        }

        static bool IsAllowedStartupApprovedSubKey(RegistryHive hive, string subKey)
        {
            if (string.IsNullOrEmpty(subKey)) return false;
            if (hive == RegistryHive.CurrentUser)
            {
                return subKey.Equals(REG_STARTUP_APPROVED_RUN, StringComparison.OrdinalIgnoreCase) ||
                       subKey.Equals(REG_STARTUP_APPROVED_FLD_CU, StringComparison.OrdinalIgnoreCase);
            }
            if (hive == RegistryHive.LocalMachine)
            {
                return subKey.Equals(REG_STARTUP_APPROVED_RUN_LM, StringComparison.OrdinalIgnoreCase) ||
                       subKey.Equals(REG_STARTUP_APPROVED_RUN32, StringComparison.OrdinalIgnoreCase) ||
                       subKey.Equals(REG_STARTUP_APPROVED_FLD_LM, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        static bool IsAllowedRegSpec(RegistryHive hive, string subKey, string valName)
        {
            for (int i = 0; i < ManagedRegSpecs.Length; i++)
            {
                if (ManagedRegSpecs[i].Hive == hive &&
                    ManagedRegSpecs[i].SubKey.Equals(subKey, StringComparison.OrdinalIgnoreCase) &&
                    ManagedRegSpecs[i].ValueName.Equals(valName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            if (hive == RegistryHive.LocalMachine)
            {
                if (IsValidNicClassSubKey(subKey) && IsManagedNicParam(valName)) return true;
                if (IsValidTcpInterfaceSubKey(subKey) && IsManagedTcpParam(valName)) return true;
                if (IsAllowedStartupApprovedSubKey(hive, subKey) && !HasInvalidBackupFieldChars(valName)) return true;
            }
            else if (hive == RegistryHive.CurrentUser)
            {
                if (subKey != null &&
                    subKey.Equals(REG_APPCOMPAT_LAYERS, StringComparison.OrdinalIgnoreCase) &&
                    IsValidFsoExeValueName(valName))
                {
                    return true;
                }
                if (IsAllowedStartupApprovedSubKey(hive, subKey) && !HasInvalidBackupFieldChars(valName)) return true;
            }
            return false;
        }
    }
}
