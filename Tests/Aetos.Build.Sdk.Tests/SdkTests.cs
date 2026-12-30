using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.Build.Sdk.Tests;

[TestClass]
public sealed class SdkTests(TestContext context)
{
    private const string Net = "<TargetFramework>net10.0</TargetFramework>";

    private const string Resx = """
        <root>
          <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
          <resheader name="version"><value>2.0</value></resheader>
          <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms</value></resheader>
          <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms</value></resheader>
          <data name="A" xml:space="preserve"><value>a</value></data>
        </root>
        """;

    private readonly CancellationToken _cancellationToken = context.CancellationToken;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task IsRoslynComponentがtrueのとき_評価すると_アナライザーのパッケージ向けの設定になる(bool separateImports)
    {
        using var sandbox = new Sandbox(this._cancellationToken, separateImports);
        sandbox.WriteProject("App/App.csproj", Net + "<IsRoslynComponent>true</IsRoslynComponent>");

        Assert.AreEqual("true", await sandbox.GetPropertyAsync("App", "EnforceExtendedAnalyzerRules"));
    }

    [TestMethod]
    public async Task プロジェクトでプロパティを設定したとき_評価すると_SDKの値より優先される()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net + "<IsRoslynComponent>true</IsRoslynComponent><IncludeBuildOutput>true</IncludeBuildOutput><LangVersion>preview</LangVersion>");

        var output = await sandbox.GetPropertyAsync("App", "IncludeBuildOutput,LangVersion");

        Assert.Contains("\"IncludeBuildOutput\": \"true\"", output);
        Assert.Contains("\"LangVersion\": \"preview\"", output);
    }

    [TestMethod]
    public async Task Sdk要素で読み込みCustomAfterを上書きしたとき_ビルドすると_AETOSBUILD001で失敗する()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net + "<CustomAfterMicrosoftCommonTargets>Own.targets</CustomAfterMicrosoftCommonTargets>");

        var result = await sandbox.RunAsync("build", "App");

        Assert.AreNotEqual(0, result.ExitCode, result.Output);
        Assert.Contains("AETOSBUILD001", result.Output);
    }

    [TestMethod]
    [DataRow(false, "$(CustomAfterMicrosoftCommonTargets);$(MSBuildProjectDirectory)/Own.targets", DisplayName = "Sdk 要素で読み込み、追記したとき")]
    [DataRow(true, "$(MSBuildProjectDirectory)/Own.targets", DisplayName = "別々に読み込み、上書きしたとき")]
    public async Task 取り決めに沿ってCustomAfterを設定したとき_評価すると_SDKとプロジェクトの両方の設定が効く(bool separateImports, string value)
    {
        using var sandbox = new Sandbox(this._cancellationToken, separateImports);
        sandbox.WriteProject("App/App.csproj", Net + $"<IsRoslynComponent>true</IsRoslynComponent><CustomAfterMicrosoftCommonTargets>{value}</CustomAfterMicrosoftCommonTargets>");
        sandbox.Write("App/Own.targets", "<Project><PropertyGroup><Own>own</Own></PropertyGroup></Project>");

        var output = await sandbox.GetPropertyAsync("App", "EnforceExtendedAnalyzerRules,Own");

        Assert.Contains("\"EnforceExtendedAnalyzerRules\": \"true\"", output);
        Assert.Contains("\"Own\": \"own\"", output);
    }

    [TestMethod]
    [DataRow("<TargetFramework>net10.0</TargetFramework>")]
    [DataRow("<TargetFrameworks>net10.0;netstandard2.0</TargetFrameworks>")]
    public async Task DirectoryBuildTargetsPathを先に設定したとき_評価すると_csprojのプロパティを条件にする設定が効く(string targetFramework)
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.Write(
            "Directory.Build.props",
            """
            <Project>
              <Sdk Name="Aetos.Build.Sdk" />
              <PropertyGroup>
                <DirectoryBuildTargetsPath>$(MSBuildThisFileDirectory)eng/Own.targets</DirectoryBuildTargetsPath>
              </PropertyGroup>
            </Project>
            """);
        sandbox.Write("eng/Own.targets", "<Project />");
        sandbox.WriteProject("Lib/Lib.csproj", targetFramework + "<IsPackable>true</IsPackable>");

        Assert.AreEqual("README.md", await sandbox.GetPropertyAsync("Lib", "PackageReadmeFile"));
    }

    [TestMethod]
    public async Task 下位のDirectoryBuildPropsが直下のものを読み込むとき_評価すると_出力先は直下のartifactsになる()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.Write("Tests/Directory.Build.props", """<Project><Import Project="../Directory.Build.props" /></Project>""");
        sandbox.WriteProject("Tests/App/App.csproj", Net);

        Assert.AreEqual(sandbox.GetPath("artifacts"), await sandbox.GetPropertyAsync("Tests/App", "ArtifactsPath"));
    }

    [TestMethod]
    [DataRow("<OutputType>Exe</OutputType>", "Microsoft.NET.Sdk", "true", DisplayName = "実行ファイルのとき、有効になる")]
    [DataRow("<OutputType>WinExe</OutputType>", "Microsoft.NET.Sdk", "true", DisplayName = "ウィンドウを持つ実行ファイルのとき、有効になる")]
    [DataRow("", "MSTest.Sdk", "true", DisplayName = "MSTest のプロジェクトのとき、有効になる")]
    [DataRow("<IsPackable>true</IsPackable>", "Microsoft.NET.Sdk", "true", DisplayName = "パッケージにするとき、有効になる")]
    [DataRow("", "Microsoft.NET.Sdk", "", DisplayName = "参照されるだけのライブラリのとき、有効にならない")]
    [DataRow("<OutputType>Exe</OutputType><RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>", "Microsoft.NET.Sdk", "false", DisplayName = "プロジェクトで false にしたとき、有効にならない")]
    public async Task プロジェクトの種類に応じて_評価すると_ロックファイルを使うかが決まる(string properties, string sdk, string expected)
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net + properties, sdk);

        Assert.AreEqual(expected, await sandbox.GetPropertyAsync("App", "RestorePackagesWithLockFile"));
    }

    [TestMethod]
    [DataRow("<TargetFramework>net8.0</TargetFramework>", "Microsoft.NET.Sdk", "true", DisplayName = "net8.0 以降のライブラリのとき、true になる")]
    [DataRow("<TargetFramework>netstandard2.0</TargetFramework>", "Microsoft.NET.Sdk", "", DisplayName = "net8.0 より前のライブラリのとき、設定されない")]
    [DataRow(Net + "<OutputType>Exe</OutputType>", "Microsoft.NET.Sdk", "", DisplayName = "実行ファイルのとき、設定されない")]
    [DataRow(Net, "MSTest.Sdk", "", DisplayName = "MSTest のプロジェクトのとき、設定されない")]
    [DataRow(Net + "<IsAotCompatible>false</IsAotCompatible>", "Microsoft.NET.Sdk", "false", DisplayName = "プロジェクトで false にしたとき、false のままになる")]
    public async Task プロジェクトの種類とTFMに応じて_評価すると_IsAotCompatibleが決まる(string properties, string sdk, string expected)
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", properties, sdk);

        Assert.AreEqual(expected, await sandbox.GetPropertyAsync("App", "IsAotCompatible"));
    }

    [TestMethod]
    public async Task ロックファイルを使うとき_CIで評価すると_RestoreLockedModeがtrueになる()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net + "<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>");

        Assert.AreEqual("true", await sandbox.GetPropertyAsync("App", "RestoreLockedMode", "-p:CI=true"));
        Assert.AreEqual("", await sandbox.GetPropertyAsync("App", "RestoreLockedMode"));
    }

    [TestMethod]
    public async Task IsRoslynComponentがtrueのとき_packすると_libのないアナライザーのパッケージになる()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("Ana/Ana.csproj", "<TargetFramework>netstandard2.0</TargetFramework><IsRoslynComponent>true</IsRoslynComponent><IsPackable>true</IsPackable>");
        sandbox.Write("Ana/Strings.resx", Resx);
        sandbox.Write("Ana/Strings.ja.resx", Resx);

        var (entries, nuspec) = await this.PackAsync(sandbox, "Ana");

        Assert.Contains("analyzers/dotnet/cs/Ana.dll", entries);
        Assert.Contains("analyzers/dotnet/cs/ja/Ana.resources.dll", entries);

        Assert.IsFalse(entries.Any(static x => x.StartsWith("lib/", StringComparison.Ordinal)), string.Join('\n', entries));
        Assert.Contains("<developmentDependency>true</developmentDependency>", nuspec);
    }

    /// <summary>複数の TFM を持つプロジェクトの pack は外側のビルドで動き、単一の TFM とは別の経路で SDK の設定を読み込む。</summary>
    [TestMethod]
    [DataRow("<TargetFramework>net10.0</TargetFramework>")]
    [DataRow("<TargetFrameworks>net10.0;net472</TargetFrameworks>")]
    public async Task IsPackableがtrueのとき_packすると_直下のREADMEとライセンスが入る(string targetFramework)
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("Lib/Lib.csproj", targetFramework + "<IsPackable>true</IsPackable>");

        var (entries, nuspec) = await this.PackAsync(sandbox, "Lib");

        Assert.Contains("README.md", entries);
        Assert.Contains("<readme>README.md</readme>", nuspec);
        Assert.Contains("<license type=\"expression\">BSD-2-Clause-Patent</license>", nuspec);
        Assert.IsTrue(File.Exists(sandbox.GetPath("artifacts/package/release/Lib.1.0.0.snupkg")));
    }

    [TestMethod]
    public async Task PackageReadmeFileを設定したとき_packすると_直下のREADMEは入らない()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.Write(
            "Lib/Lib.csproj",
            $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>{Net}<IsPackable>true</IsPackable><PackageReadmeFile>OWN.md</PackageReadmeFile></PropertyGroup>
              <ItemGroup><None Include="OWN.md" Pack="true" PackagePath="/" /></ItemGroup>
            </Project>
            """);
        sandbox.Write("Lib/OWN.md", "# own");

        var (entries, _) = await this.PackAsync(sandbox, "Lib");

        Assert.Contains("OWN.md", entries);
        Assert.DoesNotContain("README.md", entries);
    }

    [TestMethod]
    public async Task 式本体のメンバーがあるとき_ビルドすると_メソッドとコンストラクターだけが警告になる()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net);
        sandbox.Write(
            "App/Counter.cs",
            """
            namespace App;

            internal sealed class Counter
            {
                private int _value;

                public Counter() => this._value = 1;

                public int Next => this._value + 1;

                public int Value
                {
                    get { return this._value; }
                    set
                    {
                        this._value = value;
                        this._value++;
                    }
                }

                public int Get() => this._value;
            }
            """);

        var result = await sandbox.RunAsync("build", "App");

        Assert.AreEqual(0, result.ExitCode, result.Output);
        Assert.Contains("warning IDE0021", result.Output);
        Assert.Contains("warning IDE0022", result.Output);
        Assert.DoesNotContain("IDE0025", result.Output);
        Assert.DoesNotContain("IDE0027", result.Output);
    }

    [TestMethod]
    public async Task 直下のglobalconfigで規則を無効にしたとき_ビルドすると_SDKの設定より優先される()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("App/App.csproj", Net);
        sandbox.Write(".globalconfig", "is_global = true\ndotnet_diagnostic.IDE0022.severity = none");
        sandbox.Write("App/C.cs", "namespace App;\n\ninternal static class C\n{\n    public static int Get() => 1;\n}");

        var result = await sandbox.RunAsync("build", "App");

        Assert.AreEqual(0, result.ExitCode, result.Output);
        Assert.DoesNotContain("IDE0022", result.Output);
    }

    [TestMethod]
    public async Task MSTestのプロジェクトのとき_ビルドすると_テストで無効にした規則の警告が出ない()
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("T/T.csproj", Net, "MSTest.Sdk");
        sandbox.Write("T/T.cs", "using System.Threading.Tasks;\n\nusing Microsoft.VisualStudio.TestTools.UnitTesting;\n\nnamespace T;\n\n[TestClass]\npublic sealed class 計算\n{\n    [TestMethod]\n    public async Task 前提_結果()\n    {\n        await Task.Delay(1);\n    }\n}");

        var result = await sandbox.RunAsync("build", "T");

        Assert.AreEqual(0, result.ExitCode, result.Output);
        foreach (var id in new[] { "CS1591", "CA1515", "CA1707", "CA2007" })
        {
            Assert.DoesNotContain(id, result.Output);
        }
    }

    [TestMethod]
    [DataRow("", true, DisplayName = "プロジェクトで何も設定しないとき、拡張を参照する")]
    [DataRow("<EnableMicrosoftTestingExtensionsGitHubActionsReport>false</EnableMicrosoftTestingExtensionsGitHubActionsReport>", false, DisplayName = "プロジェクトで false にしたとき、拡張を参照しない")]
    public async Task MSTestのプロジェクトのとき_評価すると_GitHubActionsの拡張の参照がプロジェクトの設定に従う(string properties, bool expected)
    {
        using var sandbox = new Sandbox(this._cancellationToken);
        sandbox.WriteProject("T/T.csproj", Net + properties, "MSTest.Sdk");

        var result = await sandbox.RunAsync("msbuild", "T", "-getItem:PackageReference");

        Assert.AreEqual(0, result.ExitCode, result.Output);
        Assert.AreEqual(expected, result.Output.Contains("\"Microsoft.Testing.Extensions.GitHubActionsReport\"", StringComparison.Ordinal), result.Output);
    }

    private async Task<(string[] Entries, string Nuspec)> PackAsync(Sandbox sandbox, string project)
    {
        sandbox.Write($"{project}/C.cs", $"namespace {project};\n\ninternal static class C;");

        var result = await sandbox.RunAsync("pack", project);
        Assert.AreEqual(0, result.ExitCode, result.Output);

        await using var package = await ZipFile.OpenReadAsync(sandbox.GetPath($"artifacts/package/release/{project}.1.0.0.nupkg"), this._cancellationToken);
        await using var nuspec = await package.GetEntry($"{project}.nuspec")!.OpenAsync(this._cancellationToken);
        using var reader = new StreamReader(nuspec);

        return ([.. package.Entries.Select(static x => x.FullName)], await reader.ReadToEndAsync(this._cancellationToken));
    }
}
