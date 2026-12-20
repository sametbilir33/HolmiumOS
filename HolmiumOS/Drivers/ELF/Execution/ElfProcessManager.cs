using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Runtime;

namespace HolmiumOS.Drivers.ELF.Execution;

public static class ElfProcessManager
{
    private static readonly List<ElfProcess> Processes = new();
    private static int _nextProcessId = 1;

    public static IReadOnlyList<ElfProcess> GetProcesses() => Processes;

    public static int StartResident(ElfMemory memory, Stream stdin, Stream stdout, Stream stderr, string workingDirectory)
    {
        if (Processes.Count > 0)
            throw new InvalidOperationException("A resident ELF process is already active.");

        int processId = _nextProcessId++;
        ElfProcess process = new(processId, memory, stdin, stdout, stderr, workingDirectory);
        Processes.Add(process);

        try
        {
            process.Start(true);

            if (process.IsDisposed)
                Processes.Remove(process);

            return processId;
        }
        catch
        {
            Processes.Remove(process);
            process.Dispose();
            throw;
        }
    }

    public static bool Stop(int processId)
    {
        for (int i = 0; i < Processes.Count; i++)
        {
            if (Processes[i].ProcessId != processId) continue;

            Processes[i].Dispose();
            Processes.RemoveAt(i);
            return true;
        }

        return false;
    }

    public static void Update()
    {
        if (!ElfSyscalls.ExitRequested) return;

        for (int i = Processes.Count - 1; i >= 0; i--)
        {
            Processes[i].Dispose();
            Processes.RemoveAt(i);
        }
    }

    public static void StopAll()
    {
        for (int i = Processes.Count - 1; i >= 0; i--)
        {
            Processes[i].Dispose();
            Processes.RemoveAt(i);
        }
    }
}