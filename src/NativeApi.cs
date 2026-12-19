using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DerrtyOptimizer
{
    static partial class UiCore
    {
        private const int STD_INPUT_HANDLE = -10;
        private const int STD_OUTPUT_HANDLE = -11;
        private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004u;
        private const uint ENABLE_QUICK_EDIT_MODE = 0x0040u;
        private const uint ENABLE_EXTENDED_FLAGS = 0x0080u;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    static class NativeApi
    {
        private const int ERROR_INSUFFICIENT_BUFFER = 122;
        private const int RELATION_PROCESSOR_CORE = 0;

        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020u;
        private const uint TOKEN_QUERY             = 0x0008u;
        private const uint SE_PRIVILEGE_ENABLED    = 0x00000002u;

        private const int SYSTEM_MEMORY_LIST_INFORMATION = 80;
        private const int MEMORY_PURGE_STANDBY_LIST      = 4;
        private const int SYSTEM_POWER_CAPABILITIES_INFO = 4;
        private const uint SYSTEM_POWER_CAPABILITIES_LEN = 76u;
        private const int AOAC_FIELD_OFFSET              = 20;
        private const int STATUS_INFO_LENGTH_MISMATCH    = unchecked((int)0xC0000004);

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEM_LOGICAL_PROCESSOR_INFORMATION
        {
            public UIntPtr ProcessorMask;
            public int Relationship;
            public ulong UnionLow;
            public ulong UnionHigh;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID_AND_ATTRIBUTES
        {
            public LUID Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID_AND_ATTRIBUTES Privilege;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLogicalProcessorInformation(IntPtr Buffer, ref uint ReturnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AdjustTokenPrivileges(
            IntPtr TokenHandle,
            [MarshalAs(UnmanagedType.Bool)] bool DisableAllPrivileges,
            ref TOKEN_PRIVILEGES NewState,
            uint BufferLength,
            IntPtr PreviousState,
            IntPtr ReturnLength);

        [DllImport("ntdll.dll")]
        internal static extern int NtQueryTimerResolution(
            out uint minRes,
            out uint maxRes,
            out uint curRes);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(
            int SystemInformationClass,
            IntPtr SystemInformation,
            int SystemInformationLength,
            out int ReturnLength);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(
            int SystemInformationClass,
            ref int SystemInformation,
            int SystemInformationLength);

        [DllImport("powrprof.dll")]
        private static extern uint CallNtPowerInformation(
            int InformationLevel,
            IntPtr lpInputBuffer,
            uint nInputBufferSize,
            IntPtr lpOutputBuffer,
            uint nOutputBufferSize);

        public static bool TryDetectModernStandby(out bool isModernStandby)
        {
            isModernStandby = false;
            IntPtr buf = IntPtr.Zero;
            try
            {
                buf = Marshal.AllocHGlobal((int)SYSTEM_POWER_CAPABILITIES_LEN);
                uint status = CallNtPowerInformation(
                    SYSTEM_POWER_CAPABILITIES_INFO,
                    IntPtr.Zero,
                    0u,
                    buf,
                    SYSTEM_POWER_CAPABILITIES_LEN);
                if (status != 0u) return false;

                isModernStandby = (Marshal.ReadByte(buf, AOAC_FIELD_OFFSET) != 0);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (buf != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
        }

        public static int GetRamUsagePercent()
        {
            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms))
                {
                    int pct = (int)ms.dwMemoryLoad;
                    if (pct < 0) pct = 0;
                    if (pct > 100) pct = 100;
                    return pct;
                }
            }
            catch { }
            return -1;
        }

        public static int GetLowestBitIndex(ulong mask)
        {
            if (mask == 0UL) return -1;
            for (int i = 0; i < 64; i++)
            {
                if ((mask & (1UL << i)) != 0UL) return i;
            }
            return -1;
        }

        public static int CountBits(ulong mask)
        {
            int c = 0;
            while (mask != 0UL)
            {
                mask &= (mask - 1UL);
                c++;
            }
            return c;
        }

        public static List<ulong> GetPhysicalCoreMasks()
        {
            List<ulong> result = new List<ulong>();
            if (Environment.ProcessorCount > 64 || Environment.ProcessorCount <= 0)
            {
                return result;
            }

            IntPtr buffer = IntPtr.Zero;
            try
            {
                uint returnLength = 0u;
                bool firstCall = GetLogicalProcessorInformation(IntPtr.Zero, ref returnLength);
                int firstErr = Marshal.GetLastWin32Error();
                if (firstCall || firstErr != ERROR_INSUFFICIENT_BUFFER || returnLength == 0u || returnLength > 16u * 1024u * 1024u)
                {
                    return result;
                }

                buffer = Marshal.AllocHGlobal((int)returnLength);
                if (!GetLogicalProcessorInformation(buffer, ref returnLength))
                {
                    return result;
                }

                int itemSize = Marshal.SizeOf(typeof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION));
                if (itemSize <= 0) return result;
                int count = (int)(returnLength / (uint)itemSize);

                for (int i = 0; i < count; i++)
                {
                    IntPtr itemPtr = new IntPtr(buffer.ToInt64() + (long)i * (long)itemSize);
                    SYSTEM_LOGICAL_PROCESSOR_INFORMATION info =
                        (SYSTEM_LOGICAL_PROCESSOR_INFORMATION)Marshal.PtrToStructure(itemPtr, typeof(SYSTEM_LOGICAL_PROCESSOR_INFORMATION));

                    if (info.Relationship == RELATION_PROCESSOR_CORE)
                    {
                        ulong mask = info.ProcessorMask.ToUInt64();
                        if (mask != 0UL)
                        {
                            result.Add(mask);
                        }
                    }
                }

                result.Sort(delegate(ulong a, ulong b)
                {
                    return GetLowestBitIndex(a).CompareTo(GetLowestBitIndex(b));
                });
            }
            catch
            {
                result.Clear();
            }
            finally
            {
                if (buffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }

            return result;
        }

        public static bool TryQueryTimerResolutionMs(out double minMs, out double maxMs, out double curMs)
        {
            minMs = 0.0;
            maxMs = 0.0;
            curMs = 0.0;
            try
            {
                uint minRes, maxRes, curRes;
                int status = NtQueryTimerResolution(out minRes, out maxRes, out curRes);
                if (status != 0) return false;

                minMs = minRes / 10000.0;
                maxMs = maxRes / 10000.0;
                curMs = curRes / 10000.0;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryEnablePrivilege(string privilegeName, bool enable, out int win32Err)
        {
            win32Err = 0;
            IntPtr tokenHandle = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out tokenHandle))
                {
                    win32Err = Marshal.GetLastWin32Error();
                    return false;
                }

                LUID luid;
                if (!LookupPrivilegeValue(null, privilegeName, out luid))
                {
                    win32Err = Marshal.GetLastWin32Error();
                    return false;
                }

                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1u;
                tp.Privilege.Luid = luid;
                tp.Privilege.Attributes = enable ? SE_PRIVILEGE_ENABLED : 0u;

                if (!AdjustTokenPrivileges(tokenHandle, false, ref tp, 0u, IntPtr.Zero, IntPtr.Zero))
                {
                    win32Err = Marshal.GetLastWin32Error();
                    return false;
                }

                int errAfter = Marshal.GetLastWin32Error();
                if (errAfter != 0)
                {
                    win32Err = errAfter;
                    return false;
                }
                return true;
            }
            catch
            {
                win32Err = -1;
                return false;
            }
            finally
            {
                if (tokenHandle != IntPtr.Zero)
                {
                    try { CloseHandle(tokenHandle); } catch { }
                }
            }
        }

        private static bool TryQueryMemoryListBuffer(int elementCount, out UIntPtr[] buffer, out int ntStatus, out int retLen)
        {
            buffer = null;
            ntStatus = -1;
            retLen = 0;
            if (elementCount <= 0) return false;
            int byteSize = elementCount * UIntPtr.Size;
            IntPtr raw = IntPtr.Zero;
            try
            {
                raw = Marshal.AllocHGlobal(byteSize);
                ntStatus = NtQuerySystemInformation(SYSTEM_MEMORY_LIST_INFORMATION, raw, byteSize, out retLen);
                if (ntStatus != 0) return false;

                UIntPtr[] arr = new UIntPtr[elementCount];
                if (UIntPtr.Size == 8)
                {
                    for (int i = 0; i < elementCount; i++)
                    {
                        arr[i] = new UIntPtr((ulong)Marshal.ReadInt64(raw, i * 8));
                    }
                }
                else
                {
                    for (int i = 0; i < elementCount; i++)
                    {
                        arr[i] = new UIntPtr((uint)Marshal.ReadInt32(raw, i * 4));
                    }
                }

                buffer = arr;
                return true;
            }
            finally
            {
                if (raw != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(raw);
                }
            }
        }

        public static double GetStandbyMemoryMb()
        {
            try
            {
                UIntPtr[] buf;
                int status;
                int retLen;
                bool ok = TryQueryMemoryListBuffer(22, out buf, out status, out retLen);
                if (!ok && status == STATUS_INFO_LENGTH_MISMATCH)
                {
                    int elemSize = UIntPtr.Size;
                    if (retLen >= 13 * elemSize && retLen <= 4096)
                    {
                        int reqCount = retLen / elemSize;
                        if (reqCount >= 13 && reqCount != 22)
                        {
                            int retLen2;
                            ok = TryQueryMemoryListBuffer(reqCount, out buf, out status, out retLen2);
                        }
                    }
                    if (!ok && status == STATUS_INFO_LENGTH_MISMATCH && retLen != 21 * elemSize)
                    {
                        int retLen3;
                        ok = TryQueryMemoryListBuffer(21, out buf, out status, out retLen3);
                    }
                }
                if (!ok || buf == null || buf.Length < 13)
                {
                    return -1.0;
                }

                ulong standbyPages = 0UL;
                for (int i = 5; i <= 12; i++)
                {
                    standbyPages += buf[i].ToUInt64();
                }

                return (double)standbyPages * (double)Environment.SystemPageSize / 1048576.0;
            }
            catch
            {
                return -1.0;
            }
        }

        public static bool PurgeStandbyList(out string error)
        {
            error = "";
            bool privEnabled = false;
            try
            {
                int privErr;
                if (!TryEnablePrivilege("SeProfileSingleProcessPrivilege", true, out privErr))
                {
                    error = "не удалось активировать привилегию SeProfileSingleProcessPrivilege (код " + privErr + ")";
                    return false;
                }
                privEnabled = true;

                int cmd = MEMORY_PURGE_STANDBY_LIST;
                int status = NtSetSystemInformation(SYSTEM_MEMORY_LIST_INFORMATION, ref cmd, 4);
                if (status != 0)
                {
                    error = string.Format("NtSetSystemInformation вернул статус 0x{0:X8}", unchecked((uint)status));
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (privEnabled)
                {
                    int dummyErr;
                    TryEnablePrivilege("SeProfileSingleProcessPrivilege", false, out dummyErr);
                }
            }
        }
    }

    partial class Program
    {
        const uint POWER_ATTRIBUTE_HIDE      = 0x00000001u;
        const uint POWER_ATTRIBUTE_SHOW_AOAC = 0x00000002u;
        const uint GENERIC_READ              = 0x80000000u;
        const uint FILE_SHARE_READ           = 0x00000001u;
        const uint FILE_SHARE_WRITE          = 0x00000002u;
        const uint FILE_SHARE_DELETE         = 0x00000004u;
        const uint OPEN_EXISTING             = 3u;
        const uint FILE_FLAG_NO_BUFFERING    = 0x20000000u;
        const uint FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000u;
        const uint MEM_COMMIT                = 0x00001000u;
        const uint MEM_RESERVE               = 0x00002000u;
        const uint MEM_RELEASE               = 0x00008000u;
        const uint PAGE_READWRITE            = 0x04u;

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        static extern uint GetOEMCP();

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);

        static bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer)
        {
            return NativeApi.GlobalMemoryStatusEx(ref lpBuffer);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ReadFile(
            SafeFileHandle hFile,
            IntPtr lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr VirtualAlloc(IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool VirtualFree(IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("powrprof.dll")]
        static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerSetActiveScheme(IntPtr UserRootPowerKey, ref Guid SchemeGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint AcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint DcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerWriteACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, uint AcValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadSettingAttributes(ref Guid SubGroupGuid, ref Guid PowerSettingGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadSettingAttributes(IntPtr SubGroupGuid, ref Guid PowerSettingGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerWriteSettingAttributes(ref Guid SubGroupGuid, ref Guid PowerSettingGuid, uint Attributes);

        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
        static extern uint PowerReadFriendlyName(IntPtr RootPowerKey, ref Guid SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, byte[] Buffer, ref uint BufferSize);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);
    }
}
