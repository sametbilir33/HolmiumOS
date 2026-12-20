using System.Text;
using HolmiumOS.Terminal.Commands;
using HolmiumOS.Drivers.ELF.Runtime;

namespace HolmiumOS.Drivers.ELF.Integration;

public sealed class ElfCommand : ICommand
{
    private readonly string _path;

    public string Name => _path;
    public string Description => "ELF64 dosyasını çalıştırır.";

    public ElfCommand(string path)
    {
        _path = path;
    }

    public int Execute(CommandContext context, string[] args)
    {
        try
        {
            bool resident = args.Any(arg => string.Equals(arg, "--resident", StringComparison.OrdinalIgnoreCase));

            if (!resident)
                return ElfRuntime.Run(_path, context.WorkingDirectory, context.StandardInput, context.StandardOutput, context.StandardError);

            int processId = ElfRuntime.StartResident(_path, context.WorkingDirectory, context.StandardInput, context.StandardOutput, context.StandardError);
            byte[] message = Encoding.UTF8.GetBytes($"ELF resident process started. PID: {processId}\n");
            context.StandardOutput.Write(message, 0, message.Length);
            return 0;
        }
        catch (Exception ex)
        {
            context.WriteError($"ELF: {_path}: {ex.Message}\n");
            return 126;
        }
    }
}