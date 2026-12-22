using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace HolmiumOS.Drivers.ELF.Runtime;

public static unsafe class SystemCalls
{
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