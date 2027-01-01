# 素材台帳（敵素材ライブラリ候補）

2027-01-01 調査。ここに載っているものは**候補**で、まだダウンロードも採用もしていない。
採用する場合は、ダウンロードした一式に同梱のライセンスファイルを確認し、
この台帳の状態を「採用」に変えて、実際に使うモデル名とファイル名を記録すること。
ライセンス不明の素材は使わない。

## 注意: Quaternius のライセンス変更

Quaternius は 2026-08-28 に独自ライセンス QAL（Quaternius Asset License）へ移行している。
QAL では商用利用・クレジット不要はそのままだが、**素材自体の再配布が禁止**されている。
古いパックのページには今も CC0 と表示されているものがあり、
QAL 第7条では「入手時点で有効だった版が適用され、遡及しない」とされている。
ただし今ダウンロードした場合にどちらが適用されるかは、パック同梱のライセンスファイルで
確認するまで断定しない。

このプロジェクトのリポジトリ openworld-explore は公開リポジトリのため、
QAL 素材の生モデルファイル（glTF/FBX）をリポジトリへ入れると
「素材自体の再配布」に当たる恐れがある。Quaternius 素材を採用する場合は、

- ダウンロード一式に CC0 のライセンスファイルが同梱されていることを確認できたものだけ
  リポジトリへ入れる。
- 確認できないものは、リポジトリへ入れずローカル配置にするか、採用を見送る。

Kenney と KayKit は CC0 が公式に明記されており、再配布も含めて問題が小さい。

## 候補一覧

### 1. Quaternius「Ultimate Monsters」（本命候補・要ライセンス同梱確認）

- 出典: https://quaternius.com/packs/ultimatemonsters.html
- 内容: アニメーション付きモンスター50体。形式 FBX / OBJ / Blend / glTF。
  大型（Big）、跳ねる塊（Blob）、飛行（Flying）の3系統。
- ライセンス: パックページは CC0 表示。ただし上記の QAL 移行のため、
  ダウンロード同梱ファイルの確認が採用条件。
- 島に合う候補:
  - 大型: Yeti（北の高台・森）、Goleling Evolved（崖・岩場）、Mushroom King（西の森・紫キノコ地帯）、Dino（草原）
  - 飛行: Dragon / Dragon Evolved（東の崖と滝の上空）、Ghost（森）、Armabee（草原・花畑）
  - 這う・跳ねる: Slime / Green Blob（草原）、Mushnub / Mushnub Evolved（西の森のキノコ系）、Squidle（浜・池の近く）
  - 人型: Orc、Tribal、Demon（各ゾーンの通常敵）
- 取り込み: glTF があるので既存の glTFast で読める見込み。ただしテクスチャが
  共有アトラス画像を参照する形の可能性があるため、モデル単体ではなく
  アトラス画像も一緒に置く必要があるか、実ファイルで確認すること。
  クリップ名（idle/walk/attack 等の正確な名前）と大きさの基準も実ファイル確認が必要。
- 状態: 候補（未ダウンロード）

### 2. Quaternius「Cute Animated Monsters Pack」（要ライセンス同梱確認）

- 出典: https://quaternius.com/packs/cuteanimatedmonsters.html
  （OpenGameArt のミラーでも CC0 表記を確認）
- 内容: かわいい系モンスター21体。Mushroom、Bee、Crab、Cactus、Tree、Ghost、YellowDragon 等。
  形式 FBX / OBJ / Blend / glTF。
- 島に合う候補: Mushroom（西の森）、Bee（草原）、Crab（南の浜・池）、Cactus（乾いた草地）
- 状態: 候補（未ダウンロード）

### 3. Quaternius「Easy Enemy Pack」（要ライセンス同梱確認）

- 出典: https://quaternius.com/packs/easyenemy.html
- 内容: Spider、Rat、Snake、Wasp、Frog 等の小さい敵。
- 島に合う候補: Spider（森）、Snake（草原・這う敵）、Wasp（飛行・小さい）、Frog（池の近く）
- 状態: 候補（未ダウンロード）

### 4. Quaternius「Ultimate Animated Animal Pack」（要ライセンス同梱確認）

- 出典: https://quaternius.com/packs/ultimateanimatedanimals.html
- 内容: 動物12種（Wolf、Stag、Fox、Horse、Bull 等）、各12以上のアニメーション。
  形式 FBX / OBJ / Blend / glTF。
- 島に合う候補: Wolf（森・草原の獣敵）、Stag（草原・大きくすると迫力が出る）
- 状態: 候補（未ダウンロード）

### 5. KayKit「Character Pack: Skeletons」（CC0 確認済み）

- 出典: https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0
  （itch.io: https://kaylousberg.itch.io/kaykit-skeletons ）
- 内容: スケルトン4体（Warrior / Mage / Rogue / Minion）、90以上のアニメーション、
  武器・小物10点以上。形式 FBX / GLTF。テクスチャは共有グラデーションアトラス1枚。
- ライセンス: CC0 1.0 Universal（公式READMEと LICENSE.txt で確認、2027-01-01）。
  商用可・クレジット不要・再配布も可。EXTRA版の大型 Skeleton Golem は有料のため使わない。
- 島に合う候補: 北の高台の遺跡まわりの守り手。大きく拡大すれば大型敵にもなる。
- 取り込み: GLTF があるので glTFast で読める見込み。アトラス画像の同梱が必要。
- 状態: 候補（未ダウンロード）

### 6. Kenney「Cube Pets」ほか（CC0 確認済み・作風は要検討）

- 出典: https://kenney.nl/assets/cube-pets
- 内容: 四角い動物45点、アニメーション付き。
- ライセンス: Kenney 公式サポートページで全素材 CC0・商用可・クレジット不要と明記（2027-01-01確認）。
- 注意: 四角くてかわいい作風で、主人公（濃紫の菌怪物）と島の方向とは合いにくい。
  敵の本命ではなく、作風をそろえる場合の予備。
- 状態: 候補（未ダウンロード）

## 大きさの目安（kani要望「敵をもっと大きく」）

- 主人公は第一形態 約1.74m、第二形態 約4.13m。
- 通常敵: 1.8〜2.5m 程度（第一形態より少し大きい）。
- 大型敵: 3〜5m 程度（第二形態と張り合う大きさ）。Yeti、Goleling Evolved、
  Mushroom King、拡大した Skeleton Warrior 等。
- 飛行敵: 体長2〜4m、地面から2〜6mの高さを飛ぶ想定（Dragon、Ghost、Armabee）。
- 小型・這う敵: 0.8〜1.5m（Slime、Spider、Snake、Mushnub）。

モデルの基準サイズはパックごとに違うため、取り込み時に実測して倍率を決めること。
当たり判定とHPバーの位置も大きさに合わせて調整が必要（敵システム側）。

## 採用時の手順

1. 公式ページからダウンロードし、同梱ライセンスファイルを確認する。
2. 使うモデルだけを選び、ファイル名・クリップ一覧・大きさ・三角形数を実測する。
3. この台帳に採用モデルとライセンス確認結果を記録する。
4. QAL 素材で CC0 同梱が確認できないものは、公開リポジトリへ入れない。
