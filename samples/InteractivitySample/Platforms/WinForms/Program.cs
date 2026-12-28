namespace InteractivitySample;
internal static class Program
{
    [STAThread]
    private static void Main() => MxuiStartup.Create().Build().RunAsync().GetAwaiter().GetResult();
}
