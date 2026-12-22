using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HolmiumOS.Network;
using HolmiumOS.System;
using CosmosPower = Cosmos.Kernel.System.Power;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class SystemCalls
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static string ReadUtf8(byte* pointer)
    {
        if (pointer == null) throw new ArgumentNullException(nameof(pointer));
        int length = 0;
        while (length < 4096 && pointer[length] != 0) length++;
        if (length == 4096) throw new ArgumentException("String is too long.");
        return Utf8.GetString(new ReadOnlySpan<byte>(pointer, length));
    }

    private static nint CopyText(string value, byte* buffer, nuint capacity)
    {
        byte[] data = Utf8.GetBytes(value + "\0");
        if (buffer == null && capacity != 0) throw new ArgumentNullException(nameof(buffer));
        if (capacity > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(capacity));
        int count = (int)Math.Min((nuint)data.Length, capacity);
        if (count > 0) data.AsSpan(0, count).CopyTo(new Span<byte>(buffer, count));
        return data.Length;
    }

    private static bool IsValidVariableName(string name)
    {
        if (string.IsNullOrEmpty(name) || !((name[0] >= 'A' && name[0] <= 'Z') || (name[0] >= 'a' && name[0] <= 'z') || name[0] == '_')) return false;
        for (int i = 1; i < name.Length; i++) if (!((name[i] >= 'A' && name[i] <= 'Z') || (name[i] >= 'a' && name[i] <= 'z') || (name[i] >= '0' && name[i] <= '9') || name[i] == '_')) return false;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint GetEnv(byte* namePointer, byte* buffer, nuint capacity)
    {
        try
        {
            string name = ReadUtf8(namePointer);
            if (!FilesystemCalls.TryGetEnvironment(name, out string value))
            {
                FilesystemCalls.ClearError();
                return 0;
            }
            nint result = CopyText(value, buffer, capacity);
            FilesystemCalls.ClearError();
            return result;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int SetEnv(byte* namePointer, byte* valuePointer)
    {
        try
        {
            string name = ReadUtf8(namePointer);
            string value = ReadUtf8(valuePointer);
            if (!IsValidVariableName(name)) throw new ArgumentException("Invalid environment variable name.");
            FilesystemCalls.SetEnvironment(name, value);
            FilesystemCalls.ClearError();
            return 0;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nuint Hostname(byte* buffer, nuint capacity)
    {
        try
        {
            nuint result = (nuint)CopyText(HostnameManager.GetHostname(), buffer, capacity);
            FilesystemCalls.ClearError();
            return result;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return 0; }
    }

    private static int RequestPower(int operation)
    {
        try
        {
            if (operation != 0 && operation != 1) throw new ArgumentException("Power operation must be 0 or 1.");
            TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            string action = operation == 1 ? "reboot" : "shutdown";
            Polkit.RequestAuthorization(PolkitActions.Administrator, action + " requires administrator authorization.", granted =>
            {
                try
                {
                    if (!granted) { completion.TrySetResult(false); return; }
                    if (operation == 1) CosmosPower.Reboot();
                    else CosmosPower.Shutdown();
                    completion.TrySetResult(true);
                }
                catch { completion.TrySetResult(false); }
            });
            bool success = completion.Task.GetAwaiter().GetResult();
            if (!success) throw new UnauthorizedAccessException("Power operation was denied or failed.");
            FilesystemCalls.ClearError();
            return 0;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Reboot() => RequestPower(1);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Power(int operation) => RequestPower(operation);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint Info(byte* buffer, nuint capacity)
    {
        try
        {
#if ARCH_ARM64
            string architecture = "aarch64";
#else
            string architecture = "x86_64";
#endif
            string json = JsonSerializer.Serialize(new { os = "HolmiumOS", hostname = HostnameManager.GetHostname(), architecture, kernel = "Cosmos Gen3" });
            nint result = CopyText(json, buffer, capacity);
            FilesystemCalls.ClearError();
            return result;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint Mem(byte* buffer, nuint capacity)
    {
        try
        {
            GCMemoryInfo info = GC.GetGCMemoryInfo();
            string json = JsonSerializer.Serialize(new { total = info.TotalAvailableMemoryBytes, used = info.MemoryLoadBytes, free = Math.Max(0, info.TotalAvailableMemoryBytes - info.MemoryLoadBytes), heapUsed = GC.GetTotalMemory(false), heapCommitted = info.TotalCommittedBytes, heapSize = info.HeapSizeBytes, fragmented = info.FragmentedBytes });
            nint result = CopyText(json, buffer, capacity);
            FilesystemCalls.ClearError();
            return result;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static nint Net(byte* buffer, nuint capacity)
    {
        try
        {
            bool connected = NetworkManager.IsConnected;
            string json = JsonSerializer.Serialize(new { connected, localIp = connected ? NetworkManager.LocalIp : "N/A", gateway = connected ? NetworkManager.GatewayIp : "N/A", dns = NetworkManager.DnsServerIp });
            nint result = CopyText(json, buffer, capacity);
            FilesystemCalls.ClearError();
            return result;
        }
        catch (Exception ex) { FilesystemCalls.SetError(ex); return -1; }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static long Time()
    {
        try
        {
            FilesystemCalls.ClearError();
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        catch (Exception ex)
        {
            FilesystemCalls.SetError(ex);
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static long Uptime()
    {
        try
        {
            long boot = global::HolmiumOS.Kernel.BootTimestamp;
            if (boot == 0) throw new InvalidOperationException("Boot timestamp unavailable.");

            FilesystemCalls.ClearError();
            return (long)Stopwatch.GetElapsedTime(boot).TotalMilliseconds;
        }
        catch (Exception ex)
        {
            FilesystemCalls.SetError(ex);
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Sleep(long milliseconds)
    {
        try
        {
            if (milliseconds < 0 || milliseconds > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(milliseconds));

            Thread.Sleep((int)milliseconds);
            FilesystemCalls.ClearError();
            return 0;
        }
        catch (Exception ex)
        {
            FilesystemCalls.SetError(ex);
            return -1;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Random(byte* buffer, nuint length)
    {
        try
        {
            if ((buffer == null && length != 0) || length > int.MaxValue)
                throw new ArgumentException("Invalid buffer.");

            if (length > 0)
                RandomNumberGenerator.Fill(new Span<byte>(buffer, (int)length));

            FilesystemCalls.ClearError();
            return 0;
        }
        catch (Exception ex)
        {
            FilesystemCalls.SetError(ex);
            return -1;
        }
    }
}