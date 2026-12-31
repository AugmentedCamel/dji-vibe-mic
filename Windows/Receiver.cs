// Reads the receiver's button through raw input. Nothing is blocked, replayed or sent.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DjiMicButton
{
    internal static class Receiver
    {
        public const int WM_INPUT = 0x00FF, WM_INPUT_DEVICE_CHANGE = 0x00FE;

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE { public ushort page, usage; public uint flags; public IntPtr target; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICELIST { public IntPtr device; public uint type; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER { public uint type, size; public IntPtr device, wParam; }

        // The keyboard and mouse variants are larger than the HID one, so the size is fixed at 32.
        [StructLayout(LayoutKind.Explicit, Size = 32)]
        public struct RID_DEVICE_INFO
        {
            [FieldOffset(0)] public uint size;
            [FieldOffset(4)] public uint type;
            [FieldOffset(8)] public uint vendor;
            [FieldOffset(12)] public uint product;
            [FieldOffset(16)] public uint version;
            [FieldOffset(20)] public ushort page;
            [FieldOffset(22)] public ushort usage;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[] list, ref uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(IntPtr input, uint command, IntPtr data, ref uint size, uint header);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetRawInputDeviceInfoW")]
        public static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, ref RID_DEVICE_INFO info, ref uint size);
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetRawInputDeviceInfoW")]
        public static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);
        [DllImport("hid.dll")]
        public static extern int HidP_GetUsages(int type, ushort page, ushort collection, [Out] ushort[] usages,
            ref uint count, IntPtr preparsed, byte[] report, uint length);
        [DllImport("user32.dll")] private static extern int GetMessageTime();

        public static bool Listen(IntPtr window)
        {
            // Consumer controls; INPUTSINK = also in the background, DEVNOTIFY = plug and unplug messages.
            var devices = new[] { new RAWINPUTDEVICE { page = 0x0C, usage = 1, flags = 0x100 | 0x2000, target = window } };
            return RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        }

        public static bool DeviceInfo(IntPtr device, out RID_DEVICE_INFO info)
        {
            info = new RID_DEVICE_INFO();
            uint size = (uint)Marshal.SizeOf(typeof(RID_DEVICE_INFO));
            info.size = size;
            uint got = GetRawInputDeviceInfo(device, 0x2000000B, ref info, ref size); // RIDI_DEVICEINFO
            return got != 0 && got != uint.MaxValue;
        }

        /// The only model and connection tested so far.
        public static bool IsMicMini(IntPtr device)
        {
            RID_DEVICE_INFO info;
            return DeviceInfo(device, out info) && info.type == 2 && info.vendor == Shutter.Vendor && info.product == Shutter.MicMini
                && info.page == 0x0C && info.usage == 1;
        }

        public static List<long> Connected()
        {
            var found = new List<long>();
            uint count = 0, size = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICELIST));
            GetRawInputDeviceList(null, ref count, size);
            if (count == 0) return found;
            count += 8; // room for a device that appears between the two calls
            var list = new RAWINPUTDEVICELIST[count];
            uint got = GetRawInputDeviceList(list, ref count, size);
            if (got == uint.MaxValue) return found;
            for (int i = 0; i < got; i++)
                if (list[i].type == 2 && IsMicMini(list[i].device)) found.Add(list[i].device.ToInt64());
            return found;
        }

        /// How long ago the message being handled was created. Coarse (about 16 ms), but it exposes a backlog.
        public static int MessageAge() { return Math.Max(0, unchecked(Environment.TickCount - GetMessageTime())); }

        /// The consumer-control usages pressed in each report, or null for an unrelated report.
        public static List<ushort[]> ConsumerReports(IntPtr rawInput, out IntPtr device)
        {
            var reports = new List<ushort[]>();
            device = IntPtr.Zero;
            uint header = (uint)Marshal.SizeOf(typeof(RAWINPUTHEADER)), size = 0;
            GetRawInputData(rawInput, 0x10000003, IntPtr.Zero, ref size, header); // RID_INPUT
            if (size <= header + 8) return reports;
            IntPtr buffer = Marshal.AllocHGlobal((int)size);
            IntPtr preparsed = IntPtr.Zero;
            try
            {
                if (GetRawInputData(rawInput, 0x10000003, buffer, ref size, header) == uint.MaxValue) return reports;
                var head = (RAWINPUTHEADER)Marshal.PtrToStructure(buffer, typeof(RAWINPUTHEADER));
                if (head.type != 2) return reports;
                device = head.device;
                int length = Marshal.ReadInt32(buffer, (int)header), count = Marshal.ReadInt32(buffer, (int)header + 4);
                if (length <= 0 || count <= 0 || (long)length * count > size - header - 8) return reports;

                uint need = 0;
                GetRawInputDeviceInfo(device, 0x20000005, IntPtr.Zero, ref need); // RIDI_PREPARSEDDATA
                if (need == 0) return reports;
                preparsed = Marshal.AllocHGlobal((int)need);
                uint got = GetRawInputDeviceInfo(device, 0x20000005, preparsed, ref need);
                if (got == 0 || got == uint.MaxValue) return reports;

                for (int i = 0; i < count; i++)
                {
                    var report = new byte[length];
                    Marshal.Copy(new IntPtr(buffer.ToInt64() + header + 8 + (long)i * length), report, 0, length);
                    var usages = new ushort[32];
                    uint n = (uint)usages.Length;
                    int status = HidP_GetUsages(0, 0x0C, 0, usages, ref n, preparsed, report, (uint)length);
                    if (status != 0x00110000) { reports.Add(null); continue; }
                    Array.Resize(ref usages, (int)n);
                    reports.Add(usages);
                }
                return reports;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                if (preparsed != IntPtr.Zero) Marshal.FreeHGlobal(preparsed);
            }
        }
    }
}
