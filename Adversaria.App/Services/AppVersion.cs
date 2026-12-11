using System.Reflection;

namespace Adversaria.App.Services;

/// <summary>The version of the running assembly, used when the app was not installed by Velopack.</summary>
public static class AppVersion
{
    /// <summary>The informational version without any build-metadata suffix, e.g. "1.0.0".</summary>
    public static string Current { get; } =
        Assembly
            .GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";
}
