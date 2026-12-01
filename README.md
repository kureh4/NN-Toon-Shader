# NN - Toon Shader

Poiyomi 10.0.31 と lilToon 2.4.1 の技術を統合する、ねこ置き場の開発中のトゥーンシェーダーです。

対象: Unity 2022.3 / VRChat PC。現在は Alpha 段階で、実機・VRChat での動作や容量、GPU 負荷は未検証です。

## VCC 配布構成

初回に配布用セットの `package/`、`docs/`、`build_vpm.py`、`.gitignore` をリポジトリ直下にアップロードしてください。GitHub Settings → Pages → Deploy from a branch → `main` / `/docs` を選択すると、公開された VPM listing を利用できます。

予定の listing: `https://kureh4.github.io/NN-Toon-Shader/index.json`

初回バージョン: `0.1.3-alpha.1`。VCC のプレリリース表示を有効にしてください。旧 Assets 版との同時導入は避け、バックアップしたテスト用プロジェクトで確認してください。

## 開発

`package/` がソースコードです。新規リリースでは package.json の version と URL を更新し、`python build_vpm.py` で ZIP と listing を生成します。過去のバージョンは保持します。

## ライセンス

同梱される `package/LICENSES/` にある各上流ライセンスと著作権表示を保持します。

## v0.2.0-alpha.2 (開発版)

v0.2.0-alpha.2 は lilToon 2.4.1 を土台に再構築した実験版です。v0.1.x とはシェーダーGUID・プロパティ構造が異なり、既存NNマテリアルの互換性はありません。テスト用プロジェクトで導入し、旧プロジェクトはバックアップしてください。Unityコンパイル・描画は未検証です。

VCC: https://kureh4.github.io/NN-Toon-Shader/index.json

旧バージョンはVCC一覧に保持しています。パッケージは検査済みのテストZIPと同一バイト列を配布します。Unity上の動作は未検証です。
