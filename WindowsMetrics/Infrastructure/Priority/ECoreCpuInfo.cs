using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Infrastructure.Priority;

/// <summary>
/// Gets E-Core / P-Core information once, at the first access, and caches it.
/// </summary>
/// <remarks>
/// GetSystemCpuSetInformation is resolved with GetProcAddress so that a missing export fails only here.
/// The buffer is a variable-length array of SYSTEM_CPU_SET_INFORMATION, and the logical processors with
/// the minimum EfficiencyClass are judged to be E-Cores.
/// </remarks>
public sealed class ECoreCpuInfo : IECoreCpuInfo
{
    // CPU_SET_INFORMATION_TYPE::CpuSetInformation (winnt.h).
    private const int CpuSetInformationType = 0;

    // Never runs if there is no E-Core-only rule.
    private readonly Lazy<Detection> _detection = new(Detect);

    public bool HasECores => _detection.Value.HasECores;

    /// <summary>Affinity mask of the E-Core logical processors (0 if <see cref="HasECores"/> is false).</summary>
    public nint ECoreMask => _detection.Value.ECoreMask;

    public int ECoreCount => _detection.Value.ECoreCount;

    public int PCoreCount => _detection.Value.PCoreCount;

    private readonly record struct Detection(bool HasECores, nint ECoreMask, int ECoreCount, int PCoreCount);

    private static Detection Detect()
    {
        nint kernel32 = NativeMethods.GetModuleHandleW("kernel32.dll");
        if (kernel32 == 0)
        {
            return default;
        }

        nint proc = NativeMethods.GetProcAddress(kernel32, "GetSystemCpuSetInformation");
        if (proc == 0)
        {
            return default;
        }

        GetSystemCpuSetInformationDelegate getSystemCpuSetInformation =
            Marshal.GetDelegateForFunctionPointer<GetSystemCpuSetInformationDelegate>(proc);

        // First call queries only the required buffer size (FALSE is expected).
        getSystemCpuSetInformation(0, 0, out uint bufferSize, 0, 0);
        if (bufferSize == 0)
        {
            return default;
        }

        nint buffer = Marshal.AllocHGlobal((int)bufferSize);
        try
        {
            if (!getSystemCpuSetInformation(buffer, bufferSize, out bufferSize, 0, 0))
            {
                return default;
            }

            return Classify(ReadEntries(buffer, bufferSize));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static List<SystemCpuSetInfo> ReadEntries(nint buffer, uint bufferSize)
    {
        List<SystemCpuSetInfo> entries = [];
        uint offset = 0;
        while (offset + sizeof(uint) <= bufferSize)
        {
            SystemCpuSetInfo info = Marshal.PtrToStructure<SystemCpuSetInfo>(IntPtr.Add(buffer, (int)offset));
            if (info.Size == 0 || offset + info.Size > bufferSize)
            {
                break;
            }

            if (info.Type == CpuSetInformationType)
            {
                entries.Add(info);
            }

            offset += info.Size;
        }

        return entries;
    }

    private static Detection Classify(List<SystemCpuSetInfo> entries)
    {
        if (entries.Count == 0)
        {
            return default;
        }

        byte firstClass = entries[0].EfficiencyClass;
        byte minClass = firstClass;
        bool hasMultipleClasses = false;
        foreach (SystemCpuSetInfo entry in entries)
        {
            if (entry.EfficiencyClass != firstClass)
            {
                hasMultipleClasses = true;
            }

            if (entry.EfficiencyClass < minClass)
            {
                minClass = entry.EfficiencyClass;
            }
        }

        if (!hasMultipleClasses)
        {
            return default; // A single class means a non-hybrid CPU
        }

        nint mask = 0;
        int eCoreCount = 0;
        int pCoreCount = 0;
        foreach (SystemCpuSetInfo entry in entries)
        {
            if (entry.EfficiencyClass == minClass)
            {
                mask |= (nint)1 << entry.LogicalProcessorIndex;
                eCoreCount++;
            }
            else
            {
                pCoreCount++;
            }
        }

        return eCoreCount > 0 && pCoreCount > 0
            ? new Detection(true, mask, eCoreCount, pCoreCount)
            : default;
    }

    // Layout of SYSTEM_CPU_SET_INFORMATION (CpuSet union member) in winnt.h.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SystemCpuSetInfo
    {
        public uint Size;
        public int Type;
        public uint Id;
        public ushort Group;
        public byte LogicalProcessorIndex;
        public byte CoreIndex;
        public byte LastLevelCacheIndex;
        public byte NumaNodeIndex;
        public byte EfficiencyClass;
        public byte AllFlags;
        public uint SchedulingClass;
        public ulong AllocationTag;
    }

    // https://learn.microsoft.com/windows/win32/api/systemtopologyapi/nf-systemtopologyapi-getsystemcpusetinformation
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool GetSystemCpuSetInformationDelegate(
        nint information, uint bufferLength, out uint returnedLength, nint process, uint flags);
}
