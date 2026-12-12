# 機能差分・開発優先順位（初回監査）

基準: NN v0.2.0-alpha.81 / lilToon 2.4.1 / Poiyomi Toon 10.0.31。
確認対象: NNの通常Opaque shader、共通フラグメント、Forward Normal、変換検証、最適化コード。これは全派生シェーダーや上流ソース全行の完全比較ではない。未確認項目を「不存在」と断定しない。Poiyomi 10.0の公式ドキュメントは更新されるため、実装前に固定バージョンの仕様を確認する。

## 現在の検証ゲート

- alpha.79: 通常19/19、空間マスク・配列22/22（16 selectorを組み合わせで網羅）。
- alpha.80: 4層合成8/8、個別差分32/32。
- alpha.81: 第3・第4発光の固定位相16/16、最大表示誤差0.00000。実時間速度とGPU時間は未測定。
- 発光の追加レイヤーはOpaque本体・加算のみ。専用テクスチャ、UVアニメーション、AudioLink、透明系、相互変換は未完了。
- 変換は限定条件での検証済み。Poiyomiとの一般的な陰影・照明・MatCap完全互換は未達。

## 差分管理表

| 領域 | NNの現状 | 次の処置 | 優先 |
|---|---|---|---|
| 基本色・陰影・MatCap・反射 | lilToon由来の機能が存在 | 重複実装せず同条件で比較 | 継続 |
| デカール | Main2nd/Main3rd、UV変換、アトラスアニメーションあり | Poiyomiの4枠・各設定と比較し不足分だけ追加 | 高 |
| Texture2DArray Flipbook | デカールのアトラスアニメーションあり。独立の配列アニメーションは確認できず | 既存配列ビルダー再利用、手動フレームとFPS、容量制限を設計 | 高 |
| Pathing | 主要描画コードに独立実装を確認できず | UV/グラデーションで走る発光・色表現。既存Global Maskを活用する設計 | 最優先候補 |
| SSS | lilToon Backlightあり。Poiyomi相当の専用散乱モデルは未確認 | 逆光と重複する範囲を比較し、必要な差分のみ設計 | 高 |
| Depth Rim | Rim/RimShadeあり。深度を用いる専用方式は未確認 | VRChatの深度テクスチャ条件、ミラー・VR・負荷を調査 | 中 |
| Clear Coat / Environmental Rim | 通常反射・リムあり。独立設定を主要shaderで確認できず | 反射の二重計算と負荷を監査 | 中 |
| 視角による色変化 | OKLab色相機能あり。専用イリデッセンスは未確認 | MatCap/色補正との統合案を比較 | 中 |
| Stats Overlay | 主要描画コードで確認できず | 実用性、VRChatの対応グローバル、負荷を調査 | 低 |
| Light Volumes / LTCGI | 通常Opaqueのプロパティ名では確認できず | 別include・外部連携の存在を調査 | 高（調査） |
| RGBA・Global Mask | 色、Albedo、法線、PBR、発光を実装。一部の共有サンプル・配列比較済み | 対応描画モード拡張、同条件の実測 | 継続 |
| AudioLink | lilToon基盤あり。追加発光との統合は未確認 | 既存ルートを再利用 | 継続 |
| Optimizer | 静的コピー、AnimationClip走査、限定除外プロファイル | 時間測定、アニメーション安全性、対応モード拡張 | 高 |
| 6方向変換 | 限定的な比較用変換を実装 | 無損失変換を保証できない場合は警告/停止 | 高 |
| UI | lilToon系Inspectorと独自追加UIあり | 既存UIに統合、混在選択、表示範囲・余白の監査 | 継続 |

## 次の実装順（提案）

1. Pathingの最小実用版を優先候補として仕様確認。既存Global MaskまたはUVを入力にする方式、個別ON/OFF、HDR色、幅・速度・位相を検討する。既存マテリアルの初期値は無効。新規テクスチャ追加は必要性を検証してから判断。
2. Flipbook/デカールの差分実装。既存のlilToonアトラスアニメーションを残す。
3. 照明の差分（SSS・Depth Rim・反射・Light Volumes）を比較し必要な部分を追加。
4. 透明系拡張・変換・最適化・UIは並行して継続。GPU計測は同一解像度、メッシュ、ライティング、描画モード、機能設定で実施する。
5. 新機能ごとに無効時の既存描画、ON時の有効性、独立した基準描画、アニメーション安全性、VCC配布を確認する。

## 上流バージョン管理

Poiyomi 10.0.32（2026-12-05）の公式変更履歴では LV Specular の初期値が0に変更された。10.0.31を既存の変換検証基準として保持し、10.0.32は別の互換性検証を行う。仕様確認なしで対応版を置き換えない。

## 参照

- [lilToon 2.4.1の変更履歴](https://github.com/lilxyzw/lilToon/blob/master/Assets/lilToon/CHANGELOG_JP.md)
- [Poiyomi 10.0機能表](https://www.poiyomi.com/10.0/download)
- [Decals](https://www.poiyomi.com/10.0/color-and-normals/decals)
- [Pathing](https://www.poiyomi.com/10.0/special-fx/pathing)
- [Flipbook](https://www.poiyomi.com/10.0/special-fx/flipbook)
- [10.0.31変更履歴](https://www.poiyomi.com/changelog/2026/11/25/10-0-31)
- [10.0.32変更履歴](https://www.poiyomi.com/changelog/2026/12/5/10-0-32)
- NN: [lts.shader](../package/Shader/lts.shader), [lil_common_frag.hlsl](../package/Shader/Includes/lil_common_frag.hlsl), [lil_pass_forward_normal.hlsl](../package/Shader/Includes/lil_pass_forward_normal.hlsl), [NNCrossShaderPreview.cs](../package/Editor/NNCrossShaderPreview.cs), [NNOptimizerStaticAsset.cs](../package/Editor/NNOptimizerStaticAsset.cs)
