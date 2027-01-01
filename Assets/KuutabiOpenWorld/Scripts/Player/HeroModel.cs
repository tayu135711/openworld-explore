using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KuutabiOpenWorld.Player
{
    /// <summary>
    /// 主人公モデル（第一形態・第二形態）の読み込みとクリップ再生。
    /// 素材は Resources/Models/final-boss-form1・form2（42モーション版）。
    /// glTFast未導入などで読み込めない場合は仮の姿を出し、世界は止めない。
    /// クリップ再生はPlayables（idle/walk/runの速度ブレンド＋一回再生）。
    /// クリップが無い場合は体の上下動・傾きの補助表現へ落とす。
    /// </summary>
    public class HeroModel : MonoBehaviour
    {
        private class FormRig
        {
            public GameObject Root;
            public bool LoadedFromAsset;
            public PlayableGraph Graph;
            public AnimationMixerPlayable Mixer;
            public readonly Dictionary<HeroState, AnimationClipPlayable> Locomotion =
                new Dictionary<HeroState, AnimationClipPlayable>();
            public readonly Dictionary<HeroState, AnimationClip> Clips =
                new Dictionary<HeroState, AnimationClip>();
            public AnimationClipPlayable OneShot;
            public bool HasOneShot;
            public float OneShotEndsAt;
        }

        private static readonly string[] ResourcePaths =
        {
            "Models/final-boss-form1",
            "Models/final-boss-form2",
        };

        private readonly FormRig[] _forms = new FormRig[2];
        private Transform _visualRoot;
        private int _currentForm;
        private float _bobPhase;
        private bool _usingFallbackMotion;

        public bool AnyAssetLoaded { get; private set; }
        public bool AnyClipsMissing { get; private set; }
        public string LoadSummary { get; private set; } = "";

        public void Init(Transform visualRoot)
        {
            _visualRoot = visualRoot;
            var summary = new List<string>();
            for (int form = 0; form < 2; form++)
            {
                _forms[form] = BuildForm(form);
                string formName = form == 0 ? "第一形態" : "第二形態";
                int clipCount = _forms[form].Clips.Count;
                if (_forms[form].LoadedFromAsset && clipCount == 0) AnyClipsMissing = true;
                summary.Add(_forms[form].LoadedFromAsset
                    ? formName + ": 素材OK（クリップ" + clipCount + "本）"
                    : formName + ": 仮の姿");
                if (_forms[form].LoadedFromAsset) AnyAssetLoaded = true;
            }
            LoadSummary = string.Join(" / ", summary.ToArray());
            SetForm(0);
        }

        private FormRig BuildForm(int form)
        {
            var rig = new FormRig();
            GameObject prefab = null;
            AnimationClip[] clips = null;
            try
            {
                prefab = Resources.Load<GameObject>(ResourcePaths[form]);
                clips = Resources.LoadAll<AnimationClip>(ResourcePaths[form]);
            }
            catch (System.Exception)
            {
                prefab = null;
            }

            if (prefab != null)
            {
                rig.Root = Instantiate(prefab, _visualRoot);
                rig.LoadedFromAsset = true;
            }
            else
            {
                rig.Root = BuildPlaceholder(form);
                rig.LoadedFromAsset = false;
            }
            rig.Root.name = form == 0 ? "[Kuutabi] HeroForm1" : "[Kuutabi] HeroForm2";
            rig.Root.transform.localPosition = Vector3.zero;
            rig.Root.transform.localRotation = Quaternion.identity;
            rig.Root.transform.localScale = Vector3.one;

            if (clips != null)
            {
                foreach (var state in ClipMap.AllStates)
                {
                    var clip = ClipMap.FindClip(clips, state);
                    if (clip != null) rig.Clips[state] = clip;
                }
            }

            SetupPlayables(rig, form);
            return rig;
        }

        private GameObject BuildPlaceholder(int form)
        {
            // glTFast未導入時の仮の姿（濃紫の体＋光る目）。素材が読めれば使われない。
            var root = new GameObject("Placeholder");
            root.transform.SetParent(_visualRoot, false);
            float height = KuutabiConfig.FormHeight[form];

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            body.transform.localScale = new Vector3(height * 0.52f, height * 0.5f, height * 0.52f);
            Object.Destroy(body.GetComponent<Collider>());
            var bodyMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var bodyColor = new Color(0.32f, 0.20f, 0.48f);
            bodyMat.color = bodyColor;
            if (bodyMat.HasProperty("_BaseColor")) bodyMat.SetColor("_BaseColor", bodyColor);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var eyeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
            var eyeColor = new Color(0.65f, 1f, 0.55f);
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

        private void SetupPlayables(FormRig rig, int form)
        {
            if (rig.Clips.Count == 0) return;
            try
            {
                var animator = rig.Root.GetComponentInChildren<Animator>();
                if (animator == null) animator = rig.Root.AddComponent<Animator>();
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;

                rig.Graph = PlayableGraph.Create("KuutabiHeroForm" + (form + 1));
                rig.Graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var output = AnimationPlayableOutput.Create(rig.Graph, "Animation", animator);
                // 入力: 0=idle, 1=walk, 2=run, 3=一回再生
                rig.Mixer = AnimationMixerPlayable.Create(rig.Graph, 4);
                output.SetSourcePlayable(rig.Mixer);

                ConnectLocomotion(rig, HeroState.Idle, 0);
                ConnectLocomotion(rig, HeroState.Walk, 1);
                ConnectLocomotion(rig, HeroState.Run, 2);
                rig.Mixer.SetInputWeight(0, 1f);
                rig.Graph.Play();
            }
            catch (System.Exception)
            {
                // 再生基盤が作れなくても補助表現で動かす
                if (rig.Graph.IsValid()) rig.Graph.Destroy();
                rig.Locomotion.Clear();
            }
        }

        private void ConnectLocomotion(FormRig rig, HeroState state, int inputIndex)
        {
            AnimationClip clip;
            if (!rig.Clips.TryGetValue(state, out clip) || clip == null) return;
            var playable = AnimationClipPlayable.Create(rig.Graph, clip);
            playable.SetApplyFootIK(false);
            rig.Graph.Connect(playable, 0, rig.Mixer, inputIndex);
            rig.Locomotion[state] = playable;
        }

        public void SetForm(int form)
        {
            _currentForm = form;
            for (int i = 0; i < 2; i++)
            {
                if (_forms[i] == null || _forms[i].Root == null) continue;
                _forms[i].Root.SetActive(i == form);
                if (_forms[i].Graph.IsValid())
                {
                    if (i == form) _forms[i].Graph.Play();
                    else _forms[i].Graph.Stop();
                }
            }
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _visualRoot.localRotation = Quaternion.identity;
            }
        }

        /// <summary>移動速度に応じた idle/walk/run ブレンド。speedRatio: 0=停止, 0.5=歩行, 1=走行の目安。</summary>
        public void SetLocomotion(float speedRatio, float deltaTime)
        {
            var rig = _forms[_currentForm];
            bool hasWalk = rig.Locomotion.ContainsKey(HeroState.Walk);
            bool hasRun = rig.Locomotion.ContainsKey(HeroState.Run);
            bool hasIdle = rig.Locomotion.ContainsKey(HeroState.Idle);
            _usingFallbackMotion = !hasWalk && speedRatio > 0.03f;

            if (rig.Graph.IsValid() && rig.Mixer.IsValid())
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

                bool oneShotPlaying = rig.HasOneShot && Time.time < rig.OneShotEndsAt;
                float locomotionScale = oneShotPlaying ? 0f : 1f;
                rig.Mixer.SetInputWeight(0, idleW * locomotionScale);
                rig.Mixer.SetInputWeight(1, walkW * locomotionScale);
                rig.Mixer.SetInputWeight(2, runW * locomotionScale);
                rig.Mixer.SetInputWeight(3, oneShotPlaying ? 1f : 0f);

                // 歩幅に合わせた再生速度（足滑り対策）。
                // speedRatio 0.5=歩行速度、1=走行速度の目安に合わせる。
                AnimationClipPlayable walkPlayable;
                if (rig.Locomotion.TryGetValue(HeroState.Walk, out walkPlayable))
                {
                    walkPlayable.SetSpeed(speedRatio > 0.03f
                        ? Mathf.Clamp(speedRatio / 0.5f, 0.6f, 1.6f)
                        : 1f);
                }
                AnimationClipPlayable runPlayable;
                if (rig.Locomotion.TryGetValue(HeroState.Run, out runPlayable))
                {
                    runPlayable.SetSpeed(speedRatio > 0.03f
                        ? Mathf.Clamp(speedRatio, 0.6f, 1.6f)
                        : 1f);
                }

                // ループの継ぎ目対策として、長さを超えたら巻き戻す
                foreach (var pair in rig.Locomotion)
                {
                    var info = ClipMap.Info(pair.Key);
                    if (info.Loop && info.DurationSeconds > 0f &&
                        pair.Value.GetTime() > info.DurationSeconds)
                    {
                        pair.Value.SetTime(pair.Value.GetTime() % info.DurationSeconds);
                    }
                }
            }

            // クリップが無い場合の補助表現（上下動と前傾）。本線ではない。
            if (_visualRoot != null)
            {
                if (_usingFallbackMotion)
                {
                    _bobPhase += deltaTime * (6f + speedRatio * 6f);
                    float bob = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.09f * KuutabiConfig.FormHeight[_currentForm] * 0.5f;
                    _visualRoot.localPosition = new Vector3(0f, bob, 0f);
                    _visualRoot.localRotation = Quaternion.Euler(6f + speedRatio * 6f, 0f, Mathf.Sin(_bobPhase) * 3f);
                }
                else
                {
                    _visualRoot.localPosition = Vector3.Lerp(
                        _visualRoot.localPosition, Vector3.zero, deltaTime * 10f);
                    _visualRoot.localRotation = Quaternion.Slerp(
                        _visualRoot.localRotation, Quaternion.identity, deltaTime * 10f);
                }
            }
        }

        /// <summary>attack / skill / jump / roar / エモート等を一回再生する。クリップが無ければ何もしない。</summary>
        public bool PlayOneShot(HeroState state)
        {
            var rig = _forms[_currentForm];
            AnimationClip clip;
            if (!rig.Graph.IsValid() || !rig.Clips.TryGetValue(state, out clip) || clip == null)
                return false;
            try
            {
                if (rig.HasOneShot && rig.OneShot.IsValid())
                {
                    rig.Graph.Disconnect(rig.Mixer, 3);
                    rig.OneShot.Destroy();
                }
                rig.OneShot = AnimationClipPlayable.Create(rig.Graph, clip);
                rig.OneShot.SetApplyFootIK(false);
                rig.Graph.Connect(rig.OneShot, 0, rig.Mixer, 3);
                rig.OneShot.SetTime(0);
                rig.OneShot.Play();
                rig.HasOneShot = true;
                float duration = ClipMap.Info(state).DurationSeconds;
                if (duration <= 0f) duration = clip.length;
                rig.OneShotEndsAt = Time.time + duration;
                return true;
            }
            catch (System.Exception)
            {
                rig.HasOneShot = false;
                return false;
            }
        }

        private void OnDestroy()
        {
            foreach (var rig in _forms)
            {
                if (rig != null && rig.Graph.IsValid()) rig.Graph.Destroy();
            }
        }
    }
}
