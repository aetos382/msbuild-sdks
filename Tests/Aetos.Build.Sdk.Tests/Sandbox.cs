using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.Build.Sdk.Tests;

/// <summary>SDK を読み込む、使い捨てのリポジトリ。</summary>
internal sealed class Sandbox : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("aetos-build-sdk-").FullName;

    private readonly CancellationToken _cancellationToken;

    /// <param name="cancellationToken">dotnet コマンドの実行を取り消すトークン。</param>
    /// <param name="separateImports">
    /// <see langword="true"/> なら、Sdk.props と Sdk.targets を別々に読み込む。
    /// <see langword="false"/> なら、<c>&lt;Sdk&gt;</c> 要素の 1 行で読み込む。
    /// </param>
    public Sandbox(CancellationToken cancellationToken, bool separateImports = false)
    {
        this._cancellationToken = cancellationToken;

        this.Write(
            "global.json",
            $$"""{ "msbuild-sdks": { "Aetos.Build.Sdk": "{{SdkPackage.Version}}", "MSTest.Sdk": "{{SdkPackage.MSTestSdkVersion}}" } }""");
        this.Write(
            "NuGet.config",
            $"""
            <configuration>
              <packageSources>
                <clear />
                <add key="local" value="{SdkPackage.Feed}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
            </configuration>
            """);
        this.Write("Directory.Packages.props", "<Project />");
        this.Write("README.md", "# sandbox");

        if (separateImports)
        {
            this.Write("Directory.Build.props", """<Project><Import Project="Sdk.props" Sdk="Aetos.Build.Sdk" /></Project>""");
            this.Write("Directory.Build.targets", """<Project><Import Project="Sdk.targets" Sdk="Aetos.Build.Sdk" /></Project>""");
        }
        else
        {
            this.Write("Directory.Build.props", """<Project><Sdk Name="Aetos.Build.Sdk" /></Project>""");
        }
    }

    public string GetPath(string relativePath)
    {
        return Path.Combine(this._root, relativePath);
    }

    public void Write(string relativePath, string content)
    {
        var path = this.GetPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content + "\n");
    }

    public void WriteProject(string relativePath, string properties, string sdk = "Microsoft.NET.Sdk")
    {
        this.Write(relativePath, $"""<Project Sdk="{sdk}"><PropertyGroup>{properties}</PropertyGroup></Project>""");
    }

    public Task<CommandResult> RunAsync(params string[] arguments)
    {
        return DotNet.RunAsync(DotNet.TargetRoot, this._root, SdkPackage.PackagesDirectory, arguments, this._cancellationToken);
    }

    /// <summary>プロジェクトを評価して、プロパティの値を得る。</summary>
    public async Task<string> GetPropertyAsync(
        string project,
        string property,
        params string[] arguments)
    {
        var result = await this.RunAsync(["msbuild", project, $"-getProperty:{property}", .. arguments]);
        Assert.AreEqual(0, result.ExitCode, result.Output);
        return result.Output.Trim();
    }

    public void Dispose()
    {
        Directory.Delete(this._root, recursive: true);
    }
}
