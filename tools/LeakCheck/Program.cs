using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>The entry point. It reads the environment once and hands everything to <see cref="Cli"/>.</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        using var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return Cli.Run(
            args,
            stdin,
            Console.Out,
            Console.Error,
            Environment.GetEnvironmentVariable("CB_GUARD_EDITS"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }
}
