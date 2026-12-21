namespace OkfTodo.InstalledContractTests;

public enum DesktopGuiMode
{
    Smoke,
    Fast,
    Watch
}

internal static class DesktopGuiTestSettings
{
    public const string ModeVariable = "OKF_TODO_GUI_MODE";
    public const string StepDelayMsVariable = "OKF_TODO_GUI_DELAY_MS";

    public static DesktopGuiMode ResolveMode()
    {
        var raw = Environment.GetEnvironmentVariable(ModeVariable)?.Trim();
        if (string.IsNullOrWhiteSpace(raw) || raw.Equals("Smoke", StringComparison.OrdinalIgnoreCase))
        {
            return DesktopGuiMode.Smoke;
        }

        if (raw.Equals("Fast", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("FullGui", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Full", StringComparison.OrdinalIgnoreCase))
        {
            return DesktopGuiMode.Fast;
        }

        if (raw.Equals("Watch", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Human", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Slow", StringComparison.OrdinalIgnoreCase))
        {
            return DesktopGuiMode.Watch;
        }

        throw new InvalidOperationException(
            $"Unsupported {ModeVariable} value '{raw}'. Expected 'Smoke', 'Fast', or 'Watch'.");
    }

    public static int ResolveWatchStepDelayMs()
    {
        var raw = Environment.GetEnvironmentVariable(StepDelayMsVariable)?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 550;
        }

        if (int.TryParse(raw, out var parsed) && parsed >= 0 && parsed <= 10_000)
        {
            return parsed;
        }

        throw new InvalidOperationException(
            $"Unsupported {StepDelayMsVariable} value '{raw}'. Expected an integer between 0 and 10000.");
    }
}

public sealed class GuiShowcaseFactAttribute : FactAttribute
{
    public GuiShowcaseFactAttribute()
    {
        var raw = Environment.GetEnvironmentVariable(DesktopGuiTestSettings.ModeVariable)?.Trim();
        if (string.IsNullOrWhiteSpace(raw) || raw.Equals("Smoke", StringComparison.OrdinalIgnoreCase))
        {
            Skip = $"Interactive full-GUI showcase is opt-in. Set {DesktopGuiTestSettings.ModeVariable}=Fast or Watch " +
                   "(or pass -FullGui / -Watch to tools\\run-installed-contract-tests.ps1).";
        }
    }
}
