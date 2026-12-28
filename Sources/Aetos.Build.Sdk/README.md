# Aetos.Build.Sdk

aetos382 の .NET のリポジトリで共有するビルドの設定をまとめた MSBuild SDK。csproj の `Sdk` 属性に書くものではなく、Directory.Build.props から読み込んで、リポジトリのすべてのプロジェクトに既定値を足す。.NET SDK 10 以降で動く。

## 使い方

global.json の `msbuild-sdks` にバージョンを書く。global.json は、リポジトリの直下に置く。

```json
{
  "msbuild-sdks": {
    "Aetos.Build.Sdk": "<バージョン>"
  }
}
```

直下の Directory.Build.props に、次の 1 行を書く。csproj の `Sdk` 属性は変えない。

```xml
<Project>
  <Sdk Name="Aetos.Build.Sdk" />
</Project>
```

Directory.Build.targets の場所を `DirectoryBuildTargetsPath` で変えているリポジトリでも、同じように使える。

直下に Directory.Packages.props を置き、`PackageVersion` を書く。中央管理（`ManagePackageVersionsCentrally`）は SDK が有効にする。

### `CustomAfterMicrosoftCommonTargets` を設定するとき

SDK は、csproj のプロパティを条件にする設定を評価の終わり近くで読み込むために、`CustomAfterMicrosoftCommonTargets` と `CustomAfterMicrosoftCommonCrossTargetingTargets` に自分のファイルを足している。プロジェクトでこれらを設定するときは、上書きせずに追記する。

```xml
<CustomAfterMicrosoftCommonTargets>$(CustomAfterMicrosoftCommonTargets);<ファイル></CustomAfterMicrosoftCommonTargets>
```

上書きすると、SDK はビルドを `AETOSBUILD001` のエラーで止める。

上書きを避けられないときは、`<Sdk>` 要素の代わりに、Directory.Build.props と Directory.Build.targets から別々に読み込む。この書き方なら、上書きしても SDK の設定は効く。

```xml
<!-- Directory.Build.props -->
<Import Project="Sdk.props" Sdk="Aetos.Build.Sdk" />

<!-- Directory.Build.targets -->
<Import Project="Sdk.targets" Sdk="Aetos.Build.Sdk" />
```

## 設定の上書き

- プロパティは、Directory.Build.props の `<Sdk>` 要素の後か、csproj で上書きする。
- アナライザーの設定は、直下の `.globalconfig` か、`.editorconfig` で上書きする。
- SDK が入れるパッケージのバージョンは、Directory.Packages.props で上書きする。

  ```xml
  <GlobalPackageReference Update="Microsoft.NETFramework.ReferenceAssemblies" Version="<バージョン>" />
  ```

## SDK がすること

### すべてのプロジェクト

- 言語とコンパイラー：C# は、使う .NET SDK が対応する最新の正式版（`latest`）、null 許容参照型を有効、暗黙の using を無効、整数のオーバーフローの検査を有効、XML ドキュメントを出力。
- 解析：`AnalysisLevel` を `latest-all`、コード スタイルを、.NET SDK に同梱のアナライザーでビルド時に検査。警告はエラーにしない。
- 出力：直下の `artifacts/` に出力する。
- NuGet：中央管理と推移的な依存の固定を有効にし、推移的な依存も監査する。暗黙のフォールバック フォルダーとライブラリ パックのフォルダーは使わない。
- `IsPackable` を `false`、`Authors` と `Company` を `aetos` にする。
- 環境変数 `CI` が `true` なら `ContinuousIntegrationBuild` を `true` にする。`RestorePackagesWithLockFile` も `true` なら、`RestoreLockedMode` を `true` にする。
- .NET Framework 向けのときは `Microsoft.NETFramework.ReferenceAssemblies` を入れる。

### 条件を満たすプロジェクト

| 条件 | すること |
| --- | --- |
| `CLSCompliant` を設定している | その値で `System.CLSCompliantAttribute` を付ける。 |
| `IsRoslynComponent` が `true` | アナライザーのパッケージ向けの設定にする。`EnforceExtendedAnalyzerRules`、`DevelopmentDependency`、`SuppressDependenciesWhenPacking` を `true`、`IncludeBuildOutput` と `IncludeSymbols` を `false` にする。 |
| `OutputType` が `Exe` か `WinExe`、`MSTest.Sdk` を使っている、`IsPackable` が `true` のどれか | `RestorePackagesWithLockFile` を `true` にして、`packages.lock.json` を使う。ほかのプロジェクトから参照されるだけのプロジェクトのロックファイルは、参照する側の restore では使われないので、有効にしない。サンプルなど、要らないプロジェクトでは `false` にする。 |
| `IsPackable` が `true` | 下の「パッケージ」の設定をする。 |
| `MSTest.Sdk` を使っている | `CS1591`、`CA1515`、`CA1707` を無効にする。`EnableMicrosoftTestingExtensionsGitHubActionsReport` を `true` にして、GitHub Actions にテストの結果を表示する拡張を入れる。表示するには、GitHub Actions でテストを実行するときに `--report-gh` を付ける。 |

どのプロパティも、プロジェクトで設定した値があれば、それを使う。

### パッケージ

- 直下の README.md を同梱する。`PackageReadmeFile` を設定したプロジェクトでは、同梱しない。
- ライセンスを `BSD-2-Clause-Patent` にする。`PackageLicenseFile` を設定したプロジェクトでは、設定しない。
- リポジトリの URL を公開し、`PackageProjectUrl` にも同じ URL を使う。
- シンボル パッケージ（snupkg）を作る。

### コード スタイル

[Aetos.Build.globalconfig](https://github.com/aetos382/msbuild-sdks/blob/main/Sources/Aetos.Build.Sdk/Shared/Aetos.Build.globalconfig) を参照。個別に下げていない診断は、すべて警告になる。

- メソッドとコンストラクターは、式本体にしない。
- プロパティ、インデクサー、演算子、アクセサーは、1 行に収まるなら式本体にしてよい。アクセサーは get と set の形を揃える（この点は検査されない）。

## 互換性

次のものは公開 API として扱う。名前を変えたり消したりするときは、メジャー バージョン（0.x の間はマイナー バージョン）を上げる。

- 上に挙げた、SDK が読むプロパティの名前。リポジトリの直下を表す `AetosBuildRepositoryRoot` を含む。既定値は、プロジェクトから上に向かって最初に global.json が見つかるディレクトリである。
- SDK が前提にするファイルの場所（直下の global.json と README.md）。
- globalconfig の命名スタイルの名前。`.editorconfig` で同じ名前のスタイルを定義すると、SDK の規則まで書き換わる。別の名前を付ける。
