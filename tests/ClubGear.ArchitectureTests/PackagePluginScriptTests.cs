using System.Diagnostics;
using System.IO.Compression;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// scripts/package-plugin.sh packs a plugin's dependency DLLs next to its own, so a plugin that
/// uses a library (for example QRCoder in Inventar) still finds it at runtime. The contracts
/// assembly stays out: the host provides it. The test builds a throwaway plugin with one
/// dependency and a stand-in contracts project, runs the real script and inspects the ZIP.
/// It returns early where bash, zip, openssl or dotnet are missing.
/// </summary>
public sealed class PackagePluginScriptTests
{
    [Fact]
    public void Package_Contains_Dependencies_But_Not_The_Contracts_Assembly()
    {
        if (!ToolsAvailable("bash", "zip", "openssl", "dotnet"))
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "clubgear-package-script", Guid.NewGuid().ToString("N"));
        var pluginDir = Path.Combine(root, "plugins", "Sample");
        try
        {
            WriteLibrary(Path.Combine(root, "SampleDep"), "SampleDep");
            WriteLibrary(Path.Combine(root, "FakeContracts"), "ClubGear.Plugin.Contracts");
            Directory.CreateDirectory(pluginDir);
            File.WriteAllText(Path.Combine(pluginDir, "Sample.Plugin.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="../../SampleDep/SampleDep.csproj" />
                    <ProjectReference Include="../../FakeContracts/ClubGear.Plugin.Contracts.csproj" />
                  </ItemGroup>
                </Project>
                """);
            File.WriteAllText(Path.Combine(pluginDir, "Plugin.cs"),
                "public static class SamplePlugin { public static string Name => SampleDep.Lib.Name + ClubGear.Plugin.Contracts.Lib.Name; }");
            File.WriteAllText(Path.Combine(pluginDir, "plugin.json"), """{ "key": "sample", "version": "1.0.0" }""");

            var script = Path.Combine(FindRepositoryRoot(), "scripts", "package-plugin.sh");
            var (exitCode, output) = Run("bash", root, script, pluginDir);
            Assert.True(exitCode == 0, output);

            using var zip = ZipFile.OpenRead(Path.Combine(pluginDir, "dist", "Sample-1.0.0.zip"));
            var entries = zip.Entries.Select(entry => entry.FullName).ToArray();
            Assert.Contains("plugin.json", entries);
            Assert.Contains("Sample.Plugin.dll", entries);
            Assert.Contains("SampleDep.dll", entries);
            Assert.DoesNotContain("ClubGear.Plugin.Contracts.dll", entries);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    private static void WriteLibrary(string directory, string assemblyName)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, assemblyName + ".csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(directory, "Lib.cs"),
            $"namespace {assemblyName}; public static class Lib {{ public static string Name => \"{assemblyName}\"; }}");
    }

    private static (int ExitCode, string Output) Run(string fileName, string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Outside CI the script mints a throwaway signing key; in CI it would refuse to.
        startInfo.Environment.Remove("CI");
        // Lingering MSBuild nodes would inherit the output pipes and keep them open forever.
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        startInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        using var process = Process.Start(startInfo)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            process.Kill(entireProcessTree: true);
            return (-1, "package-plugin.sh did not finish within 3 minutes.");
        }

        return (process.ExitCode, stdout.Result + stderr.Result);
    }

    private static bool ToolsAvailable(params string[] tools)
        => tools.All(tool =>
            (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                .Split(Path.PathSeparator)
                .Any(directory => File.Exists(Path.Combine(directory, tool))));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClubGear.csproj")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("ClubGear.csproj not found.");
    }
}
