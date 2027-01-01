# 主人公素材42モーション版 実測（2027-01-01、テックリード）

ファイル:
- ~/workspace/user/files/final-boss-form1-42-motions.gltf（608,937バイト、meshes 15、nodes 16、materials 17、images 0、skins 0）
- ~/workspace/user/files/final-boss-form2-42-motions.gltf（1,508,458バイト、meshes 15、nodes 16、materials 14、images 0、skins 0）

両形態とも同じ42クリップ、長さも両形態で同一。root/hipsの水平移動（XZ）は全クリップで開始=終了（その場モーション）。Unity側の移動と二重にならない。

| クリップ | 長さ | 用途の目安 | ループ |
|---|---|---|---|
| idle | 2.40s | 待機 | ループ可 |
| walk | 1.20s | 歩行（hips上下0.04） | ループ可 |
| run | 0.70s | 走行（hips上下0.09） | ループ可 |
| swim | 1.60s | 水中 | ループ可 |
| hover | 2.00s | 浮遊 | ループ可 |
| crawl | 1.40s | 這う | ループ可 |
| dance | 2.00s | エモート | 一回（開始・終了の回転差が最大約137.5度あり、ループ継ぎ目で跳ねる。QA全ノード実測） |
| sleep | 3.00s | エモート | ループ可 |
| sit | 2.00s | エモート | 保持向き |
| guard | 1.00s | 構え | 保持向き |
| jump | 0.90s | ジャンプ（hips上昇0.70、両形態とも同じ絶対値） | 一回 |
| turn | 0.80s | 振り向き | 一回 |
| dodge | 0.80s | 回避 | 一回 |
| roll | 1.00s | ロール | 一回 |
| roar | 1.60s | 雄叫び（変身演出候補） | 一回 |
| attack | 1.20s | 攻撃 | 一回 |
| skill | 2.00s | 技 | 一回 |
| hit | 0.50s | 被弾 | 一回 |
| stagger | 1.20s | よろけ | 一回 |
| death | 1.50s | 倒れる（終了姿勢が開始と異なる） | 一回 |
| victory | 1.80s | 勝利 | 一回 |
| summon | 2.00s | 召喚 | 一回 |
| eat | 1.40s | 食べる | 一回 |
| stomp | 1.20s | 踏みつけ | 一回 |
| bite | 1.00s | 噛みつき | 一回 |
| bow | 1.60s | お辞儀 | 一回 |
| throw | 1.20s | 投げる | 一回 |
| spin | 1.20s | 回転 | 一回 |
| heavy_slam | 1.60s | 叩きつけ | 一回 |
| uppercut | 1.10s | アッパー | 一回 |
| double_punch | 1.20s | 連打 | 一回 |
| kick | 1.10s | 蹴り | 一回 |
| headbutt | 1.20s | 頭突き | 一回 |
| charge_tackle | 1.40s | 突進（水平移動なし） | 一回 |
| breath | 1.80s | ブレス | 一回 |
| beam_charge | 2.00s | ビーム溜め | 一回 |
| ground_pound | 1.40s | 地面叩き（hips上昇0.70） | 一回 |
| claw_swipe | 1.00s | 爪払い | 一回 |
| leap_attack | 1.30s | 跳躍攻撃（hips上昇0.83、水平移動なし） | 一回 |
| counter | 1.20s | 反撃 | 一回 |
| enrage | 1.80s | 怒り | 一回 |
| grab | 1.40s | つかむ | 一回 |

注意:
- ループ可否はQAが全ノード姿勢で実測済み: idle/walk/run/crawl/swim/hover/sleepは開始・終了姿勢がほぼ一致（回転差0.1度未満）。danceは回転差最大約137.5度で一回再生扱いに修正済み（ClipMap.csもLoop=false）。
- jump等の上下二重に注意: jumpクリップ自体にhips上昇0.70（ground_pound 0.70、leap_attack 0.83）があるため、Unity側の物理ジャンプと重ねると見た目の跳躍が高くなる。物理側の跳躍高さを決めるときにクリップ分を差し引くか、実機で見て調整する。
- turnは終了時に約180度振り向く。使う場合は再生後にモデルの向きが反転した状態になるため、向きの管理（そのまま反転を正とするか、再生後に戻すか）を決めてから使う。第一段階では使わない。
- 新規クリップのhips上下幅は両形態で同じ絶対値（walk 0.04、run 0.09、jump 0.70）。第二形態（全高約4.13）では相対的に小さく見える可能性がある。実機で見た目を確認する。
- charge_tackle / leap_attack / roll / dodge は水平移動を含まないため、使う場合はUnity側で移動を足す。
