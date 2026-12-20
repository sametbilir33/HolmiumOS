using System.Runtime.InteropServices;
using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Runtime;

namespace HolmiumOS.Drivers.ELF.Execution;

public sealed unsafe class ElfProcess : IDisposable
{
    private readonly ElfMemory _memory;
    private readonly Stream _stdin;
    private readonly Stream _stdout;
    private readonly Stream _stderr;
    private readonly string _workingDirectory;
    private void** _api;
    private bool _sessionStarted;
    private bool _disposed;

    public int ProcessId { get; }
    public bool IsResident { get; private set; }
    public bool IsDisposed => _disposed;
    public int ExitCode { get; private set; }

    internal ElfProcess(int processId, ElfMemory memory, Stream stdin, Stream stdout, Stream stderr, string workingDirectory)
    {
        ProcessId = processId;
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _stdin = stdin ?? throw new ArgumentNullException(nameof(stdin));
        _stdout = stdout ?? throw new ArgumentNullException(nameof(stdout));
        _stderr = stderr ?? throw new ArgumentNullException(nameof(stderr));
        _workingDirectory = workingDirectory ?? "/";
    }

    public int Start(bool resident)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ElfProcess));
        if (_sessionStarted) throw new InvalidOperationException("ELF process has already started.");

        _api = ElfSyscalls.CreateApiTable();

        try
        {
            ElfSyscalls.Begin(_stdin, _stdout, _stderr, _workingDirectory);
            _sessionStarted = true;

            var entry = (delegate* unmanaged[Cdecl]<void**, int>)_memory.EntryPoint;
            int result = entry(_api);

            ExitCode = ElfSyscalls.ExitRequested ? ElfSyscalls.ExitCode : result;

            if (resident && !ElfSyscalls.ExitRequested)
            {
                IsResident = true;
                return ExitCode;
            }

            Dispose();
            return ExitCode;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        IsResident = false;

        if (_sessionStarted)
        {
            ElfSyscalls.End();
            _sessionStarted = false;
        }

        if (_api != null)
        {
            NativeMemory.Free(_api);
            _api = null;
        }

        _memory.Dispose();
    }
}