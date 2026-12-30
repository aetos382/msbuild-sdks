# Aetos.Build.Sdk

An MSBuild SDK that provides the build settings shared by the .NET repositories of aetos382. It is not meant for the `Sdk` attribute of a csproj. Instead, import it from Directory.Build.props to add defaults to every project in the repository. It works with .NET SDK 10 or later.

## Usage

Specify the version in `msbuild-sdks` in global.json. Place global.json in the root of the repository.

```json
{
  "msbuild-sdks": {
    "Aetos.Build.Sdk": "<version>"
  }
}
```

Add the following line to Directory.Build.props in the root. Do not change the `Sdk` attribute of the csproj files.

```xml
<Project>
  <Sdk Name="Aetos.Build.Sdk" />
</Project>
```

Repositories that change the location of Directory.Build.targets with `DirectoryBuildTargetsPath` can use the SDK in the same way.

Place Directory.Packages.props in the root and write the `PackageVersion` items there. The SDK enables central package management (`ManagePackageVersionsCentrally`).

### Setting `CustomAfterMicrosoftCommonTargets`

To import the settings that are conditional on csproj properties near the end of evaluation, the SDK adds its own file to `CustomAfterMicrosoftCommonTargets` and `CustomAfterMicrosoftCommonCrossTargetingTargets`. When you set these properties in a project, append to them instead of overwriting them.

```xml
<CustomAfterMicrosoftCommonTargets>$(CustomAfterMicrosoftCommonTargets);<file></CustomAfterMicrosoftCommonTargets>
```

If they are overwritten, the SDK stops the build with the `AETOSBUILD001` error.

If you cannot avoid overwriting them, import the SDK separately from Directory.Build.props and Directory.Build.targets instead of using the `<Sdk>` element. This way, the SDK settings take effect even if the properties are overwritten.

```xml
<!-- Directory.Build.props -->
<Import Project="Sdk.props" Sdk="Aetos.Build.Sdk" />

<!-- Directory.Build.targets -->
<Import Project="Sdk.targets" Sdk="Aetos.Build.Sdk" />
```

## Overriding settings

- Override properties after the `<Sdk>` element in Directory.Build.props, or in the csproj.
- Override analyzer settings in `.globalconfig` in the root, or in `.editorconfig`.
- Override the versions of the packages that the SDK adds in Directory.Packages.props.

  ```xml
  <GlobalPackageReference Update="Microsoft.NETFramework.ReferenceAssemblies" Version="<version>" />
  ```

## What the SDK does

### All projects

- Language and compiler: Uses the latest released version of C# that the .NET SDK in use supports (`latest`), enables nullable reference types, disables implicit usings, enables integer overflow checking, and outputs XML documentation.
- Analysis: Sets `AnalysisLevel` to `latest-all`, and checks code style at build time with the analyzers included in the .NET SDK. Warnings are not treated as errors.
- Output: Writes the output to `artifacts/` in the root.
- NuGet: Enables central package management and transitive pinning, and audits transitive dependencies as well. The implicit fallback folder and the library packs folder are not used.
- Sets `IsPackable` to `false`, and `Authors` and `Company` to `aetos`.
- If the environment variable `CI` is `true`, sets `ContinuousIntegrationBuild` to `true`. If `RestorePackagesWithLockFile` is also `true`, sets `RestoreLockedMode` to `true`.
- Adds `Microsoft.NETFramework.ReferenceAssemblies` when targeting .NET Framework.

### Projects that meet a condition

| Condition | What the SDK does |
| --- | --- |
| `OutputType` is `Library`, and the target framework is net8.0 or later | Sets `IsAotCompatible` to `true`. This marks the assembly as trimmable and enables the trimming and AOT analyzers. Set it to `false` in projects that do not support trimming or AOT. |
| `CLSCompliant` is set | Adds `System.CLSCompliantAttribute` with that value. |
| `IsRoslynComponent` is `true` | Applies settings for analyzer packages. Sets `EnforceExtendedAnalyzerRules`, `DevelopmentDependency`, and `SuppressDependenciesWhenPacking` to `true`, and `IncludeBuildOutput` and `IncludeSymbols` to `false`. If `IsPackable` is also `true`, adds the assembly and its satellite assemblies to `analyzers/dotnet/cs` in the package. |
| `OutputType` is `Exe` or `WinExe`, or `IsPackable` is `true` | Sets `RestorePackagesWithLockFile` to `true` to use `packages.lock.json`. It is not enabled for projects that are only referenced by other projects, because their lock files are not used when the referencing project is restored. Set it to `false` in projects that do not need it, such as samples. |
| `IsPackable` is `true` | Applies the settings in [Packages](#packages) below. |
| `MSTest.Sdk` is used | Disables `CS1591`, `CA1515`, `CA1707`, and `CA2007`. Sets `EnableMicrosoftTestingExtensionsGitHubActionsReport` to `true` to add the extension that shows test results in GitHub Actions. To show them, pass `--report-gh` when running the tests in GitHub Actions. |

For every property, a value set in the project takes precedence.

### Packages

- Includes README.md from the root. It is not included in projects that set `PackageReadmeFile`.
- Sets the license to `BSD-2-Clause-Patent`. It is not set in projects that set `PackageLicenseFile`.
- Publishes the repository URL, and uses the same URL for `PackageProjectUrl`.
- Creates a symbol package (snupkg).

### Code style

See [Aetos.Build.globalconfig](https://github.com/aetos382/msbuild-sdks/blob/main/Sources/Aetos.Build.Sdk/Shared/Aetos.Build.globalconfig). Every diagnostic that is not individually lowered is a warning.

- Methods and constructors do not use expression bodies.
- Properties, indexers, operators, and accessors may use expression bodies if they fit on one line. The get and set accessors use the same form (this is not checked).

## Compatibility

The following are treated as public API. Renaming or removing them requires a new major version (a new minor version while the version is 0.x).

- The names of the properties listed above that the SDK reads. This includes `AetosBuildRepositoryRoot`, which represents the root of the repository. Its default value is the directory where global.json is first found when searching upward from the project.
- The locations of the files that the SDK relies on (global.json and README.md in the root).
- The names of the naming styles in the globalconfig. Defining a style with the same name in `.editorconfig` also changes the rules of the SDK, so use a different name.
