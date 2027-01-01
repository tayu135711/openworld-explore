using UnityEngine;

namespace KuutabiOpenWorld
{
    /// <summary>
    /// ダメージを受ける側の共通の受け口（ENEMY-DESIGN.md）。
    /// 敵は EnemyController が実装し、主人公はフロント担当が
    /// PlayerController へ実装する。攻撃側は相手の具体型を知らずに済む。
    /// </summary>
    public interface IDamageable
    {
        /// <summary>生きているか。死んでいる相手への攻撃は無効にする。</summary>
        bool IsAlive { get; }

        /// <summary>
        /// ダメージを与える。
        /// amount: ダメージ量、fromPosition: 攻撃した側の位置（ノックバック方向の算出用）。
        /// </summary>
        void TakeDamage(float amount, Vector3 fromPosition);
    }
}
