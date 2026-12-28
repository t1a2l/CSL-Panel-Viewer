using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CSLPanelViewer;

/// <summary>Windows ends the views together with this program, also when it is ended in the Task Manager.</summary>
static class ViewerJob
{
    const int ExtendedLimitInformation = 9;
    const uint KillOnJobClose = 0x2000;

    static readonly nint job = Create();

    static nint Create()
    {
        var handle = CreateJobObject(0, null);
        var limits = new Limits { Flags = KillOnJobClose };
        SetInformationJobObject(handle, ExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<Limits>());
        return handle;
    }

    public static void Add(Process process)
    {
        try
        {
            AssignProcessToJobObject(job, process.Handle);
        }
        catch (InvalidOperationException)
        {
            // it has ended already
        }
    }

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION. The order and types are what Windows expects.</summary>
    [StructLayout(LayoutKind.Sequential)]
    struct Limits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public nuint MinWorkingSet, MaxWorkingSet;
        public uint ActiveProcesses;
        public nuint Affinity;
        public uint Priority, Scheduling;
        public ulong Io1, Io2, Io3, Io4, Io5, Io6;
        public nuint ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern nint CreateJobObject(nint security, string name);

    [DllImport("kernel32.dll")]
    static extern bool SetInformationJobObject(nint job, int kind, ref Limits limits, uint size);

    [DllImport("kernel32.dll")]
    static extern bool AssignProcessToJobObject(nint job, nint process);
}
