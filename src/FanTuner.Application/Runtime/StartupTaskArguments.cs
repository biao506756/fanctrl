namespace FanTuner.Application.Runtime;

public static class StartupTaskArguments
{
    public static string Build(string executablePath, bool startMinimized)
    {
        var command = $"\"{executablePath}\"";
        if (startMinimized)
            command += " --minimized";

        return command;
    }
}
