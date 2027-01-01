using System.Collections.Generic;
using UnityEngine;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 遠距離型の弾。直線に飛び、主人公に近づくとダメージして消える。
    /// 軽量化のため使い回し（プール）にし、生成・破棄を繰り返さない。
    /// 同時存在数の上限は EnemyController 側で数える。
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        private static readonly List<EnemyProjectile> Pool = new List<EnemyProjectile>();
        private static Material _sharedMaterial;

        private Vector3 _velocity;
        private float _damage;
        private float _lifeRemaining;
        private Transform _player;
        private System.Action<EnemyProjectile> _onDespawn;
        private bool _active;

        /// <summary>プールから取り出して発射する。無ければ作る（上限は呼び出し側で管理）。</summary>
        public static EnemyProjectile Launch(
            Vector3 origin, Vector3 direction, float speed, float damage,
            Transform player, System.Action<EnemyProjectile> onDespawn)
        {
            EnemyProjectile projectile = null;
            for (int i = Pool.Count - 1; i >= 0; i--)
            {
                if (Pool[i] == null)
                {
                    Pool.RemoveAt(i);
                    continue;
                }
                if (!Pool[i]._active)
                {
                    projectile = Pool[i];
                    break;
                }
            }
            if (projectile == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "[Kuutabi] EnemyProjectile";
                Object.Destroy(go.GetComponent<Collider>());
                float diameter = KuutabiConfig.EnemyProjectileRadius * 2f;
                go.transform.localScale = Vector3.one * diameter;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = SharedMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                projectile = go.AddComponent<EnemyProjectile>();
                Pool.Add(projectile);
            }

            projectile.transform.position = origin;
            projectile._velocity = direction.normalized * speed;
            projectile._damage = damage;
            projectile._lifeRemaining = KuutabiConfig.EnemyProjectileLifeSeconds;
            projectile._player = player;
            projectile._onDespawn = onDespawn;
            projectile._active = true;
            projectile.gameObject.SetActive(true);
            return projectile;
        }

        private static Material SharedMaterial()
        {
            if (_sharedMaterial != null) return _sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _sharedMaterial = new Material(shader);
            var color = KuutabiConfig.EnemyProjectileColor;
            _sharedMaterial.color = color;
            if (_sharedMaterial.HasProperty("_BaseColor"))
                _sharedMaterial.SetColor("_BaseColor", color);
            return _sharedMaterial;
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Despawn();
                return;
            }

            transform.position += _velocity * dt;

            if (_player != null)
            {
                // 主人公の体の中心あたり（足元+1m）との距離で当てる
                Vector3 target = _player.position + Vector3.up * 1f;
                if (Vector3.Distance(transform.position, target) <=
                    KuutabiConfig.EnemyProjectileHitRadius)
                {
                    var damageable = _player.GetComponent<IDamageable>();
                    if (damageable == null)
                        damageable = _player.GetComponentInChildren<IDamageable>();
                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(
                            _damage, transform.position - _velocity.normalized);
                    }
                    Despawn();
                }
            }
        }

        private void Despawn()
        {
            if (!_active) return;
            _active = false;
            gameObject.SetActive(false);
            var callback = _onDespawn;
            _onDespawn = null;
            _player = null;
            if (callback != null) callback(this);
        }

        private void OnDestroy()
        {
            Pool.Remove(this);
        }
    }
}
