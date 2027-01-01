using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KuutabiOpenWorld.Enemy
{
    /// <summary>
    /// 敵の見た目とクリップ再生（ENEMY-DESIGN.md）。
    /// 専用素材が無いため主人公第一形態モデルを流用し、マテリアル複製で
    /// 色違いにする。読み込めない場合は手続き生成の仮の姿へ落とす。
    /// クリップ再生は HeroModel と同じ Playables 方式（複製）。
    /// グラフは手動更新で、遠距離の敵は EnemyController が更新を間引く。
    /// </summary>
    public class EnemyModel : MonoBehaviour
    {
        private const string ResourcePath = "Models/final-boss-form1";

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

        public bool LoadedFromAsset { get; private set; }
        public int ClipCount { get { return _clips.Count; } }

        /// <summary>見た目を組み立てる。tint: 色寄せ先、scale: 大きさ倍率。</summary>
        public void Init(Color tint, float scale)
        {
            var visualGo = new GameObject("[Kuutabi] EnemyVisual");
            visualGo.transform.SetParent(transform, false);
            _visualRoot = visualGo.transform;

            GameObject prefab = null;
            AnimationClip[] clips = null;
            try
            {
                prefab = Resources.Load<GameObject>(ResourcePath);
                clips = Resources.LoadAll<AnimationClip>(ResourcePath);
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
                _root = BuildPlaceholder(tint);
                LoadedFromAsset = false;
            }
            _root.name = "[Kuutabi] EnemyBody";
            _root.transform.localPosition = Vector3.zero;
            _root.transform.localRotation = Quaternion.identity;
            _root.transform.localScale = Vector3.one * scale;

            if (clips != null)
            {
                var wanted = new[]
                {
                    HeroState.Idle, HeroState.Walk, HeroState.Run,
                    HeroState.Attack, HeroState.Hit, HeroState.Death,
                };
                foreach (var state in wanted)
                {
                    var clip = ClipMap.FindClip(clips, state);
                    if (clip != null) _clips[state] = clip;
                }
            }

            SetupPlayables();
        }

        /// <summary>マテリアルを複製して色を寄せる。発光・目らしいものは元の色を残す。</summary>
        private void ApplyTint(Color tint)
        {
            foreach (var renderer in _root.GetComponentsInChildren<Renderer>())
            {
                // renderer.materials は複製を返すので素材側は変わらない
                var materials = renderer.materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (mat == null) continue;
                    string lower = mat.name.ToLowerInvariant();
                    if (lower.Contains("glow") || lower.Contains("eye") || lower.Contains("core"))
                        continue;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        var c = mat.GetColor("_BaseColor");
                        var mixed = Color.Lerp(c, tint, 0.55f);
                        mixed.a = c.a;
                        mat.SetColor("_BaseColor", mixed);
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        var c = mat.GetColor("_Color");
                        var mixed = Color.Lerp(c, tint, 0.55f);
                        mixed.a = c.a;
                        mat.SetColor("_Color", mixed);
                    }
                }
                renderer.materials = materials;
            }
        }

        private GameObject BuildPlaceholder(Color tint)
        {
            // 素材が読めない場合の仮の姿（色違いカプセル＋目）
            var root = new GameObject("Placeholder");
            root.transform.SetParent(_visualRoot, false);
            float height = KuutabiConfig.FormHeight[0];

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

                ConnectLocomotion(HeroState.Idle, 0);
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
        public void SetLocomotion(float speedRatio, float deltaTime)
        {
            if (_hasOneShot)
            {
                _oneShotRemaining -= deltaTime;
                if (_oneShotRemaining <= 0f) { _hasOneShot = false; _usingFallbackOneShot = false; }
            }

            bool hasWalk = _locomotion.ContainsKey(HeroState.Walk);
            bool hasRun = _locomotion.ContainsKey(HeroState.Run);
            bool hasIdle = _locomotion.ContainsKey(HeroState.Idle);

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

            UpdateFallbackMotion(speedRatio, deltaTime, hasWalk);
        }

        /// <summary>attack / hit / death を一回再生する。クリップが無ければ補助表現で代用する。</summary>
        public void PlayOneShot(HeroState state)
        {
            AnimationClip clip;
            if (_graph.IsValid() && _clips.TryGetValue(state, out clip) && clip != null)
            {
                try
                {
                    if (_hasOneShot && _oneShot.IsValid())
                    {
                        _graph.Disconnect(_mixer, 3);
                        _oneShot.Destroy();
                    }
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
            _fallbackAction = 0f;
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }
            SetVisible(true);
        }

        private void UpdateFallbackMotion(float speedRatio, float deltaTime, bool hasWalkClip)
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
                return;
            }

            if (!hasWalkClip && speedRatio > 0.03f)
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
