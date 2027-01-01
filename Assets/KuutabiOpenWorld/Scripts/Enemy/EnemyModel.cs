using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵の見た目とクリップ再生（ENEMY-DESIGN.md）。
    /// 専用素材が無いため主人公モデル（近接・突進・遠距離・飛行は第一形態、
    /// 大型は第二形態）を流用し、色違いにする。読み込めない場合は
    /// 手続き生成の仮の姿へ落とす。
    /// 軽量化: 色寄せマテリアルは元のマテリアル名＋色ごとに共有し、
    /// 個体ごとに複製しない（描画回数を増やさない）。
    /// 素材の読み込み先は種類ごとに差し替え可能（くうたびキャラ優先で選定中。
    /// ライセンス確認済み素材が用意できたら種類ごとの表を差し替える）。
    /// クリップ名の違いは種類ごとの別名表で吸収し、無い動きは補助表現へ落とす。
    /// 丸い塊状キャラには手足を付けない（くうたびの絶対決定）。仮の姿も同じ。
    /// クリップ再生は HeroModel と同じ Playables 方式（複製）。
    /// グラフは手動更新で、遠距離の敵は EnemyController が更新を間引く。
    /// </summary>
    public class EnemyModel : MonoBehaviour
    {
        // 種類ごとの素材読み込み先（今は主人公モデル流用のみ。
        // ライセンス確認済み素材が用意できたらここを差し替える）
        private static readonly string[] ResourcePathsByKind =
        {
            "Models/final-boss-form1", // 近接
            "Models/final-boss-form2", // 大型
            "Models/final-boss-form1", // 突進
            "Models/final-boss-form1", // 遠距離
            "Models/final-boss-form1", // 飛行
        };

        // 種類ごとのクリップ別名（くうたびキャラ等、モデルごとにクリップ名が
        // 違う場合にここで吸収する。今は既存モデルの名前が正で、別名は候補）
        private static readonly Dictionary<HeroState, string[]> ClipAliases =
            new Dictionary<HeroState, string[]>
            {
                { HeroState.Idle, new[] { "idle", "stand", "wait" } },
                { HeroState.Walk, new[] { "walk", "move" } },
                { HeroState.Run, new[] { "run", "dash", "chase" } },
                { HeroState.Hover, new[] { "hover", "fly", "float", "idle" } },
                { HeroState.Attack, new[] { "attack", "bite", "hit_attack" } },
                { HeroState.Hit, new[] { "hit", "damage", "hurt" } },
                { HeroState.Death, new[] { "death", "die", "down" } },
                { HeroState.Stomp, new[] { "stomp", "charge_ready", "idle" } },
                { HeroState.ChargeTackle, new[] { "charge_tackle", "tackle", "run" } },
                { HeroState.Breath, new[] { "breath", "spit", "shoot", "attack" } },
                { HeroState.LeapAttack, new[] { "leap_attack", "dive", "attack" } },
            };

        // 色寄せマテリアルの共有キャッシュ（キー: 元マテリアル名＋色）
        private static readonly Dictionary<string, Material> SharedTintMaterials =
            new Dictionary<string, Material>();

        private Transform _visualRoot;
        private GameObject _root;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly Dictionary<HeroState, AnimationClipPlayable> _locomotion =
            new Dictionary<HeroState, AnimationClipPlayable>();
        private readonly Dictionary<HeroState, AnimationClip> _clips =
            new Dictionary<HeroState, AnimationClip>();
        private AnimationClipPlayable _oneShot;
        private bool _hasOneShot;
        private float _oneShotRemaining;
        private float _bobPhase;
        private float _fallbackAction; // 補助表現の進行 0..1（クリップ無し時）
        private HeroState _fallbackState;
        private bool _usingFallbackOneShot;
        private bool _useHoverLocomotion;

        public bool LoadedFromAsset { get; private set; }
        public int ClipCount { get { return _clips.Count; } }

        /// <summary>見た目を組み立てる。kind: 種類、tint: 色寄せ先、scale: 大きさ倍率。</summary>
        public void Init(EnemyKind kind, Color tint, float scale)
        {
            var visualGo = new GameObject("[Kuutabi] EnemyVisual");
            visualGo.transform.SetParent(transform, false);
            _visualRoot = visualGo.transform;

            string resourcePath = ResourcePathsByKind[(int)kind];
            GameObject prefab = null;
            AnimationClip[] clips = null;
            try
            {
                prefab = Resources.Load<GameObject>(resourcePath);
                clips = Resources.LoadAll<AnimationClip>(resourcePath);
            }
            catch (System.Exception)
            {
                prefab = null;
            }

            if (prefab != null)
            {
                _root = Instantiate(prefab, _visualRoot);
                LoadedFromAsset = true;
                ApplyTint(tint);
            }
            else
            {
                _root = BuildPlaceholder(tint, KuutabiConfig.EnemyKindFormIndex[(int)kind]);
                LoadedFromAsset = false;
            }
            _root.name = "[Kuutabi] EnemyBody";
            _root.transform.localPosition = Vector3.zero;
            _root.transform.localRotation = Quaternion.identity;
            _root.transform.localScale = Vector3.one * scale;
            _useHoverLocomotion = kind == EnemyKind.Flying;

            if (clips != null)
            {
                var wanted = new[]
                {
                    HeroState.Idle, HeroState.Walk, HeroState.Run, HeroState.Hover,
                    HeroState.Attack, HeroState.Hit, HeroState.Death,
                    HeroState.Stomp, HeroState.ChargeTackle,
                    HeroState.Breath, HeroState.LeapAttack,
                };
                foreach (var state in wanted)
                {
                    var clip = FindClipWithAliases(clips, state);
                    if (clip != null) _clips[state] = clip;
                }
            }

            SetupPlayables();
        }

        /// <summary>
        /// クリップを探す。まず ClipMap の対応で探し、無ければ別名表で探す。
        /// どちらも無ければ null（補助表現へ落とす）。
        /// </summary>
        private static AnimationClip FindClipWithAliases(AnimationClip[] clips, HeroState state)
        {
            var clip = ClipMap.FindClip(clips, state);
            if (clip != null) return clip;

            string[] aliases;
            if (!ClipAliases.TryGetValue(state, out aliases)) return null;
            foreach (var alias in aliases)
            {
                foreach (var candidate in clips)
                {
                    if (candidate != null &&
                        candidate.name.ToLowerInvariant().Contains(alias))
                    {
                        return candidate;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// 色を寄せたマテリアルを割り当てる。発光・目らしいものは元の色を残す。
        /// 軽量化のため、色寄せマテリアルは元のマテリアル名＋色ごとに共有し、
        /// 個体ごとに複製しない。
        /// </summary>
        private void ApplyTint(Color tint)
        {
            foreach (var renderer in _root.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (mat == null) continue;
                    string lower = mat.name.ToLowerInvariant();
                    if (lower.Contains("glow") || lower.Contains("eye") || lower.Contains("core"))
                        continue;
                    materials[i] = SharedTintMaterial(mat, tint);
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static Material SharedTintMaterial(Material source, Color tint)
        {
            string key = source.name + "|" +
                tint.r.ToString("F3") + "," + tint.g.ToString("F3") + "," +
                tint.b.ToString("F3");
            Material shared;
            if (SharedTintMaterials.TryGetValue(key, out shared) && shared != null)
                return shared;

            shared = new Material(source);
            if (shared.HasProperty("_BaseColor"))
            {
                var c = shared.GetColor("_BaseColor");
                var mixed = Color.Lerp(c, tint, 0.55f);
                mixed.a = c.a;
                shared.SetColor("_BaseColor", mixed);
            }
            else if (shared.HasProperty("_Color"))
            {
                var c = shared.GetColor("_Color");
                var mixed = Color.Lerp(c, tint, 0.55f);
                mixed.a = c.a;
                shared.SetColor("_Color", mixed);
            }
            SharedTintMaterials[key] = shared;
            return shared;
        }

        private GameObject BuildPlaceholder(Color tint, int formIndex)
        {
            // 素材が読めない場合の仮の姿（色違いカプセル＋目。手足は付けない）
            var root = new GameObject("Placeholder");
            root.transform.SetParent(_visualRoot, false);
            float height = KuutabiConfig.FormHeight[formIndex];

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            body.transform.localScale = new Vector3(height * 0.52f, height * 0.5f, height * 0.52f);
            Object.Destroy(body.GetComponent<Collider>());
            var bodyMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            bodyMat.color = tint;
            if (bodyMat.HasProperty("_BaseColor")) bodyMat.SetColor("_BaseColor", tint);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            var eyeColor = new Color(1f, 0.85f, 0.3f);
            eyeMat.color = eyeColor;
            if (eyeMat.HasProperty("_BaseColor")) eyeMat.SetColor("_BaseColor", eyeColor);
            for (int i = -1; i <= 1; i += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = "Eye";
                eye.transform.SetParent(root.transform, false);
                eye.transform.localPosition = new Vector3(
                    i * height * 0.11f, height * 0.72f, height * 0.24f);
                eye.transform.localScale = Vector3.one * height * 0.09f;
                Object.Destroy(eye.GetComponent<Collider>());
                eye.GetComponent<MeshRenderer>().sharedMaterial = eyeMat;
            }
            return root;
        }

        private void SetupPlayables()
        {
            if (_clips.Count == 0) return;
            try
            {
                var animator = _root.GetComponentInChildren<Animator>();
                if (animator == null) animator = _root.AddComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;

                _graph = PlayableGraph.Create("KuutabiEnemy");
                // 手動更新にして、遠距離では EnemyController が間引けるようにする
                _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(_graph, "Animation", animator);
                // 入力: 0=idle, 1=walk, 2=run, 3=一回再生
                _mixer = AnimationMixerPlayable.Create(_graph, 4);
                output.SetSourcePlayable(_mixer);

                ConnectLocomotion(_useHoverLocomotion ? HeroState.Hover : HeroState.Idle, 0);
                ConnectLocomotion(HeroState.Walk, 1);
                ConnectLocomotion(HeroState.Run, 2);
                _mixer.SetInputWeight(0, 1f);
                _graph.Play();
            }
            catch (System.Exception)
            {
                if (_graph.IsValid()) _graph.Destroy();
                _locomotion.Clear();
            }
        }

        private void ConnectLocomotion(HeroState state, int inputIndex)
        {
            AnimationClip clip;
            if (!_clips.TryGetValue(state, out clip) || clip == null) return;
            var playable = AnimationClipPlayable.Create(_graph, clip);
            playable.SetApplyFootIK(false);
            _graph.Connect(playable, 0, _mixer, inputIndex);
            _locomotion[state] = playable;
        }

        /// <summary>
        /// 移動速度に応じた idle/walk/run ブレンドとグラフ更新。
        /// speedRatio: 0=停止, 0.5=徘徊速度, 1=追跡速度の目安。
        /// deltaTime は間引き時は溜めた分をまとめて渡す。
        /// </summary>
        public void SetLocomotion(float speedRatio, float deltaTime, bool useHover = false)
        {
            if (_hasOneShot)
            {
                _oneShotRemaining -= deltaTime;
                if (_oneShotRemaining <= 0f) { _hasOneShot = false; _usingFallbackOneShot = false; }
            }

            bool hasWalk = _locomotion.ContainsKey(HeroState.Walk);
            bool hasRun = _locomotion.ContainsKey(HeroState.Run);
            bool hasIdle = _locomotion.ContainsKey(HeroState.Idle) ||
                           _locomotion.ContainsKey(HeroState.Hover);

            if (_graph.IsValid() && _mixer.IsValid())
            {
                float idleW = 0f, walkW = 0f, runW = 0f;
                if (speedRatio < 0.5f)
                {
                    float t = speedRatio / 0.5f;
                    idleW = 1f - t;
                    walkW = t;
                }
                else
                {
                    float t = (speedRatio - 0.5f) / 0.5f;
                    walkW = 1f - t;
                    runW = t;
                }
                if (!hasWalk) { idleW += walkW; walkW = 0f; }
                if (!hasRun) { walkW += runW; runW = 0f; }
                if (!hasIdle) { walkW += idleW; idleW = 0f; }

                float locomotionScale = _hasOneShot ? 0f : 1f;
                _mixer.SetInputWeight(0, idleW * locomotionScale);
                _mixer.SetInputWeight(1, walkW * locomotionScale);
                _mixer.SetInputWeight(2, runW * locomotionScale);
                _mixer.SetInputWeight(3, _hasOneShot ? 1f : 0f);

                foreach (var pair in _locomotion)
                {
                    var info = ClipMap.Info(pair.Key);
                    if (info.Loop && info.DurationSeconds > 0f &&
                        pair.Value.GetTime() > info.DurationSeconds)
                    {
                        pair.Value.SetTime(pair.Value.GetTime() % info.DurationSeconds);
                    }
                }

                _graph.Evaluate(deltaTime);
            }

            UpdateFallbackMotion(speedRatio, deltaTime, hasWalk, useHover);
        }

        /// <summary>attack / hit / death を一回再生する。クリップが無ければ補助表現で代用する。</summary>
        public void PlayOneShot(HeroState state)
        {
            AnimationClip clip;
            if (_graph.IsValid() && _clips.TryGetValue(state, out clip) && clip != null)
            {
                try
                {
                    // 接続状態の正はミキサー側で確認する。_hasOneShotは
                    // 再生終了でfalseになるが入力3の接続は残るため、
                    // フラグだけで判定すると次回Connectで
                    // "Cannot connect input 3, it is already connected" になる。
                    if (_mixer.GetInput(3).IsValid())
                        _graph.Disconnect(_mixer, 3);
                    if (_oneShot.IsValid()) _oneShot.Destroy();
                    _oneShot = AnimationClipPlayable.Create(_graph, clip);
                    _oneShot.SetApplyFootIK(false);
                    _graph.Connect(_oneShot, 0, _mixer, 3);
                    _oneShot.SetTime(0);
                    _oneShot.Play();
                    float duration = ClipMap.Info(state).DurationSeconds;
                    if (duration <= 0f) duration = clip.length;
                    _oneShotRemaining = duration;
                    _hasOneShot = true;
                    _usingFallbackOneShot = false;
                    return;
                }
                catch (System.Exception)
                {
                    _hasOneShot = false;
                }
            }

            // クリップが無い場合の補助表現
            _fallbackState = state;
            _fallbackAction = 0f;
            float fallbackDuration = ClipMap.Info(state).DurationSeconds;
            _oneShotRemaining = fallbackDuration > 0f ? fallbackDuration : 0.8f;
            _hasOneShot = true;
            _usingFallbackOneShot = true;
        }

        /// <summary>死亡表示の切り替え。消えている間は見た目ごと隠す。</summary>
        public void SetVisible(bool visible)
        {
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(visible);
        }

        /// <summary>復活時に姿勢と一回再生を初期化する。</summary>
        public void ResetPose()
        {
            _hasOneShot = false;
            // 入力3の接続も残さない(次回PlayOneShotのConnect競合防止)
            if (_graph.IsValid() && _mixer.IsValid() && _mixer.GetInput(3).IsValid())
                _graph.Disconnect(_mixer, 3);
            if (_oneShot.IsValid()) _oneShot.Destroy();
            _fallbackAction = 0f;
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }
            SetVisible(true);
        }

        private void UpdateFallbackMotion(float speedRatio, float deltaTime, bool hasWalkClip, bool useHover)
        {
            if (_visualRoot == null) return;

            if (_hasOneShot && _usingFallbackOneShot)
            {
                // クリップ無しの一回再生代用: 攻撃は前へ踏み込み、被弾はのけぞり、死亡は倒れる
                float duration = Mathf.Max(0.1f, _oneShotRemaining + deltaTime);
                _fallbackAction = Mathf.Clamp01(_fallbackAction + deltaTime / duration);
                float t = _fallbackAction;
                if (_fallbackState == HeroState.Attack)
                {
                    float lunge = Mathf.Sin(t * Mathf.PI) * 0.45f;
                    _visualRoot.localPosition = new Vector3(0f, 0f, lunge);
                    _visualRoot.localRotation = Quaternion.Euler(18f * Mathf.Sin(t * Mathf.PI), 0f, 0f);
                }
                else if (_fallbackState == HeroState.Hit)
                {
                    float lean = -14f * Mathf.Sin(t * Mathf.PI);
                    _visualRoot.localPosition = Vector3.zero;
                    _visualRoot.localRotation = Quaternion.Euler(lean, 0f, 0f);
                }
                else if (_fallbackState == HeroState.Death)
                {
                    _visualRoot.localPosition = Vector3.zero;
                    _visualRoot.localRotation = Quaternion.Euler(-90f * t, 0f, 0f);
                }
                else
                {
                    // stomp / charge_tackle / breath / leap_attack 等の代用: 前へ踏み込む
                    float lunge = Mathf.Sin(t * Mathf.PI) * 0.45f;
                    _visualRoot.localPosition = new Vector3(0f, 0f, lunge);
                    _visualRoot.localRotation = Quaternion.Euler(18f * Mathf.Sin(t * Mathf.PI), 0f, 0f);
                }
                return;
            }

            if (useHover && !_locomotion.ContainsKey(HeroState.Hover) && !_hasOneShot)
            {
                // hoverクリップが無い飛行型の代用: ゆっくり上下する
                _bobPhase += deltaTime * 3f;
                _visualRoot.localPosition = new Vector3(0f, Mathf.Sin(_bobPhase) * 0.15f, 0f);
                _visualRoot.localRotation = Quaternion.Euler(8f, 0f, Mathf.Sin(_bobPhase) * 3f);
            }
            else if (!hasWalkClip && speedRatio > 0.03f)
            {
                _bobPhase += deltaTime * (6f + speedRatio * 6f);
                float bob = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.08f;
                _visualRoot.localPosition = new Vector3(0f, bob, 0f);
                _visualRoot.localRotation = Quaternion.Euler(
                    6f + speedRatio * 6f, 0f, Mathf.Sin(_bobPhase) * 3f);
            }
            else if (!_hasOneShot)
            {
                _visualRoot.localPosition = Vector3.Lerp(
                    _visualRoot.localPosition, Vector3.zero, deltaTime * 10f);
                _visualRoot.localRotation = Quaternion.Slerp(
                    _visualRoot.localRotation, Quaternion.identity, deltaTime * 10f);
            }
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
