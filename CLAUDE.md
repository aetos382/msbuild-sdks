# CLAUDE.md

## 再現可能なビルド

- SDK の設定は、再現可能なビルド（reproducible build）になるように決める。同じコミットを同じバージョンの .NET SDK でビルドしたら、どのマシンでも同じ結果になるようにする。
- SDK を使うリポジトリは、Windows でも Linux（Codespaces）でも restore する。restore しただけで `packages.lock.json` に差分が出てはならない。
  - 実行時のプラットフォーム（`IsOSPlatform`、`$(OS)` など）や、マシンに入っているものを参照する記述は、原則として使わない。
  - .NET SDK の既定の動作がそれらを参照しているときは、止めるか、明示的な指定に置き換える。
- [dotnet/reproducible-builds](https://github.com/dotnet/reproducible-builds) のパッケージは使わない。ほぼ 1 人で保守されていて、更新も少ないためである（2026-12-23 に確認）。設定の内容は参考にしてよい。
