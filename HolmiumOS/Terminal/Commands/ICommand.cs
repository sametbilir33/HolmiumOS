namespace HolmiumOS.Terminal.Commands
{
    public interface ICommand
    {
        string Name { get; }
        string Description { get; }
        int Execute(CommandContext context, string[] args);
    }
}