namespace GuiPreview;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 0) args = new[] { "--demo" };
        Aorus15GThermal.Program.Main(args);
    }
}
