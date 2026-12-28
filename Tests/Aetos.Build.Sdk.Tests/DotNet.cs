using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Aetos.Build.Sdk.Tests;

internal sealed record CommandResult(int ExitCode, string Output);

/// <summary>
/// 試験の対象にする .NET SDK の dotnet コマンドを実行する。
/// 環境変数 <c>AETOS_BUILD_SDK_TESTS_DOTNET_ROOT</c> で、テスト自体を動かすものとは別の .NET SDK を指定できる。
/// </summary>
internal static class DotNet
{
    public static string? TargetRoot { get; } = Environment.GetEnvironmentVariable("AETOS_BUILD_SDK_TESTS_DOTNET_ROOT");

    public static async Task<CommandResult> RunAsync(
        string? dotnetRoot,
        string workingDirectory,
        string packagesDirectory,
        string[] arguments,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(string.IsNullOrEmpty(dotnetRoot) ? "dotnet" : Path.Combine(dotnetRoot, "dotnet"))
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var environment = startInfo.Environment;

        // dotnet test が子プロセスに渡す変数が残っていると、別の .NET SDK の MSBuild が使われる。
        foreach (var name in new[] { "MSBuildSDKsPath", "MSBuildExtensionsPath", "MSBUILD_EXE_PATH", "MSBuildLoadMicrosoftTargetsReadOnly", "DOTNET_HOST_PATH", "CI" })
        {
            environment.Remove(name);
        }

        if (!string.IsNullOrEmpty(dotnetRoot))
        {
            environment["DOTNET_ROOT"] = dotnetRoot;
        }

        environment["NUGET_PACKAGES"] = packagesDirectory;
        environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start dotnet.");

        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            return new CommandResult(
                process.ExitCode,
                await output + await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }
}
