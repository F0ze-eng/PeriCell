using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace PeriCell
{
    // One non-exclusive handle per query session. Calls on the same instance
    // must be serialized. All report lengths include Windows' report ID byte.
    internal sealed partial class HidTransport : IDisposable
    {
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_List_SizeW(out int size, ref Guid guid, string device, uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string device, [Out] char[] paths, int size, uint flags);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path, uint desired, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool ReadFile(SafeFileHandle file, IntPtr ptr, int size, out int done, IntPtr op);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool WriteFile(SafeFileHandle file, IntPtr ptr, int size, out int done, IntPtr op);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr op, out int done, bool wait);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool CancelIoEx(SafeFileHandle file, IntPtr op);

        [ThreadStatic] static string[] snapshot;
        [ThreadStatic] static HashSet<string> matched;
        public static void BeginSnapshot(string[] paths=null)
        {
            snapshot=paths??Enumerate();
            matched=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        public static void EndSnapshot() {snapshot=null;matched=null;}
        public static string[] Paths() {return snapshot??Enumerate();}
        internal static string HardwareId(string path)
        {
            int i=path.IndexOf("#vid_",StringComparison.OrdinalIgnoreCase);
            return i<0 || i+18>path.Length?"":path.Substring(i+1,17);
        }
        static string[] Enumerate()
        {
            Guid guid;
            HidD_GetHidGuid(out guid);
            for (int attempt = 0; attempt != 3; ++attempt)
            {
                int length;
                if (CM_Get_Device_Interface_List_SizeW(out length, ref guid, null, 0) != 0 ||
                    length < 2 || length > 8388608) break;
                char[] paths = new char[length];
                if (CM_Get_Device_Interface_ListW(ref guid, null, paths, length, 0) == 0)
                    return new string(paths).Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
            }
            return new string[0];
        }

        [DllImport("hid.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_GetProductString(SafeFileHandle file, StringBuilder buffer, int size);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool DeviceIoControl(SafeFileHandle file, uint code, IntPtr input, int inputSize,
            IntPtr output, int outputSize, out int done, IntPtr op);

        public static string Product(string path)
        {
            using (SafeFileHandle handle = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                StringBuilder s = new StringBuilder(256);
                if (handle.IsInvalid || !HidD_GetProductString(handle, s, s.Capacity * 2)) return "";
                return s.ToString().Trim();
            }
        }

        // HIDP_CAPS: usage, usage page, input, output and feature report sizes.
        public static ushort[] Caps(string path)
        {
            using (SafeFileHandle handle = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                IntPtr data;
                if (handle.IsInvalid || !HidD_GetPreparsedData(handle, out data)) return null;
                try
                {
                    ushort[] caps = new ushort[32];
                    return HidP_GetCaps(data, caps) == 0x110000 ? caps : null;
                }
                finally { HidD_FreePreparsedData(data); }
            }
        }

        [DllImport("hid.dll")] static extern int HidP_InitializeReportForID(int type,byte id,
            IntPtr data,[Out] byte[] bytes,uint length);
        public static bool DeclaresFeature(string path,byte id,ushort length)
        {
            using(var handle=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero))
            {
                IntPtr data;
                if(handle.IsInvalid || !HidD_GetPreparsedData(handle,out data)) return false;
                try { return HidP_InitializeReportForID(2,id,data,new byte[length],length)==0x110000; }
                finally { HidD_FreePreparsedData(data); }
            }
        }

        const uint ReadInput = 0, WriteOutput = 1;
        // hidclass.h: HID_IN_CTL_CODE(100), HID_OUT_CTL_CODE(100).
        const uint SetReport = 0x000B0191, GetReport = 0x000B0192;
        readonly SafeFileHandle file;
        readonly ManualResetEvent completion;
        IntPtr op;
        public bool IsOpen { get { return !file.IsInvalid && !file.IsClosed; } }

        public HidTransport(string path, uint access = 0xC0000000)
        {
            if(matched!=null) matched.Add(HardwareId(path));
            file = CreateFile(path, access, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            completion = new ManualResetEvent(false);
            op = Marshal.AllocHGlobal(IntPtr.Size * 3 + 8);
        }

        public void Dispose()
        {
            file.Dispose();
            completion.Dispose();
            if (op != IntPtr.Zero) Marshal.FreeHGlobal(op);
            op = IntPtr.Zero;
        }

        public bool Read(byte[] bytes, int timeoutMs = 300) { return Transfer(bytes, ReadInput, timeoutMs); }
        public bool Write(byte[] bytes, int timeoutMs = 300) { return Transfer(bytes, WriteOutput, timeoutMs); }
        public bool GetFeature(byte[] bytes, int timeoutMs = 300) { return Transfer(bytes, GetReport, timeoutMs); }
        public bool SetFeature(byte[] bytes, int timeoutMs = 300) { return Transfer(bytes, SetReport, timeoutMs); }

        private bool Transfer(byte[] bytes, uint action, int timeoutMs)
        {
            if (!IsOpen || timeoutMs <= 0 || bytes == null || bytes.Length == 0) return false;
            completion.Reset();
            Marshal.WriteIntPtr(op, 0, IntPtr.Zero);
            Marshal.WriteIntPtr(op, IntPtr.Size, IntPtr.Zero);
            Marshal.WriteInt64(op, 2 * IntPtr.Size, 0L);
            Marshal.WriteIntPtr(op, 2 * IntPtr.Size + 8, completion.SafeWaitHandle.DangerousGetHandle());
            GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = pin.AddrOfPinnedObject();
                int done, length = bytes.Length;
                bool ok;
                switch (action)
                {
                    case ReadInput:
                        ok = ReadFile(file, ptr, length, out done, op);
                        break;
                    case WriteOutput:
                        ok = WriteFile(file, ptr, length, out done, op);
                        break;
                    case SetReport:
                        ok = DeviceIoControl(file, action, ptr, length, IntPtr.Zero, 0, out done, op);
                        break;
                    default:
                        ok = DeviceIoControl(file, action, IntPtr.Zero, 0, ptr, length, out done, op);
                        break;
                }
                if (!ok)
                {
                    if (Marshal.GetLastWin32Error() != 997) return false; // ERROR_IO_PENDING
                    if (!completion.WaitOne(timeoutMs))
                    {
                        CancelIoEx(file, op);
                        // Do not free memory while a cancelled I/O is pending.
                        GetOverlappedResult(file, op, out done, true);
                        return false;
                    }
                    if (!GetOverlappedResult(file, op, out done, false)) return false;
                }
                // Some devices omit the implicit report ID from the byte count.
                return action == SetReport || done == length ||
                    (action == GetReport && bytes[0] == 0 && done == length - 1);
            }
            finally { pin.Free(); }
        }
    }
}
