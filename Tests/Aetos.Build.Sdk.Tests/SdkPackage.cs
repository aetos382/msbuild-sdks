using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.Build.Sdk.Tests;

/// <summary>試験の対象にする SDK のパッケージを、テストの始めに 1 度だけ作る。</summary>
[TestClass]
public static class SdkPackage
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    /// <summary>同じバージョンで作り直すと、NuGet のキャッシュに残った前の中身が使われるので、毎回変える。</summary>
    public static string Version { get; } = $"0.0.0-test.{DateTime.UtcNow:yyyyMMddHHmmssfff}";

    public static string Feed { get; } = Path.Combine(RepositoryRoot, "artifacts", "test-feed", Version);

    /// <summary>ユーザーのキャッシュに試験用のパッケージを残さないための、専用のキャッシュ。</summary>
    public static string PackagesDirectory { get; } = Path.Combine(RepositoryRoot, "artifacts", "test-packages");

    /// <summary>このリポジトリの global.json にある MSTest.Sdk のバージョン。</summary>
    public static string MSTestSdkVersion { get; } = ReadMSTestSdkVersion();

    [AssemblyInitialize]
    public static async Task PackAsync(TestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var result = await DotNet.RunAsync(
            dotnetRoot: null,
            Path.Combine(RepositoryRoot, "Sources", "Aetos.Build.Sdk"),
            PackagesDirectory,
            ["pack", "--output", Feed, $"-p:Version={Version}", $"-p:ArtifactsPath={Path.Combine(RepositoryRoot, "artifacts", "test-pack")}"],
            context.CancellationToken);

        Assert.AreEqual(0, result.ExitCode, result.Output);
    }

    private static string ReadMSTestSdkVersion()
    {
        using var globalJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot, "global.json")));
        return globalJson.RootElement.GetProperty("msbuild-sdks").GetProperty("MSTest.Sdk").GetString()!;
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = AppContext.BaseDirectory; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            if (File.Exists(Path.Combine(directory, "msbuild-sdks.slnx")))
            {
                return directory;
            }
        }

        throw new InvalidOperationException("Could not find the root of the repository.");
    }
}
