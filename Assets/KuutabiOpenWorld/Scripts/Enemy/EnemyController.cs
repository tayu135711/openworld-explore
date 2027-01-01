using UnityEngine;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵1体のAI・体力・攻撃（ENEMY-DESIGN.md）。
    /// 種類（EnemyKind）で動きが変わる:
    ///   近接・大型: 徘徊 → 追跡 → 攻撃範囲で攻撃。
    ///   突進: 予備動作（stomp）→ 直線突進 → 接触でダメージ。
    ///   遠距離: 距離を保ち、breathで弾を吐く（弾はプール、上限あり）。
    ///   飛行: 浮遊して徘徊・追跡 → 急降下 → 浮遊高度へ戻る。
    /// 被弾・死亡・リスポーンとHPバー表示もここで扱う。
    /// 軽量化: 遠距離の敵はAI・アニメ更新を間引く（60m超0.25秒、100m超0.5秒）。
    /// </summary>
    public class EnemyController : MonoBehaviour, IDamageable
    {
        private enum State
        {
            Wander,
            Chase,
            Attack,     // 近接・大型の攻撃 / 遠距離の発射モーション
            Telegraph,  // 突進の予備動作
            Charge,     // 突進中
            Dive,       // 飛行の急降下
            Dead,
        }

        private EnemyModel _model;
        private EnemyHealthBar _healthBar;
        private Transform _player;
        private System.Random _random;
        private EnemyKind _kind = EnemyKind.Melee;
        private int _kindIndex;

        private State _state = State.Wander;
        private Vector3 _homePosition;
        private Vector3 _wanderTarget;
        private float _wanderWaitTimer;
        private float _health;
        private float _scale = 1f;
        private float _attackCooldownTimer;
        private float _attackHitTimer = -1f; // 0以上で当たり判定・発射待ち
        private float _staggerTimer;
        private float _deathTimer;
        private bool _deathHidden;
        private Vector3 _knockbackVelocity;
        private float _accumulatedDelta;
        private bool _damagedOnce;

        // 突進・急降下用
        private Vector3 _chargeDirection;
        private float _chargeRemaining;
        private bool _chargeHitDone;
        private float _telegraphTimer;

        // 飛行用（地面からの浮遊オフセット。死亡時は0へ落ちる）
        private float _hoverOffset;

        // 遠距離の弾の同時存在数（上限管理）
        private int _activeProjectiles;

        public EnemyKind Kind { get { return _kind; } }
        public bool IsAlive { get { return _state != State.Dead; } }
        public float Health { get { return _health; } }
        public float MaxHealth { get { return KuutabiConfig.EnemyKindMaxHealth[_kindIndex]; } }
        /// <summary>攻撃範囲判定に使う体の半径(m)。目標全高に対する比で決める。</summary>
        public float Radius
        {
            get
            {
                int form = KuutabiConfig.EnemyKindFormIndex[_kindIndex];
                return KuutabiConfig.FormRadius[form] *
                       (Height / KuutabiConfig.FormHeight[form]);
            }
        }
        /// <summary>見た目の全高(m)。種類ごとの目標全高×個体差。</summary>
        public float Height
        {
            get { return KuutabiConfig.EnemyKindTargetHeight[_kindIndex] * _scale; }
        }
        public Vector3 HomePosition { get { return _homePosition; } }

        private float AttackPower { get { return KuutabiConfig.EnemyKindAttackPower[_kindIndex]; } }
        private float SenseRange { get { return KuutabiConfig.EnemyKindSenseRange[_kindIndex]; } }
        private float LoseRange { get { return KuutabiConfig.EnemyKindLoseRange[_kindIndex]; } }
        private float AttackRange { get { return KuutabiConfig.EnemyKindAttackRange[_kindIndex]; } }
        private float AttackCooldown { get { return KuutabiConfig.EnemyKindAttackCooldown[_kindIndex]; } }
        private float WalkSpeed { get { return KuutabiConfig.EnemyKindWalkSpeed[_kindIndex]; } }
        private float RunSpeed { get { return KuutabiConfig.EnemyKindRunSpeed[_kindIndex]; } }
        private bool IsFlying { get { return _kind == EnemyKind.Flying; } }

        public void Init(EnemyKind kind, Vector3 homePosition, Color tint, float scale,
            Transform player, int randomSeed)
        {
            _kind = kind;
            _kindIndex = (int)kind;
            _homePosition = homePosition;
            _scale = scale;
            _player = player;
            _random = new System.Random(randomSeed);
            _health = MaxHealth;
            _hoverOffset = IsFlying ? KuutabiConfig.EnemyFlyingHoverHeight : 0f;

            transform.position = GroundPosition(homePosition) + Vector3.up * _hoverOffset;
            transform.rotation = Quaternion.Euler(0f, (float)_random.NextDouble() * 360f, 0f);

            _model = gameObject.AddComponent<EnemyModel>();
            // モデルの基準全高から目標全高へスケール補正する
            float baseHeight = KuutabiConfig.FormHeight[KuutabiConfig.EnemyKindFormIndex[_kindIndex]];
            _model.Init(kind, tint, Height / baseHeight);

            _healthBar = gameObject.AddComponent<EnemyHealthBar>();
            // HPバーは体の大きさに合わせて拡大する（大型でも見やすく）
            float barScale = Mathf.Max(1f, Height / KuutabiConfig.FormHeight[0]);
            _healthBar.Init(Height + 0.35f, barScale);
            RefreshHealthBar(0f);

            PickWanderTarget();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // 遠距離の敵はAI・アニメ更新を間引く（軽量化）。
            // アニメのグラフ手動更新も Tick 内で同じ間隔に合わせる。
            _accumulatedDelta += dt;
            float playerDistance = PlayerDistance();
            float interval = 0f;
            if (playerDistance > KuutabiConfig.EnemyVeryFarUpdateDistance)
                interval = KuutabiConfig.EnemyVeryFarUpdateInterval;
            else if (playerDistance > KuutabiConfig.EnemyFarUpdateDistance)
                interval = KuutabiConfig.EnemyFarUpdateInterval;
            if (interval > 0f && _accumulatedDelta < interval) return;

            float step = _accumulatedDelta;
            _accumulatedDelta = 0f;
            Tick(step, playerDistance);
        }

        private void Tick(float dt, float playerDistance)
        {
            if (_state == State.Dead)
            {
                TickDead(dt);
                _model.SetLocomotion(0f, dt, IsFlying);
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
            bool aware = playerDistance <= SenseRange ||
                         (_state != State.Wander && playerDistance <= LoseRange);

            if (_staggerTimer > 0f)
            {
                // 被弾のけぞり中は動かない
            }
            else if (_state == State.Telegraph)
            {
                speedRatio = TickTelegraph(dt);
            }
            else if (_state == State.Charge)
            {
                speedRatio = TickCharge(dt);
            }
            else if (_state == State.Dive)
            {
                speedRatio = TickDive(dt);
            }
            else if (_state == State.Attack)
            {
                FaceTowards(PlayerPosition(), dt);
                if (_attackHitTimer >= 0f)
                {
                    _attackHitTimer -= dt;
                    if (_attackHitTimer < 0f)
                    {
                        if (_kind == EnemyKind.Ranged) FireProjectile();
                        else ApplyAttackHit();
                    }
                }
                if (_attackHitTimer < 0f && _attackCooldownTimer <= 0f)
                {
                    _state = aware ? State.Chase : State.Wander;
                }
            }
            else if (aware)
            {
                _state = State.Chase;
                speedRatio = TickChase(dt, playerDistance);
            }
            else
            {
                _state = State.Wander;
                speedRatio = TickWander(dt);
            }

            // 飛行型は浮遊高度へなめらかに戻る（急降下中・死亡中を除く）
            if (IsFlying && _state != State.Dive)
            {
                _hoverOffset = Mathf.MoveTowards(
                    _hoverOffset, KuutabiConfig.EnemyFlyingHoverHeight, dt * 4f);
                ApplyHoverHeight();
            }

            _model.SetLocomotion(speedRatio, dt, IsFlying);
            RefreshHealthBar(playerDistance);
        }

        /// <summary>種類ごとの追跡・攻撃開始。戻り値はアニメ用の速度比。</summary>
        private float TickChase(float dt, float playerDistance)
        {
            switch (_kind)
            {
                case EnemyKind.Charger:
                    if (_attackCooldownTimer <= 0f &&
                        playerDistance >= KuutabiConfig.EnemyChargeMinTriggerRange &&
                        playerDistance <= KuutabiConfig.EnemyChargeMaxTriggerRange)
                    {
                        StartTelegraph();
                        return 0f;
                    }
                    if (playerDistance <= AttackRange + Radius)
                    {
                        if (_attackCooldownTimer <= 0f) StartAttack();
                        return 0f;
                    }
                    return MoveTowardsTarget(PlayerPosition(), RunSpeed, dt) ? 1f : 0f;

                case EnemyKind.Ranged:
                    // 距離を保つ: 近すぎれば下がり、遠すぎれば寄る
                    float ratio = 0f;
                    if (playerDistance < KuutabiConfig.EnemyRangedKeepMinDistance)
                    {
                        Vector3 away = transform.position +
                            (transform.position - PlayerPosition());
                        ratio = MoveTowardsTarget(away, RunSpeed, dt) ? 1f : 0f;
                    }
                    else if (playerDistance > KuutabiConfig.EnemyRangedKeepMaxDistance)
                    {
                        ratio = MoveTowardsTarget(PlayerPosition(), RunSpeed, dt) ? 1f : 0f;
                    }
                    else
                    {
                        FaceTowards(PlayerPosition(), dt);
                    }
                    if (_attackCooldownTimer <= 0f && playerDistance <= AttackRange &&
                        _activeProjectiles < KuutabiConfig.EnemyProjectileMaxPerEnemy)
                    {
                        StartAttack();
                    }
                    return ratio;

                case EnemyKind.Flying:
                    if (_attackCooldownTimer <= 0f && playerDistance <= AttackRange)
                    {
                        StartDive();
                        return 1f;
                    }
                    return MoveTowardsTarget(PlayerPosition(), RunSpeed, dt) ? 1f : 0f;

                default: // 近接・大型
                    if (playerDistance <= AttackRange + Radius)
                    {
                        if (_attackCooldownTimer <= 0f) StartAttack();
                        return 0f;
                    }
                    return MoveTowardsTarget(PlayerPosition(), RunSpeed, dt) ? 1f : 0f;
            }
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

            bool moved = MoveTowardsTarget(_wanderTarget, WalkSpeed, dt);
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

        // ---- 近接・大型・遠距離の攻撃 ----

        private void StartAttack()
        {
            _state = State.Attack;
            _attackCooldownTimer = AttackCooldown;
            _attackHitTimer = _kind == EnemyKind.Ranged
                ? KuutabiConfig.EnemyProjectileFireDelay
                : KuutabiConfig.EnemyAttackHitDelay;
            FaceTowards(PlayerPosition(), 1f);
            _model.PlayOneShot(_kind == EnemyKind.Ranged ? HeroState.Breath : HeroState.Attack);
        }

        private void ApplyAttackHit()
        {
            if (_player == null) return;
            if (PlayerDistance() > AttackRange + Radius + 0.6f) return;
            DamagePlayer(AttackPower);
        }

        private void FireProjectile()
        {
            if (_player == null) return;
            if (_activeProjectiles >= KuutabiConfig.EnemyProjectileMaxPerEnemy) return;

            Vector3 origin = transform.position + Vector3.up * (Height * 0.7f);
            Vector3 target = _player.position + Vector3.up * 1f;
            Vector3 direction = target - origin;
            if (direction.sqrMagnitude < 0.001f) return;

            _activeProjectiles++;
            EnemyProjectile.Launch(
                origin, direction, KuutabiConfig.EnemyProjectileSpeed,
                AttackPower, _player,
                projectile => { if (_activeProjectiles > 0) _activeProjectiles--; });
        }

        // ---- 突進型 ----

        private void StartTelegraph()
        {
            _state = State.Telegraph;
            _telegraphTimer = KuutabiConfig.EnemyChargeTelegraphSeconds;
            // 予備動作の開始時点で向きを固定する（避けられるように）
            Vector3 toPlayer = PlayerPosition() - transform.position;
            toPlayer.y = 0f;
            _chargeDirection = toPlayer.sqrMagnitude > 0.001f
                ? toPlayer.normalized
                : transform.forward;
            FaceTowards(transform.position + _chargeDirection, 1f);
            _model.PlayOneShot(HeroState.Stomp);
        }

        private float TickTelegraph(float dt)
        {
            _telegraphTimer -= dt;
            if (_telegraphTimer <= 0f)
            {
                _state = State.Charge;
                _chargeRemaining = KuutabiConfig.EnemyChargeMaxDistance;
                _chargeHitDone = false;
                _attackCooldownTimer = AttackCooldown;
                _model.PlayOneShot(HeroState.ChargeTackle);
            }
            return 0f;
        }

        private float TickCharge(float dt)
        {
            float step = Mathf.Min(
                KuutabiConfig.EnemyChargeSpeed * dt, _chargeRemaining);
            bool moved = TryMove(_chargeDirection * step);
            _chargeRemaining -= step;

            // 接触したら1回だけダメージ
            if (!_chargeHitDone && _player != null &&
                PlayerDistance() <= Radius + KuutabiConfig.EnemyChargeContactMargin + 0.42f)
            {
                _chargeHitDone = true;
                DamagePlayer(AttackPower);
            }

            if (!moved || _chargeRemaining <= 0f)
            {
                // 壁・深水・安全地帯の手前で止まる（移動判定を守る）
                _state = State.Chase;
            }
            return 1f;
        }

        // ---- 飛行型 ----

        private void StartDive()
        {
            _state = State.Dive;
            _chargeHitDone = false;
            _attackCooldownTimer = AttackCooldown;
            FaceTowards(PlayerPosition(), 1f);
            _model.PlayOneShot(HeroState.LeapAttack);
        }

        private float TickDive(float dt)
        {
            if (_player == null)
            {
                _state = State.Chase;
                return 0f;
            }

            // 主人公の体の中心へ向かって急降下する
            Vector3 target = _player.position + Vector3.up * 1f;
            Vector3 toTarget = target - transform.position;
            float distance = toTarget.magnitude;
            float step = KuutabiConfig.EnemyFlyingDiveSpeed * dt;

            if (distance <= step + Radius + KuutabiConfig.EnemyFlyingContactMargin)
            {
                if (!_chargeHitDone)
                {
                    _chargeHitDone = true;
                    DamagePlayer(AttackPower);
                }
                _state = State.Chase; // 浮遊高度へ戻るのは Tick 側
                return 1f;
            }

            Vector3 next = transform.position + toTarget.normalized * step;
            // 安全地帯・池などの上空へは入らない。地面より下へも行かない
            bool currentValid = EnemySpawner.IsMovementValid(transform.position.x, transform.position.z);
            if (currentValid && !EnemySpawner.IsMovementValid(next.x, next.z))
            {
                _state = State.Chase;
                return 0f;
            }
            float groundY = IslandTerrain.HeightAt(next.x, next.z);
            next.y = Mathf.Max(next.y, groundY + 0.4f);
            transform.position = next;
            _hoverOffset = transform.position.y - groundY;
            FaceTowards(target, dt);
            return 1f;
        }

        private void ApplyHoverHeight()
        {
            Vector3 pos = transform.position;
            pos.y = IslandTerrain.HeightAt(pos.x, pos.z) + _hoverOffset;
            transform.position = pos;
        }

        private void DamagePlayer(float amount)
        {
            if (_player == null) return;
            // 主人公側の受け口が実装されていればダメージ、無ければ演出のみで止まらない
            var damageable = _player.GetComponent<IDamageable>();
            if (damageable == null) damageable = _player.GetComponentInChildren<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(amount, transform.position);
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
                // 大型は押し出しにくい
                float resist = _kind == EnemyKind.Large ? 0.35f : 1f;
                _knockbackVelocity = push.normalized *
                    KuutabiConfig.EnemyKnockbackSpeed * resist;
            }

            if (_health <= 0f)
            {
                _health = 0f;
                Die();
            }
            else
            {
                _staggerTimer = 0.35f;
                _attackHitTimer = -1f; // 攻撃・発射の待ちを中断する
                if (_state == State.Attack || _state == State.Telegraph ||
                    _state == State.Charge || _state == State.Dive)
                {
                    _state = State.Chase;
                }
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
            // 飛行型は地面へ落ちてから消える
            if (IsFlying && _hoverOffset > 0f)
            {
                _hoverOffset = Mathf.Max(0f, _hoverOffset - dt * 6f);
                ApplyHoverHeight();
            }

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
            _health = MaxHealth;
            _damagedOnce = false;
            _state = State.Wander;
            _attackCooldownTimer = 0f;
            _attackHitTimer = -1f;
            _staggerTimer = 0f;
            _knockbackVelocity = Vector3.zero;
            _hoverOffset = IsFlying ? KuutabiConfig.EnemyFlyingHoverHeight : 0f;
            transform.position = GroundPosition(_homePosition) + Vector3.up * _hoverOffset;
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
        /// 飛行型も安全地帯などの上空へは入らない。
        /// </summary>
        private bool TryMove(Vector3 delta)
        {
            Vector3 next = transform.position + delta;
            bool currentValid = EnemySpawner.IsMovementValid(transform.position.x, transform.position.z);
            if (currentValid && !EnemySpawner.IsMovementValid(next.x, next.z))
            {
                return false;
            }
            transform.position = GroundPosition(next) + Vector3.up * _hoverOffset;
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
