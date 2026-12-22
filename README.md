# msbuild-sdks

aetos382 の .NET のリポジトリで共有する設定を、MSBuild SDK にして配るリポジトリ。

| パッケージ | 内容 |
| --- | --- |
| [Aetos.Build.Sdk](Sources/Aetos.Build.Sdk/README.md) | すべてのプロジェクトに効かせるビルドの既定値、アナライザーの設定、共通のパッケージ。 |

使い方と、利用側との取り決めは、各パッケージの README に書く。

## 開発

ビルドとテストは、直下で `dotnet build` と `dotnet test` を実行する。このリポジトリ自身のビルドにも、作業ツリーの Aetos.Build.Sdk を使う。

テストは、SDK のパッケージを作り、それを読み込む使い捨てのリポジトリをビルドする。環境変数 `AETOS_BUILD_SDK_TESTS_DOTNET_ROOT` に .NET SDK の場所を指定すると、使い捨てのリポジトリをその .NET SDK でビルドする。CI では .NET SDK 10 と 11 の両方で確かめる。

コミット時に動く pre-commit フックは、Config-based hooks として `.gitconfig` に定義している（Git 2.54 以降）。clone したら、`git config set --append --local include.path ../.gitconfig` で有効にする。

## 公開

1. Actions の Release ワークフローを、バージョンを指定して実行する。パッケージを添付したドラフト リリースができる。
2. ドラフト リリースを確かめて公開する。Stage on nuget.org ワークフローが、trusted publishing で nuget.org に[ステージする](https://devblogs.microsoft.com/dotnet/nuget-staged-publishing/)。この時点では、まだだれも restore できない。
3. nuget.org で、検証が済んだことと内容を確かめ、Promote を押す。ここで公開され、以後は消せない。Promote しないと、ステージしたものは期限が来ると消える。

最初の公開の前に、次の準備が要る。

- nuget.org に trusted publishing のポリシーを作る。リポジトリは `aetos382/msbuild-sdks`、ワークフローは `publish.yml`、environment は `publish` にする。権限は、ステージだけに絞る。
- GitHub のリポジトリに environment `publish` を作り、シークレット `NUGET_USER` に nuget.org のユーザー名を入れる。
