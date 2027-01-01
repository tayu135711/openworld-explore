namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵の種類（ENEMY-DESIGN.md 大型化・種類追加）。
    /// 数値は KuutabiConfig の EnemyKind〜 配列と同順で対応する。
    /// 素材は当面、主人公モデルの流用（形態・色・大きさ違い）。
    /// ライセンス確認済み素材が用意できたら、EnemyModel の読み込み先を
    /// 種類ごとに差し替える。
    /// </summary>
    public enum EnemyKind
    {
        Melee = 0,   // 近接（既存。大型化済み）
        Large = 1,   // 大型（第二形態モデル流用、全高4m超）
        Charger = 2, // 突進（予備動作→直線突進）
        Ranged = 3,  // 遠距離（距離を保って弾を吐く）
        Flying = 4,  // 飛行（浮遊→急降下）
    }
}
