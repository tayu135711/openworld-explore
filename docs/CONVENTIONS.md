# 共通の約束（テックリード、2027-01-01 実装開始）

kani指示:「いま色んな動き作ってますので先にオープンワールドの方を進めておいてください」
オープンワールド側を先に進める。主人公素材は42モーション版（final-boss-form1-42-motions.gltf / final-boss-form2-42-motions.gltf、walk/run/jump等入り）を正とし、実測は CLIPS-42.md にある。今後の更新版も差し替えられる作りにする。変身は自由切替。

## 作業場所とフォルダ構成
すべて ~/workspace/unity-openworld/ 配下に統一する。

```
unity-openworld/
  SPEC-PROPOSAL.md          仕様案（テックリード）
  CONVENTIONS.md            このファイル（テックリード）
  KuutabiOpenWorld/         Unityへ渡す一式（この中の Assets をプロジェクトへ入れる）
    README.md               kani向け手順（開き方・操作・未確認点）
    Assets/KuutabiOpenWorld/
      KuutabiOpenWorld.asmdef
      Scripts/Core/         共通設定・クリップ対応表・ブートストラップ（テックリード所有）
      Scripts/Player/       操作・カメラ・変身・描画まわり（フロント所有）
      Scripts/World/        地形・海・空・植生・配置（コンテンツ所有）
      Scripts/Editor/       Editor用メニュー・生成補助（テックリード所有）
      Shaders/              自作シェーダー（所有は用途で分ける。名前は Kuutabi/ で始める）
      Resources/Models/     主人公gltf（42モーション版。更新版はここを差し替える）
```

## ファイル分担（競合防止）
- テックリード: Core / Editor / asmdef / README / CONVENTIONS / 統合。数値と命名の最終判断。
- フロント: Scripts/Player 配下のみ。Coreの公開API（設定値・クリップ対応表）を読むのは自由、書き換えはテックリードへ依頼。
- コンテンツ: Scripts/World 配下のみ。同上。
- QA: コードを直さず、手順書と確認結果を報告する。
- 同じファイルを複数担当が同時に触らない。担当外の問題は監視係へ報告する。

## 命名
- 名前空間: KuutabiOpenWorld（Player / World は KuutabiOpenWorld.Player / .World）
- クラス・ファイル: PascalCase、1ファイル1クラスを基本とする。
- シェーダー名: Kuutabi/ で始める（例 Kuutabi/SkyGradient）。
- 生成物のGameObject名: [Kuutabi] を接頭辞にする（例 [Kuutabi] Island）。

## 生成シードと決定的生成
- 島・配置の乱数は固定シード（Coreの設定値 WorldSeed = 20270101）から作る。同じシードでは誰の環境でも同じ島になる。
- シーンは手置きを正としない。再生開始時にブートストラップが世界を生成する。kaniにUnity上の手作業（オブジェクト配置・コンポーネント付け）をさせない。

## 数値の置き場所
- 調整数値（移動速度・カメラ距離・島の大きさ・密度・色など）は Scripts/Core/KuutabiConfig.cs に集約する。各担当ファイルへ数値を散らさない。
- クリップ名とAnimator状態名の対応は Scripts/Core/ClipMap.cs の一箇所だけに書く。更新版GLBでクリップが増えたら、まずここへ足す。

## 主人公素材の差し替え手順（更新版が来たら）
1. Resources/Models/ の final-boss-form1.gltf / final-boss-form2.gltf を更新版で置き換える（ファイル名は変えない）。
2. クリップ一覧を確認し、ClipMap.cs へ新しいクリップ名を足す。
3. 他のコードは触らない。差し替えで作り直しが要る形にしない。

## 依存パッケージ
- 必須: glTFast（com.unity.cloud.gltfast）。主人公gltfの取り込みに使う。未導入でも世界は生成され、主人公は仮の姿＋画面案内になる（止まらない）。
- 任意: Input System（com.unity.inputsystem）。あれば使い、無ければ旧Inputへフォールバックする。asmdefのversionDefinesで切り替える。
- Cinemachine等の追加依存は第一段階では入れない（カメラは自作）。

## 変身仕様（確定）
- 自由切替。キー1つで第一形態⇄第二形態、条件・回数制限・コストなし。
- 狭い場所で第二形態へ切り替える場合は立てる空間を確認し、足りなければ止めて知らせる。

## リポジトリ
- 名前は openworld-explore（kaniが2027-01-01に公開で作成済み。https://github.com/tayu135711/openworld-explore 、実在・読み取りアクセス確認済み、作成直後は空）。pushはkaniの承認前提を守り、承認前にpushしない。秘密情報（キー・トークン等）は含めない。
- それまではローカルの ~/workspace/unity-openworld/ 配下で実装を進める。勝手にpushしない。

## 敵システムと質上げの分担（2027-01-01）
- 敵は Scripts/Enemy/（テックリード所有）。設計は ENEMY-DESIGN.md。
- 主人公へのダメージは Scripts/Core/IDamageable.cs 経由。フロントがPlayerControllerへ実装。
- マウス視点・左クリック攻撃と主人公アニメ質上げはフロント（Scripts/Player/）。
- 環境の質上げはコンテンツ（Scripts/World/＋Shaders/）。
- 軽量化は実機FPS（初回279）を基準に、質へ回しつつ重くしすぎない。密度変更は距離カリングとセット。
