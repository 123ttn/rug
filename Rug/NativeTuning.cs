using System;
using System.Runtime.InteropServices;

namespace Rug;

/// <summary>
/// Exposes the cloth's flexibility without a native rebuild. The XPBD compliance values are written into the
/// Cloth constructor as `mov dword ptr [rcx+disp8], imm32` stores; this finds that pair of immediates in the
/// loaded rug_native.dll and rewrites them. A new Cloth (rug_rebuild) then picks up the new feel. If the pair
/// cannot be found the control is simply unavailable; the app keeps working with the built-in values.
/// </summary>
internal static class NativeTuning
{
    private const uint PAGE_EXECUTE_READWRITE = 0x40;
    private const uint MEM_COMMIT = 0x1000;
    private const uint PAGE_NOACCESS = 0x01;
    private const uint PAGE_GUARD = 0x100;

    private static readonly object Sync = new();
    private static readonly byte[] ShearPattern = BitConverter.GetBytes(2e-7f);
    private static readonly byte[] BendPattern = BitConverter.GetBytes(3e-7f);
    private static bool _resolved;
    private static bool _available;
    private static IntPtr _shear;
    private static IntPtr _bend;

    public static bool Available
    {
        get { lock (Sync) { Resolve(); return _available; } }
    }

    /// <summary>Sets flexibility 0 (firm) to 100 (soft). Returns false when the native code was not found.</summary>
    public static bool Set(int flexibility)
    {
        lock (Sync)
        {
            Resolve();
            if (!_available) return false;
            float t = Math.Clamp(flexibility, 0, 100) / 100f;
            float mult = MathF.Pow(10f, (t - 0.5f) * 2f);
            bool okShear = Write(_shear, 2e-7f * mult);
            bool okBend = Write(_bend, 3e-7f * mult);
            return okShear && okBend;
        }
    }

    private static void Resolve()
    {
        if (_resolved) return;
        _resolved = true;

        IntPtr module = GetModuleHandle("rug_native.dll");
        if (module == IntPtr.Zero) return;

        ulong start = (ulong)module.ToInt64();
        int pe = Marshal.ReadInt32(module, 0x3C);
        int imageSize = Marshal.ReadInt32(module, pe + 0x50);
        if (imageSize < 0x1000 || imageSize > 0x1000000) return;
        ulong end = start + (ulong)imageSize;

        ulong address = start;
        while (address < end)
        {
            if (VirtualQuery((IntPtr)address, out MEMORY_BASIC_INFORMATION info, (UIntPtr)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>()) == UIntPtr.Zero)
                break;

            ulong baseAddress = (ulong)info.BaseAddress.ToInt64();
            ulong size = info.RegionSize.ToUInt64();
            if (size == 0) break;
            ulong regionEnd = Math.Min(end, baseAddress + size);

            if (info.State == MEM_COMMIT && IsReadable(info.Protect) && regionEnd > baseAddress)
            {
                int length = (int)(regionEnd - baseAddress);
                if (length > 0 && length <= 8 * 1024 * 1024)
                {
                    var bytes = new byte[length];
                    try
                    {
                        Marshal.Copy((IntPtr)baseAddress, bytes, 0, length);
                    }
                    catch (Exception)
                    {
                        bytes = Array.Empty<byte>();
                    }

                    // The shear immediate is the 32-bit value right after C7 41 24; the bend immediate follows
                    // seven bytes later, right after C7 41 28. Both have to match to count.
                    for (int i = 3; i + 4 + 7 + 4 <= bytes.Length; i++)
                    {
                        if (!Matches(bytes, i, ShearPattern)) continue;
                        int j = i + 7;
                        if (!Matches(bytes, j, BendPattern)) continue;
                        if (bytes[i - 3] != 0xC7 || bytes[i - 2] != 0x41 || bytes[i - 1] != 0x24) continue;
                        if (bytes[j - 3] != 0xC7 || bytes[j - 2] != 0x41 || bytes[j - 1] != 0x28) continue;

                        _shear = (IntPtr)(baseAddress + (ulong)i);
                        _bend = (IntPtr)(baseAddress + (ulong)j);
                        _available = true;
                        return;
                    }
                }
            }

            if (regionEnd <= address) break;
            address = regionEnd;
        }
    }

    private static bool Matches(byte[] bytes, int index, byte[] pattern)
    {
        if (index < 0 || index + pattern.Length > bytes.Length) return false;
        for (int i = 0; i < pattern.Length; i++)
            if (bytes[index + i] != pattern[i]) return false;
        return true;
    }

    private static bool IsReadable(uint protect) =>
        (protect & 0x02) != 0 || (protect & 0x04) != 0 || (protect & 0x08) != 0 ||
        (protect & 0x20) != 0 || (protect & 0x40) != 0 || (protect & 0x80) != 0;

    private static bool Write(IntPtr address, float value)
    {
        if (!VirtualProtect(address, (UIntPtr)4, PAGE_EXECUTE_READWRITE, out uint old)) return false;
        try
        {
            Marshal.WriteInt32(address, BitConverter.SingleToInt32Bits(value));
            FlushInstructionCache(GetCurrentProcess(), address, (UIntPtr)4);
            return true;
        }
        finally
        {
            VirtualProtect(address, (UIntPtr)4, old, out _);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORY_BASIC_INFORMATION
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public uint PartitionId;
        public UIntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("kernel32.dll")]
    private static extern UIntPtr VirtualQuery(IntPtr address, out MEMORY_BASIC_INFORMATION info, UIntPtr length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);
}
