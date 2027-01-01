using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵1体のAI・体力・攻撃（ENEMY-DESIGN.md 第一弾）。
    /// 徘徊 → 主人公を感知して追跡 → 攻撃範囲で攻撃、を繰り返す。
    /// 被弾・死亡・リスポーンとHPバー表示もここで扱う。
    /// 主人公の攻撃当たり判定はフロント担当が後でつなぐ前提で、
    /// 受け口（IDamageable）と位置・半径・IsAlive を公開する。
    /// </summary>
    public class EnemyController : MonoBehaviour, IDamageable
    {
        private enum State
        {
            Wander,
            Chase,
            Attack,
            Dead,
        }

        private EnemyModel _model;
        private EnemyHealthBar _healthBar;
        private Transform _player;
        private System.Random _random;

        private State _state = State.Wander;
        private Vector3 _homePosition;
        private Vector3 _wanderTarget;
        private float _wanderWaitTimer;
        private float _health;
        private float _scale = 1f;
        private float _attackCooldownTimer;
        private float _attackHitTimer = -1f; // 0以上で当たり判定待ち
        private float _staggerTimer;
        private float _deathTimer;
        private bool _deathHidden;
        private Vector3 _knockbackVelocity;
        private float _accumulatedDelta;
        private bool _damagedOnce;

        public bool IsAlive { get { return _state != State.Dead; } }
        public float Health { get { return _health; } }
        public float MaxHealth { get { return KuutabiConfig.EnemyMaxHealth; } }
        /// <summary>攻撃範囲判定に使う体の半径(m)。</summary>
        public float Radius { get { return KuutabiConfig.FormRadius[0] * _scale; } }
        /// <summary>見た目の全高(m)。</summary>
        public float Height { get { return KuutabiConfig.FormHeight[0] * _scale; } }
        public Vector3 HomePosition { get { return _homePosition; } }

        public void Init(Vector3 homePosition, Color tint, float scale, Transform player, int randomSeed)
        {
            _homePosition = homePosition;
            _scale = scale;
            _player = player;
            _random = new System.Random(randomSeed);
            _health = KuutabiConfig.EnemyMaxHealth;

            transform.position = GroundPosition(homePosition);
            transform.rotation = Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f);

            _model = gameObject.AddComponent<EnemyModel>();
            _model.Init(tint, scale);

            _healthBar = gameObject.AddComponent<EnemyHealthBar>();
            _healthBar.Init(Height + 0.35f);
            RefreshHealthBar(0f);

            PickWanderTarget();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // 遠距離の敵はAI・アニメ更新を間引く（軽量化）
            _accumulatedDelta += dt;
            float playerDistance = PlayerDistance();
            if (playerDistance > KuutabiConfig.EnemyFarUpdateDistance &&
                _accumulatedDelta < KuutabiConfig.EnemyFarUpdateInterval)
            {
                return;
            }
            float step = _accumulatedDelta;
            _accumulatedDelta = 0f;

            Tick(step, playerDistance);
        }

        private void Tick(float dt, float playerDistance)
        {
            if (_state == State.Dead)
            {
                TickDead(dt);
                _model.SetLocomotion(0f, dt);
                return;
            }

            if (_attackCooldownTimer > 0f) _attackCooldownTimer -= dt;
            if (_staggerTimer > 0f) _staggerTimer -= dt;

            // ノックバック（被弾時の押し出し。地形の進入可否は通常移動と同じ判定）
            if (_knockbackVelocity.sqrMagnitude > 0.001f)
            {
                TryMove(_knockbackVelocity * dt);
                _knockbackVelocity = Vector3.MoveTowards(
                    _knockbackVelocity, Vector3.zero, 12f * dt);
            }

            float speedRatio = 0f;

            if (_staggerTimer > 0f)
            {
                // 被弾のけぞり中は動かない
            }
            else if (_state == State.Attack)
            {
                FaceTowards(PlayerPosition(), dt);
                if (_attackHitTimer >= 0f)
                {
                    _attackHitTimer -= dt;
                    if (_attackHitTimer < 0f) ApplyAttackHit();
                }
                if (_attackHitTimer < 0f && _attackCooldownTimer <= 0f)
                {
                    _state = playerDistance <= KuutabiConfig.EnemyLoseRange
                        ? State.Chase
                        : State.Wander;
                }
            }
            else if (playerDistance <= KuutabiConfig.EnemySenseRange ||
                     (_state == State.Chase && playerDistance <= KuutabiConfig.EnemyLoseRange))
            {
                _state = State.Chase;
                if (playerDistance <= KuutabiConfig.EnemyAttackRange + Radius)
                {
                    if (_attackCooldownTimer <= 0f) StartAttack();
                }
                else
                {
                    speedRatio = MoveTowardsTarget(
                        PlayerPosition(), KuutabiConfig.EnemyRunSpeed, dt) ? 1f : 0f;
                }
            }
            else
            {
                _state = State.Wander;
                speedRatio = TickWander(dt);
            }

            _model.SetLocomotion(speedRatio, dt);
            RefreshHealthBar(playerDistance);
        }

        private float TickWander(float dt)
        {
            if (_wanderWaitTimer > 0f)
            {
                _wanderWaitTimer -= dt;
                return 0f;
            }

            Vector3 toTarget = _wanderTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude < 0.6f)
            {
                _wanderWaitTimer = 1.5f + (float)_random.NextDouble() * 2.5f;
                PickWanderTarget();
                return 0f;
            }

            bool moved = MoveTowardsTarget(_wanderTarget, KuutabiConfig.EnemyWalkSpeed, dt);
            if (!moved)
            {
                // 進めない場所なら目標を選び直す（詰み防止）
                _wanderWaitTimer = 0.5f;
                PickWanderTarget();
                return 0f;
            }
            return 0.5f;
        }

        private void PickWanderTarget()
        {
            // 配置条件（安全地帯・池・小道の真上などを避ける）を満たす場所だけを目標にする
            for (int attempt = 0; attempt < 24; attempt++)
            {
                double angle = _random.NextDouble() * System.Math.PI * 2.0;
                float radius = KuutabiConfig.EnemyWanderRadius *
                               (0.3f + 0.7f * (float)_random.NextDouble());
                float x = _homePosition.x + Mathf.Cos((float)angle) * radius;
                float z = _homePosition.z + Mathf.Sin((float)angle) * radius;
                if (EnemySpawner.IsPlacementValid(x, z))
                {
                    _wanderTarget = new Vector3(x, 0f, z);
                    return;
                }
            }
            _wanderTarget = _homePosition;
        }

        private void StartAttack()
        {
            _state = State.Attack;
            _attackCooldownTimer = KuutabiConfig.EnemyAttackCooldown;
            _attackHitTimer = KuutabiConfig.EnemyAttackHitDelay;
            FaceTowards(PlayerPosition(), 1f);
            _model.PlayOneShot(HeroState.Attack);
        }

        private void ApplyAttackHit()
        {
            if (_player == null) return;
            if (PlayerDistance() > KuutabiConfig.EnemyAttackRange + Radius + 0.6f) return;

            // 主人公側の受け口が実装されていればダメージ、無ければ演出のみで止まらない
            var damageable = _player.GetComponent<IDamageable>();
            if (damageable == null) damageable = _player.GetComponentInChildren<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(KuutabiConfig.EnemyAttackPower, transform.position);
            }
        }

        /// <summary>主人公の攻撃などからダメージを受ける受け口。</summary>
        public void TakeDamage(float amount, Vector3 fromPosition)
        {
            if (!IsAlive || amount <= 0f) return;

            _health -= amount;
            _damagedOnce = true;

            Vector3 push = transform.position - fromPosition;
            push.y = 0f;
            if (push.sqrMagnitude > 0.001f)
            {
                _knockbackVelocity = push.normalized * KuutabiConfig.EnemyKnockbackSpeed;
            }

            if (_health <= 0f)
            {
                _health = 0f;
                Die();
            }
            else
            {
                _staggerTimer = 0.35f;
                _attackHitTimer = -1f; // 攻撃の当たり判定を中断する
                if (_state == State.Attack) _state = State.Chase;
                _model.PlayOneShot(HeroState.Hit);
                // 殴られたら相手に気付く
                if (_state == State.Wander) _state = State.Chase;
            }
            RefreshHealthBar(PlayerDistance());
        }

        private void Die()
        {
            _state = State.Dead;
            _deathTimer = 0f;
            _deathHidden = false;
            _attackHitTimer = -1f;
            _knockbackVelocity = Vector3.zero;
            _model.PlayOneShot(HeroState.Death);
            RefreshHealthBar(0f);
        }

        private void TickDead(float dt)
        {
            _deathTimer += dt;
            float deathClipSeconds = ClipMap.Info(HeroState.Death).DurationSeconds;
            if (deathClipSeconds <= 0f) deathClipSeconds = 1.5f;

            if (!_deathHidden && _deathTimer >= deathClipSeconds)
            {
                _deathHidden = true;
                _model.SetVisible(false);
            }

            if (_deathTimer >= KuutabiConfig.EnemyRespawnSeconds)
            {
                Respawn();
            }
        }

        private void Respawn()
        {
            _health = KuutabiConfig.EnemyMaxHealth;
            _damagedOnce = false;
            _state = State.Wander;
            _attackCooldownTimer = 0f;
            _attackHitTimer = -1f;
            _staggerTimer = 0f;
            _knockbackVelocity = Vector3.zero;
            transform.position = GroundPosition(_homePosition);
            _model.ResetPose();
            PickWanderTarget();
            RefreshHealthBar(0f);
        }

        /// <summary>目標へ向かって移動する。進めたら true。</summary>
        private bool MoveTowardsTarget(Vector3 target, float speed, float dt)
        {
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f) return false;
            Vector3 direction = toTarget.normalized;
            FaceTowards(transform.position + direction, dt);
            return TryMove(direction * speed * dt);
        }

        /// <summary>
        /// 水平移動を試みる。深水・池・安全地帯などへは入らない。
        /// すでに進入不可の場所にいる場合は、脱出できるよう移動を許す。
        /// </summary>
        private bool TryMove(Vector3 delta)
        {
            Vector3 next = transform.position + delta;
            bool currentValid = EnemySpawner.IsMovementValid(transform.position.x, transform.position.z);
            if (currentValid && !EnemySpawner.IsMovementValid(next.x, next.z))
            {
                return false;
            }
            transform.position = GroundPosition(next);
            return true;
        }

        private void FaceTowards(Vector3 target, float dt)
        {
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f) return;
            var targetRotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            float t = dt >= 1f ? 1f : dt * KuutabiConfig.EnemyTurnSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Mathf.Clamp01(t));
        }

        private static Vector3 GroundPosition(Vector3 position)
        {
            return new Vector3(
                position.x,
                IslandTerrain.HeightAt(position.x, position.z),
                position.z);
        }

        private Vector3 PlayerPosition()
        {
            return _player != null ? _player.position : transform.position;
        }

        private float PlayerDistance()
        {
            if (_player == null) return float.MaxValue;
            Vector3 diff = _player.position - transform.position;
            diff.y = 0f;
            return diff.magnitude;
        }

        private void RefreshHealthBar(float playerDistance)
        {
            if (_healthBar == null) return;
            bool show = IsAlive && _damagedOnce &&
                        playerDistance <= KuutabiConfig.EnemyHealthBarShowDistance;
            _healthBar.SetHealth(MaxHealth > 0f ? _health / MaxHealth : 0f, show);
        }
    }
}
