using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace GamepadOverhaul
{
    // The touchpad of a PlayStation controller as buttons: its left half, its right half and, if wanted, its middle. Steam hands the controller to the
    // game as an Xbox one, which has none, so the presses are read from the controller itself. Only read, beside Steam and
    // the game, and only while the player has something set there.
    internal static class Touchpad
    {
        // 0 not pressed, 1 the left, 2 the right, 3 the middle.
        private static volatile int pressed, small;
        private static volatile bool three;
        private static volatile bool wanted;
        internal static Func<int> Ask = () => pressed;
        internal static Func<int> AskSmall = () => small;      // Create or Share and Options
        internal static int Bound;                              // which parts have something that would act now: 1, 2, 4
        private static readonly Logic.Echo echo = new Logic.Echo();
        internal static ushort Heard(ushort buttons) { return echo.Heard(buttons, Ask(), AskSmall(), Bound, Environment.TickCount); }
        internal static bool Left { get { return Ask() == 1; } }
        internal static bool Right { get { return Ask() == 2; } }
        internal static bool Middle { get { return Ask() == 3; } }
        // Does the controller in hand have one?
        internal static bool There
        {
            get
            {
                if (Kind.Now == PadLook.PlayStation4 || Kind.Now == PadLook.PlayStation5) return true;
                string n = Pad.Stick == null ? "" : Pad.Stick.name + " " + Pad.Stick.hardwareName;
                return n.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("DualShock 4", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        private static Thread reader;
        internal static void Tick(bool used, bool middle)
        {
            three = middle;
            wanted = used && There;
            if (!wanted || reader != null) return;
            reader = new Thread(Read) { IsBackground = true, Name = "GamepadOverhaul touchpad" };
            reader.Start();
        }
        internal static void Stop() { wanted = false; }

        private static void Read()
        {
            bool told = false;
            while (true)
            {
                try
                {
                    if (wanted) foreach (string path in Paths()) if (wanted) Follow(path, ref told);
                }
                catch (Exception ex)
                {
                    pressed = 0;
                    if (!told) Plugin.Log.LogWarning("The touchpad cannot be read: " + ex.Message);
                    told = true;
                }
                pressed = 0;
                Thread.Sleep(wanted ? 1500 : 500);
            }
        }

        // Sony's controllers with a touchpad, over cable or Bluetooth.
        private static readonly Regex sony = new Regex(@"VID[_&](0002)?054C.*PID[_&](05C4|09CC|0BA0|0CE6|0DF2)", RegexOptions.IgnoreCase);
        private static List<string> Paths()
        {
            uint count = 0, each = (uint)Marshal.SizeOf(typeof(Device));
            GetRawInputDeviceList(null, ref count, each);
            var all = new Device[count + 8];
            count = (uint)all.Length;
            uint n = GetRawInputDeviceList(all, ref count, each);
            var to = new List<string>();
            if (n == uint.MaxValue) return to;
            for (int i = 0; i < n; i++)
            {
                uint size = 1024;
                IntPtr text = Marshal.AllocHGlobal(2048);
                try
                {
                    uint got = GetRawInputDeviceInfo(all[i].Handle, 0x20000007, text, ref size);
                    if (got == uint.MaxValue || got == 0) continue;
                    string path = Marshal.PtrToStringUni(text);
                    if (path != null && sony.IsMatch(path)) to.Add(path);
                }
                finally { Marshal.FreeHGlobal(text); }
            }
            return to;
        }

        private static readonly IntPtr none = new IntPtr(-1);
        private static void Follow(string path, ref bool told)
        {
            IntPtr file = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero); // to read, shared, without waiting
            if (file == none)
            {
                if (!told) Plugin.Log.LogInfo("The touchpad cannot be read, Windows error " + Marshal.GetLastWin32Error());
                told = true;
                return;
            }
            bool five = Regex.IsMatch(path, "PID[_&](0CE6|0DF2)", RegexOptions.IgnoreCase);
            IntPtr done = CreateEvent(IntPtr.Zero, true, false, null), buffer = IntPtr.Zero, wait = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            bool going = false;
            try
            {
                int length = Length(file);
                if (length < 10) return;
                buffer = Marshal.AllocHGlobal(length);
                byte[] report = new byte[length];
                bool first = true;
                while (wanted)
                {
                    NativeOverlapped o = new NativeOverlapped { EventHandle = done };
                    Marshal.StructureToPtr(o, wait, false);
                    ResetEvent(done);
                    uint got;
                    if (!ReadFile(file, buffer, (uint)length, IntPtr.Zero, wait) && Marshal.GetLastWin32Error() != 997) return; // 997: on its way
                    going = true;
                    while (WaitForSingleObject(done, 200) != 0) if (!wanted) return;
                    going = false;
                    if (!GetOverlappedResult(file, wait, out got, false)) return; // switched off, or the cable is out
                    Marshal.Copy(buffer, report, 0, length);
                    small = Logic.Small(report, (int)got, five);
                    int now = Logic.Touched(report, (int)got, five, three);
                    if (now < 0) continue;
                    if (first) { first = false; Plugin.Log.LogInfo("Touchpad of a " + (five ? "DualSense" : "DualShock 4") + " found, " + length + " bytes a report, number " + report[0]); }
                    // The part it was pressed on counts until it is let go, wherever the finger slides.
                    if (now == 0 || pressed == 0) pressed = now;
                }
            }
            finally
            {
                pressed = small = 0;
                if (going) { uint left; CancelIo(file); GetOverlappedResult(file, wait, out left, true); } // Windows must be done with the buffer
                CloseHandle(file); CloseHandle(done);
                Marshal.FreeHGlobal(wait);
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }
        // How long its reports are.
        private static int Length(IntPtr file)
        {
            IntPtr data;
            if (!HidD_GetPreparsedData(file, out data)) return 0;
            IntPtr caps = Marshal.AllocHGlobal(256);
            try { return HidP_GetCaps(data, caps) == 0x110000 ? (ushort)Marshal.ReadInt16(caps, 4) : 0; }
            finally { Marshal.FreeHGlobal(caps); HidD_FreePreparsedData(data); }
        }

        [StructLayout(LayoutKind.Sequential)] private struct Device { internal IntPtr Handle; internal uint Type; }
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetRawInputDeviceList([Out] Device[] list, ref uint count, uint size);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")] private static extern uint GetRawInputDeviceInfo(IntPtr device, uint what, IntPtr data, ref uint size);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")] private static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateEventW")] private static extern IntPtr CreateEvent(IntPtr security, bool manual, bool on, string name);
        [DllImport("kernel32.dll")] private static extern bool ResetEvent(IntPtr e);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadFile(IntPtr file, IntPtr to, uint length, IntPtr got, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetOverlappedResult(IntPtr file, IntPtr overlapped, out uint got, bool wait);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr e, uint ms);
        [DllImport("kernel32.dll")] private static extern bool CancelIo(IntPtr file);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("hid.dll")] private static extern bool HidD_GetPreparsedData(IntPtr file, out IntPtr data);
        [DllImport("hid.dll")] private static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr data, IntPtr caps);
    }
}
