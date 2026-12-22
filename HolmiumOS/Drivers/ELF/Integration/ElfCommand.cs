using HolmiumOS.Terminal.Commands;
using HolmiumOS.Drivers.ELF.Runtime;

namespace HolmiumOS.Drivers.ELF.Integration;

public sealed class ElfCommand : ICommand
{
    private readonly string _path;

    public string Name => _path;
    public string Description => "ELF64 Dosyası çalıştırır.";

    public ElfCommand(string path)
    {
        _path = path;
    }

    public int Execute(CommandContext context, string[] args)
    {
        try
        {
            return ElfRuntime.Run(_path, context.WorkingDirectory, context.StandardInput, context.StandardOutput, context.StandardError, context.EnvironmentVariables);
        }
        catch (Exception ex)
        {
            context.WriteError($"ELF: {_path}: {ex.Message}\n");
            return 126;
        }
    }
}