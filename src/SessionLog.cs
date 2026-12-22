using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace DerrtyOptimizer
{
    static class SessionLog
    {
        private const int MAX_LOG_FILES = 10;
        private const int MAX_MEMORY_ENTRIES = 256;

        private static readonly object SyncLock = new object();
        private static bool _initialized = false;
        private static bool _diskEnabled = false;
        private static string _logsDir = "";
        private static string _logFilePath = "";
        private static string _statusMessage = "Не инициализирован";
        private static FileStream _fileStream = null;
        private static StreamWriter _writer = null;
        private static readonly List<string> _memoryEntries = new List<string>();

        public static bool IsDiskEnabled
        {
            get
            {
                lock (SyncLock)
                {
                    return _diskEnabled;
                }
            }
        }

        public static string LogFilePath
        {
            get
            {
                lock (SyncLock)
                {
                    return _logFilePath;
                }
            }
        }

        public static string StatusMessage
        {
            get
            {
                lock (SyncLock)
                {
                    return _statusMessage;
                }
            }
        }

        public static void Initialize()
        {
            lock (SyncLock)
            {
                if (_initialized) return;
                _initialized = true;

                try
                {
                    string baseDir = Program.BackupDir;
                    if (string.IsNullOrEmpty(baseDir))
                    {
                        DisableDiskLocked("не удалось определить путь ProgramData\\DerrtyOptimizer");
                        return;
                    }

                    bool createdBaseDir = false;
                    DirectorySecurity baseSecCreate = null;
                    if (!Directory.Exists(baseDir))
                    {
                        string parentDir = Path.GetDirectoryName(baseDir);
                        if (string.IsNullOrEmpty(parentDir) || Program.HasReparsePointInPath(parentDir))
                        {
                            DisableDiskLocked("обнаружен ReparsePoint в ProgramData");
                            return;
                        }

                        baseSecCreate = Program.BuildAdminOnlyDirectorySecurity();
                        Directory.CreateDirectory(baseDir, baseSecCreate);
                        createdBaseDir = true;
                    }

                    if (Program.HasReparsePointInPath(baseDir))
                    {
                        DisableDiskLocked("обнаружен ReparsePoint в пути ProgramData\\DerrtyOptimizer");
                        return;
                    }

                    DirectorySecurity baseSec = Directory.GetAccessControl(baseDir);
                    if (!Program.IsPrivilegedSid(baseSec.GetOwner(typeof(SecurityIdentifier))))
                    {
                        DisableDiskLocked("владелец папки ProgramData\\DerrtyOptimizer не Administrators/SYSTEM");
                        return;
                    }
                    if (createdBaseDir && baseSecCreate != null)
                    {
                        Directory.SetAccessControl(baseDir, baseSecCreate);
                        baseSec = Directory.GetAccessControl(baseDir);
                    }
                    if (Program.HasNonAdminWriteRules(baseSec))
                    {
                        DisableDiskLocked("папка ProgramData\\DerrtyOptimizer доступна на запись обычным пользователям");
                        return;
                    }

                    string logsDir = Path.Combine(baseDir, "logs");
                    if (File.Exists(logsDir))
                    {
                        DisableDiskLocked("путь каталога логов занят файлом");
                        return;
                    }

                    bool createdLogsDir = false;
                    DirectorySecurity logsSecCreate = null;
                    if (!Directory.Exists(logsDir))
                    {
                        logsSecCreate = Program.BuildAdminOnlyDirectorySecurity();
                        Directory.CreateDirectory(logsDir, logsSecCreate);
                        createdLogsDir = true;
                    }

                    if (Program.HasReparsePointInPath(logsDir))
                    {
                        DisableDiskLocked("обнаружен ReparsePoint в пути каталога логов");
                        return;
                    }

                    DirectorySecurity logsSec = Directory.GetAccessControl(logsDir);
                    if (!Program.IsPrivilegedSid(logsSec.GetOwner(typeof(SecurityIdentifier))))
                    {
                        DisableDiskLocked("владелец каталога логов не Administrators/SYSTEM");
                        return;
                    }
                    if (createdLogsDir && logsSecCreate != null)
                    {
                        Directory.SetAccessControl(logsDir, logsSecCreate);
                        logsSec = Directory.GetAccessControl(logsDir);
                    }
                    if (Program.HasNonAdminWriteRules(logsSec))
                    {
                        DisableDiskLocked("каталог логов доступен на запись обычным пользователям");
                        return;
                    }

                    string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    FileStream openedStream = null;
                    string createdPath = "";

                    for (int attempt = 0; attempt <= 20; attempt++)
                    {
                        string fileName = (attempt == 0)
                            ? ("session_" + stamp + ".log")
                            : ("session_" + stamp + "_" + attempt.ToString(CultureInfo.InvariantCulture) + ".log");
                        string candidate = Path.Combine(logsDir, fileName);

                        if (File.Exists(candidate) || Directory.Exists(candidate))
                        {
                            continue;
                        }

                        try
                        {
                            openedStream = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                            createdPath = candidate;
                            break;
                        }
                        catch (IOException)
                        {
                            if (attempt == 20) throw;
                        }
                    }

                    if (openedStream == null || string.IsNullOrEmpty(createdPath))
                    {
                        DisableDiskLocked("не удалось создать уникальный файл лога сессии");
                        return;
                    }

                    try
                    {
                        FileSecurity fsec = Program.BuildAdminOnlyFileSecurity();
                        File.SetAccessControl(createdPath, fsec);
                        if ((File.GetAttributes(createdPath) & FileAttributes.ReparsePoint) != 0)
                        {
                            openedStream.Dispose();
                            DisableDiskLocked("файл лога является ReparsePoint");
                            return;
                        }
                    }
                    catch (Exception secEx)
                    {
                        try { openedStream.Dispose(); } catch { }
                        try { if (File.Exists(createdPath)) File.Delete(createdPath); } catch { }
                        DisableDiskLocked("ошибка установки ACL файла лога: " + SanitizeSingleLine(secEx.Message));
                        return;
                    }

                    _fileStream = openedStream;
                    _writer = new StreamWriter(_fileStream, new UTF8Encoding(false));
                    _writer.NewLine = "\r\n";
                    _writer.AutoFlush = true;
                    _logsDir = logsDir;
                    _logFilePath = createdPath;
                    _diskEnabled = true;
                    _statusMessage = "Активен: " + createdPath;

                    // Сбрасываем на диск ранние записи из памяти, если они появились до Initialize()
                    if (_memoryEntries.Count > 0)
                    {
                        for (int i = 0; i < _memoryEntries.Count; i++)
                        {
                            _writer.WriteLine(_memoryEntries[i]);
                        }
                        _writer.Flush();
                    }

                    RotateOldLogsLocked();
                }
                catch (Exception ex)
                {
                    DisableDiskLocked("ошибка инициализации: " + SanitizeSingleLine(ex.Message));
                }
            }
        }

        public static void Info(string module, string message)
        {
            WriteEntry("INFO", module, message);
        }

        public static void Warn(string module, string message)
        {
            WriteEntry("WARN", module, message);
        }

        public static void Error(string module, string message)
        {
            WriteEntry("ERR", module, message);
        }

        public static void Error(string module, string message, Exception ex)
        {
            if (ex == null)
            {
                WriteEntry("ERR", module, message);
                return;
            }
            string detail = ex.GetType().Name + ": " + ex.Message;
            string combined = string.IsNullOrEmpty(message) ? detail : (message + " | " + detail);
            WriteEntry("ERR", module, combined);
        }

        public static void Close()
        {
            lock (SyncLock)
            {
                CloseWriterLocked();
                _diskEnabled = false;
            }
        }

        private static void WriteEntry(string level, string module, string message)
        {
            string safeMod = SanitizeModule(module);
            string safeMsg = SanitizeSingleLine(message);
            string timeStr = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            string line = string.Format(CultureInfo.InvariantCulture, "[{0}] [{1}] [{2}] {3}", timeStr, level, safeMod, safeMsg);

            lock (SyncLock)
            {
                AddMemoryLocked(line);

                if (_diskEnabled && _writer != null)
                {
                    try
                    {
                        _writer.WriteLine(line);
                        _writer.Flush();
                    }
                    catch (Exception ex)
                    {
                        DisableDiskLocked("ошибка записи на диск: " + SanitizeSingleLine(ex.Message));
                    }
                }
            }
        }

        private struct LogFileEntry
        {
            public string FullPath;
            public string FileName;
            public DateTime LastWriteUtc;
        }

        private static void RotateOldLogsLocked()
        {
            if (string.IsNullOrEmpty(_logsDir) || !Directory.Exists(_logsDir)) return;
            try
            {
                string[] allLogs = Directory.GetFiles(_logsDir, "session_*.log");
                if (allLogs == null || allLogs.Length <= MAX_LOG_FILES) return;

                string curFull = string.IsNullOrEmpty(_logFilePath) ? "" : Path.GetFullPath(_logFilePath);
                List<LogFileEntry> oldLogs = new List<LogFileEntry>(allLogs.Length);
                for (int i = 0; i < allLogs.Length; i++)
                {
                    try
                    {
                        string full = Path.GetFullPath(allLogs[i]);
                        if (!full.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (curFull.Length > 0 && full.Equals(curFull, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        LogFileEntry entry = new LogFileEntry();
                        entry.FullPath = full;
                        entry.FileName = Path.GetFileName(full);
                        entry.LastWriteUtc = SafeGetLastWriteUtc(full);
                        oldLogs.Add(entry);
                    }
                    catch { }
                }

                if (oldLogs.Count <= MAX_LOG_FILES - 1) return;

                oldLogs.Sort(delegate(LogFileEntry a, LogFileEntry b)
                {
                    int cmp = b.LastWriteUtc.CompareTo(a.LastWriteUtc);
                    if (cmp != 0) return cmp;
                    return string.Compare(b.FileName, a.FileName, StringComparison.OrdinalIgnoreCase);
                });

                for (int i = MAX_LOG_FILES - 1; i < oldLogs.Count; i++)
                {
                    string target = oldLogs[i].FullPath;
                    try
                    {
                        if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                        File.Delete(target);
                    }
                    catch
                    {
                        // Занятые или недоступные старые файлы логов безопасно пропускаем
                    }
                }
            }
            catch
            {
                // Ошибка ротации не должна блокировать работу утилиты
            }
        }

        private static DateTime SafeGetLastWriteUtc(string path)
        {
            try
            {
                return File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        private static void DisableDiskLocked(string reason)
        {
            CloseWriterLocked();
            _diskEnabled = false;
            _statusMessage = "Запись на диск отключена (" + reason + ")";
            string timeStr = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            string line = string.Format(CultureInfo.InvariantCulture, "[{0}] [WARN] [LOG] {1}", timeStr, _statusMessage);
            AddMemoryLocked(line);
        }

        private static void CloseWriterLocked()
        {
            if (_writer != null)
            {
                try { _writer.Flush(); } catch { }
                try { _writer.Dispose(); } catch { }
                _writer = null;
            }
            if (_fileStream != null)
            {
                try { _fileStream.Dispose(); } catch { }
                _fileStream = null;
            }
        }

        private static void AddMemoryLocked(string line)
        {
            if (_memoryEntries.Count >= MAX_MEMORY_ENTRIES)
            {
                _memoryEntries.RemoveAt(0);
            }
            _memoryEntries.Add(line);
        }

        private static string SanitizeModule(string module)
        {
            if (string.IsNullOrEmpty(module)) return "APP";
            string s = SanitizeSingleLine(module).Trim();
            if (s.Length == 0) return "APP";
            return s.ToUpperInvariant();
        }

        private static string SanitizeSingleLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t')
                {
                    sb.Append(' ');
                }
                else if (c >= 32)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
