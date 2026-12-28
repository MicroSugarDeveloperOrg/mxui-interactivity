using InteractivitySample.ViewModels;
using InteractivitySample.Views;
using MicroSugar.Mxui;

namespace InteractivitySample;

/// <summary>
/// Scripted run of the sample (set MXUI_INTERACTIVITY_SELFTEST to a log file path): checks that the
/// Loaded event command ran through the markup binding, then types into the text box and checks the
/// TextChanged command received the bound parameter. Each step waits so the screen can be captured,
/// then the application exits with code 0 on success.
/// </summary>
internal static class SelfTest
{
    public static void StartIfRequested(MainView view)
    {
        var logPath = Environment.GetEnvironmentVariable("MXUI_INTERACTIVITY_SELFTEST");
        if (string.IsNullOrEmpty(logPath)) return;
        _ = Task.Run(() => RunAsync(view, logPath));
    }

    private static async Task RunAsync(MainView view, string logPath)
    {
        var log = new List<string>();
        var passed = true;
        void Log(string line)
        {
            lock (log) { log.Add($"{DateTime.Now:HH:mm:ss.fff} {line}"); File.WriteAllLines(logPath, log); }
        }
        void Check(bool condition, string what) { passed &= condition; Log($"{(condition ? "PASS" : "FAIL")} {what}"); }
        try
        {
            // The view is created before its window has a native handle; wait for the window to show.
            await Task.Delay(2500);
            var ui = MxuiApplication.SharedApplication.Dispatcher;
            var model = (MainViewModel)(await ui.InvokeAsync(() => view.DataContext))!;
            var loaded = await ui.InvokeAsync(() => model.LoadedText);
            Check(loaded == "Loaded command ran 1 time(s)", $"Loaded event command: {loaded}");

            await ui.InvokeAsync(() => view.Input.Text = "M400");
            await Task.Delay(1000);
            var echo = await ui.InvokeAsync(() => model.EchoText);
            Check(echo == "TextChanged command received: M400", $"TextChanged command with ElementName parameter: {echo}");
        }
        catch (Exception error) { Check(false, "unexpected exception: " + error); }
        Log(passed ? "ALL PASSED" : "FAILED");
        await Task.Delay(1000);
        Environment.Exit(passed ? 0 : 1);
    }
}
