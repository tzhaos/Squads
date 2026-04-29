using Squads.Core.Contracts;

namespace Squads.Core.Hooks.Infrastructure;

internal static class TerminalInfoProvider
{
    public static HookTerminalInfo GetCurrent()
    {
        return new HookTerminalInfo(
            SessionName: Environment.GetEnvironmentVariable("WT_PROFILE_ID"),
            WindowsTerminalSession: Environment.GetEnvironmentVariable("WT_SESSION"),
            TerminalProgram: Environment.GetEnvironmentVariable("TERM_PROGRAM"),
            IsInputRedirected: Console.IsInputRedirected,
            IsOutputRedirected: Console.IsOutputRedirected);
    }
}
