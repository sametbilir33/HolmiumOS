using System.Runtime.InteropServices;
using HolmiumOS.Drivers.ELF.Loading;
using HolmiumOS.Drivers.ELF.Runtime;
using HolmiumOS.Terminal;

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
    private readonly EnvironmentVariables _environmentVariables;

    public int ProcessId { get; }
    public bool IsDisposed => _disposed;
    public int ExitCode { get; private set; }

    internal ElfProcess(int processId, ElfMemory memory, Stream stdin, Stream stdout, Stream stderr, string workingDirectory, EnvironmentVariables environmentVariables)
    {
        ProcessId = processId;
        _memory = memory ?? throw new ArgumentNullException(nameof(memory));
        _stdin = stdin ?? throw new ArgumentNullException(nameof(stdin));
        _stdout = stdout ?? throw new ArgumentNullException(nameof(stdout));
        _stderr = stderr ?? throw new ArgumentNullException(nameof(stderr));
        _workingDirectory = workingDirectory ?? "/";
        _environmentVariables = environmentVariables ?? throw new ArgumentNullException(nameof(environmentVariables));
    }

    public int Start()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ElfProcess));
        if (_sessionStarted) throw new InvalidOperationException("ELF process has already started.");

        _api = ElfSyscalls.CreateApiTable();

        try
        {
            ElfSyscalls.Begin(_stdin, _stdout, _stderr, _workingDirectory, _environmentVariables);
            _sessionStarted = true;

            var entry = (delegate* unmanaged[Cdecl]<void**, int>)_memory.EntryPoint;
            int result = entry(_api);

            ExitCode = ElfSyscalls.ExitRequested ? ElfSyscalls.ExitCode : result;
            return ExitCode;
        }
        finally
        {
            Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;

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