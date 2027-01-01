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
            public AnimationClipPlayable PreviousOneShot;
            public bool HasPreviousOneShot;
            public int OneShotSlot = 3;
            public float CrossFadeTimer;
            public bool HasOneShot;
            public HeroState OneShotState;
            public float OneShotStartedAt;
            public float OneShotEndsAt;
            public float OneShotDuration;
            public float OneShotFadeIn;
            public float OneShotFadeOut;
            public float OneShotWeight;
            public float OneShotClipDuration;
            // 骨格相当の仕組み: 名前付きパーツへの参照と平滑化の内部状態。
            // 素材にノードが無ければ空のまま通常動作する。
            public readonly Dictionary<string, Transform> Nodes =
                new Dictionary<string, Transform>();
            public readonly Dictionary<string, Quaternion> SmoothState =
                new Dictionary<string, Quaternion>();
            public readonly Dictionary<string, Quaternion> BaseRotation =
                new Dictionary<string, Quaternion>();
            public readonly Dictionary<string, Quaternion> LastApplied =
                new Dictionary<string, Quaternion>();
            public Vector3 HipsBasePosition;
            public Vector3 HipsLastAppliedPosition;
            public bool HipsPositionKnown;
        }

        // 補助回転・平滑化の対象ノード（素材の名前付きパーツ階層）。
        // 処理順は親→子（hips→torso→腕）で、捻りが伝わる形にする。
        private static readonly string[] RigNodeNames =
        {
            "hips", "torso", "head", "jaw", "core",
            "shoulderR", "upperArmR", "forearmR", "handR",
            "shoulderL", "upperArmL", "forearmL", "handL",
            "legR", "legL",
        };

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
        private float _smoothedSpeedRatio;
        private float _oneShotBaseSpeed = 1f;
        private float _hitStopUntil;
        private float _hitStopScale = 1f;
        // 補助姿勢（コンボの振り・溜め・反動）の重み。中断時に跳ねないようフェードする。
        private float _auxWeight;
        private int _lastComboStep = -1;
        private float _lastComboProgress;
        private float _lastChargeAmount;
        private float _recoilTimer;
        private float _recoilStrength;
        private float _walkPhase;
        private float _gaitPhase;      // 歩行周期の位相(0〜1)。walk/run共通で位相をそろえる
        private float _gaitWeight;     // 歩行補助(脚・腕振り)の効き(0〜1)
        // 二次動作のばね状態（x=前後, y=捻り、度）
        private Vector2 _headSpring;
        private Vector2 _headSpringVelocity;
        private Vector2 _jawSpring;
        private Vector2 _jawSpringVelocity;
        private Vector2 _coreSpring;
        private Vector2 _coreSpringVelocity;

        public bool AnyAssetLoaded { get; private set; }
        public bool AnyClipsMissing { get; private set; }
        public string LoadSummary { get; private set; } = "";

        /// <summary>一回再生（攻撃・技・ジャンプ等）が再生中か。コンボのつながり判定用。</summary>
        public bool IsOneShotPlaying
        {
            get
            {
                var rig = _forms[_currentForm];
                return rig != null && rig.HasOneShot && rig.OneShot.IsValid()
                    && rig.OneShotClipDuration > 0f
                    && rig.OneShot.GetTime() < rig.OneShotClipDuration - 0.001f;
            }
        }

        /// <summary>再生中の一回再生の状態。再生中でなければ Idle を返す。</summary>
        public HeroState OneShotState
        {
            get { return IsOneShotPlaying ? _forms[_currentForm].OneShotState : HeroState.Idle; }
        }

        /// <summary>一回再生の進み具合（0〜1）。コンボ先行入力の判定用。</summary>
        public float OneShotProgress
        {
            get
            {
                var rig = _forms[_currentForm];
                if (rig == null || !rig.HasOneShot || !rig.OneShot.IsValid()
                    || rig.OneShotClipDuration <= 0f) return 1f;
                // 緩急で再生速度が変わるため、進み具合は実時間ではなく
                // クリップ自体の再生位置で測る（つなぎ判定も再生位置基準）。
                return Mathf.Clamp01((float)rig.OneShot.GetTime() / rig.OneShotClipDuration);
            }
        }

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
                DeepenMaterials(rig.Root);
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

            FindRigNodes(rig);
            SetupPlayables(rig, form);
            return rig;
        }


        /// <summary>名前付きパーツ階層から関節ノードを探す。無ければ補助なしで通常動作。</summary>
        private static void FindRigNodes(FormRig rig)
        {
            if (rig.Root == null) return;
            var transforms = rig.Root.GetComponentsInChildren<Transform>(true);
            foreach (var name in RigNodeNames)
            {
                Transform found = null;
                foreach (var candidate in transforms)
                {
                    if (candidate.name == name) { found = candidate; break; }
                }
                if (found == null)
                {
                    foreach (var candidate in transforms)
                    {
                        if (candidate.name.StartsWith(name)) { found = candidate; break; }
                    }
                }
                if (found != null) rig.Nodes[name] = found;
            }
        }

        /// <summary>コンボ段番号（0〜3）。コンボ以外は-1。</summary>
        private static int ComboStepOf(HeroState state)
        {
            if (state == HeroState.Attack) return 0;
            if (state == HeroState.ClawSwipe) return 1;
            if (state == HeroState.Kick) return 2;
            if (state == HeroState.HeavySlam) return 3;
            return -1;
        }

        /// <summary>
        /// コンボの緩急（再生速度倍率）。溜めはゆっくり、振り下ろしは速く、
        /// 命中点の間は遅く、戻りはゆっくり。区間境界は短く補間して速度の角を丸める。
        /// </summary>
        private static float ComboTempoMultiplier(int step, float progress)
        {
            float windupEnd = KuutabiConfig.ComboWindupEnd[step];
            float hit = KuutabiConfig.ComboHitProgress[step];
            float holdEnd = KuutabiConfig.ComboHoldEnd[step];
            float speed;
            if (progress < windupEnd) speed = KuutabiConfig.ComboWindupSpeed[step];
            else if (progress < hit) speed = KuutabiConfig.ComboStrikeSpeed[step];
            else if (progress < holdEnd) speed = KuutabiConfig.ComboHoldSpeed[step];
            else speed = KuutabiConfig.ComboRecoverySpeed[step];
            // 境界の前後0.03だけ隣の区間と混ぜ、急な速度変化でかくかくしないようにする
            const float blend = 0.03f;
            speed = BlendTempo(speed, KuutabiConfig.ComboWindupSpeed[step],
                KuutabiConfig.ComboStrikeSpeed[step], progress, windupEnd, blend);
            speed = BlendTempo(speed, KuutabiConfig.ComboStrikeSpeed[step],
                KuutabiConfig.ComboHoldSpeed[step], progress, hit, blend);
            speed = BlendTempo(speed, KuutabiConfig.ComboHoldSpeed[step],
                KuutabiConfig.ComboRecoverySpeed[step], progress, holdEnd, blend);
            return speed;
        }

        private static float BlendTempo(float current, float before, float after,
            float progress, float boundary, float blend)
        {
            if (progress < boundary - blend || progress > boundary + blend) return current;
            float t = Mathf.Clamp01((progress - (boundary - blend)) / (blend * 2f));
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(before, after, t);
        }

        /// <summary>
        /// 振りの時間カーブ。-1=振り上げ最大、+1=振り下ろし最大（判定の瞬間）。
        /// 冒頭に小さな逆引き（予備動作）、振り切り直後に余韻の行き過ぎを入れる。
        /// delay（再生位置の割合）で振り上げの到達をノードごとに遅らせ、
        /// 肩→上腕→前腕→手と連鎖させる（しなり）。ただし振り下ろし区間は
        /// 遅延分だけ圧縮し、全ノードが判定（ComboHitProgress）の瞬間に
        /// 振り切り位置(+1)へそろう。単に全体を遅らせると手先が判定の後まで
        /// 振り上げ側に残るため（QA指摘）、遅れた分は速い追いつきで取り戻す。
        /// 余韻（行き過ぎ）の頂点だけは遅延の半分だけ後へずらし、鞭の残りを出す。
        /// </summary>
        private static float SwingCurve(int step, float progress, float delay)
        {
            float p = Mathf.Clamp01(progress);
            float windupEnd = KuutabiConfig.ComboWindupEnd[step];
            float hit = KuutabiConfig.ComboHitProgress[step];
            float holdEnd = KuutabiConfig.ComboHoldEnd[step];
            float anticipation = KuutabiConfig.ComboAnticipationRatio;
            // ノードごとの区切り。振り上げ到達は遅れるが、判定位置は全ノード共通。
            float nodeAnticipation = anticipation + delay * 0.5f;
            float nodeWindupEnd = Mathf.Min(windupEnd + delay, hit - 0.02f);
            if (p < nodeAnticipation)
            {
                // 予備動作: 振り上げる前に小さく逆（前）へ引く
                return Mathf.Sin(p / nodeAnticipation * Mathf.PI)
                    * KuutabiConfig.ComboAnticipationScale;
            }
            if (p < nodeWindupEnd)
            {
                float t = (p - nodeAnticipation)
                    / Mathf.Max(0.01f, nodeWindupEnd - nodeAnticipation);
                t = t * t * (3f - 2f * t);
                return Mathf.Lerp(0f, -1f, t);
            }
            if (p < hit)
            {
                // 振り下ろしは加速しながら頂点へ（等速の直線移動にしない）。
                // 遅れたノードほど区間が短く、速く追いついて判定でそろう。
                float t = (p - nodeWindupEnd) / Mathf.Max(0.01f, hit - nodeWindupEnd);
                return Mathf.Lerp(-1f, 1f, Mathf.Pow(t, 1.7f));
            }
            float overshootEnd = hit + 0.06f + delay * 0.5f;
            if (p < overshootEnd)
            {
                float t = (p - hit) / Mathf.Max(0.01f, overshootEnd - hit);
                return Mathf.Lerp(1f, KuutabiConfig.ComboOvershootScale,
                    Mathf.Sin(t * Mathf.PI * 0.5f));
            }
            float nodeHoldEnd = holdEnd + delay;
            if (p < nodeHoldEnd)
            {
                float t = (p - overshootEnd) / Mathf.Max(0.01f, nodeHoldEnd - overshootEnd);
                return Mathf.Lerp(KuutabiConfig.ComboOvershootScale, 1f, t);
            }
            float recoveryEnd = Mathf.Min(1f, 0.97f + delay);
            float recovery = Mathf.Clamp01(
                (p - nodeHoldEnd) / Mathf.Max(0.01f, recoveryEnd - nodeHoldEnd));
            recovery = recovery * recovery * (3f - 2f * recovery);
            return Mathf.Lerp(1f, 0f, recovery);
        }

        /// <summary>ベノムノヴァ発射の反動（体のけぞり・腕の跳ね上がり）を入れる。</summary>
        public void PlayRecoil(float strength)
        {
            _recoilStrength = Mathf.Max(0f, strength);
            _recoilTimer = KuutabiConfig.VenomNovaRecoilSeconds;
        }

        /// <summary>
        /// 主人公の色が薄く見える対策。マテリアルを複製してから彩度を上げ明度を少し下げ、
        /// 共有マテリアル（素材アセット）は変更しない。発光部（glow系・エミッション有り）と
        /// 半透明マテリアルは潰さないよう触らない。
        /// </summary>
        private static void DeepenMaterials(GameObject root)
        {
            var clones = new Dictionary<Material, Material>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null) continue;
                    Material clone;
                    if (!clones.TryGetValue(source, out clone))
                    {
                        clone = DeepenMaterial(source);
                        clones[source] = clone;
                    }
                    if (clone != null && clone != source)
                    {
                        materials[i] = clone;
                        changed = true;
                    }
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        private static Material DeepenMaterial(Material source)
        {
            string name = source.name.ToLowerInvariant();
            if (name.Contains("glow") || name.Contains("emissive")) return null;
            if (source.HasProperty("_EmissionColor") &&
                source.GetColor("_EmissionColor").maxColorComponent > 0.05f)
                return null;

            string colorProperty = source.HasProperty("_BaseColor") ? "_BaseColor"
                : source.HasProperty("_Color") ? "_Color" : null;
            if (colorProperty == null) return null;
            var color = source.GetColor(colorProperty);
            if (color.a < 0.99f) return null; // 半透明は触らない

            float hue, saturation, value;
            Color.RGBToHSV(color, out hue, out saturation, out value);
            saturation = Mathf.Clamp01(saturation * KuutabiConfig.HeroSaturationScale);
            value = Mathf.Clamp01(value * KuutabiConfig.HeroValueScale);
            var deepened = Color.HSVToRGB(hue, saturation, value);
            deepened.a = color.a;

            var clone = new Material(source);
            clone.name = source.name + " (KuutabiDeepened)";
            clone.SetColor(colorProperty, deepened);
            if (colorProperty != "_Color" && clone.HasProperty("_Color"))
                clone.SetColor("_Color", deepened);
            return clone;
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
                // 入力: 0=idle, 1=walk, 2=run, 3/4=一回再生（交互に使い、段間を重ねてつなぐ）
                rig.Mixer = AnimationMixerPlayable.Create(rig.Graph, 5);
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
            // 形態切替で内部状態を持ち越さない（姿勢崩れ防止）
            foreach (var rig in _forms)
            {
                if (rig == null) continue;
                rig.SmoothState.Clear();
                rig.BaseRotation.Clear();
                rig.LastApplied.Clear();
                rig.HipsPositionKnown = false;
            }
            _headSpring = Vector2.zero; _headSpringVelocity = Vector2.zero;
            _jawSpring = Vector2.zero; _jawSpringVelocity = Vector2.zero;
            _coreSpring = Vector2.zero; _coreSpringVelocity = Vector2.zero;
            _auxWeight = 0f;
            _lastComboStep = -1;
            _recoilTimer = 0f;
        }

        /// <summary>移動速度に応じた idle/walk/run ブレンド。speedRatio: 0=停止, 0.5=歩行, 1=走行の目安。</summary>
        public void SetLocomotion(float speedRatio, float deltaTime, float actualSpeed = -1f)
        {
            // 一回再生の速度: コンボは緩急（溜め遅く・振り下ろし速く・間・戻り）、
            // ヒットストップ中は当たったときだけさらに遅らせる。
            // 緩急の間は当たらなくても入る振りの形、ヒットストップは命中時のみ、と役割を分ける。
            {
                var currentRig = _forms[_currentForm];
                if (currentRig != null && currentRig.HasOneShot && currentRig.OneShot.IsValid())
                {
                    float tempo = 1f;
                    int comboStep = ComboStepOf(currentRig.OneShotState);
                    if (comboStep >= 0 && IsOneShotPlaying)
                        tempo = ComboTempoMultiplier(comboStep, OneShotProgress);
                    float speed = _oneShotBaseSpeed * tempo;
                    if (_hitStopUntil > 0f && Time.time < _hitStopUntil)
                        speed = _oneShotBaseSpeed * _hitStopScale;
                    currentRig.OneShot.SetSpeed(Mathf.Max(0.01f, speed));
                }
            }
            // 開始・停止をなめらかにする（停止は少しゆっくり戻す）。
            // ブレンド重みと再生速度は平滑化後の値でそろえ、足滑りを抑える。
            float smoothRate = speedRatio > _smoothedSpeedRatio
                ? KuutabiConfig.LocomotionSmoothUp
                : KuutabiConfig.LocomotionSmoothDown;
            _smoothedSpeedRatio = Mathf.Lerp(
                _smoothedSpeedRatio, speedRatio,
                1f - Mathf.Exp(-smoothRate * deltaTime));
            speedRatio = _smoothedSpeedRatio;
            // 歩行同期(足滑り解消): 実移動速度と歩幅から歩行周期の進みを決める。
            // 歩幅は補助の脚振り拡大込み。再生速度の上限(1.6倍)を超える分は
            // 第一形態で残るずれとして残す(移動速度は中間案3.0/6.0へ引き下げ済み、残るずれ約1.16倍)。
            if (actualSpeed < 0f)
            {
                actualSpeed = speedRatio <= 0.5f
                    ? KuutabiConfig.WalkSpeed[_currentForm] * (speedRatio / 0.5f)
                    : Mathf.Lerp(KuutabiConfig.WalkSpeed[_currentForm],
                        KuutabiConfig.RunSpeed[_currentForm], (speedRatio - 0.5f) * 2f);
            }
            float runBlend = Mathf.Clamp01((speedRatio - 0.5f) * 2f);
            float gaitFrequency = GaitFrequency(actualSpeed, runBlend);
            if (actualSpeed > 0.05f)
                _gaitPhase = Mathf.Repeat(_gaitPhase + gaitFrequency * deltaTime, 1f);
            _walkPhase = _gaitPhase * Mathf.PI * 2f;
            _gaitWeight = Mathf.Clamp01(actualSpeed
                / Mathf.Max(0.1f, KuutabiConfig.WalkSpeed[_currentForm]));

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

                // 一回再生の入り・戻りをフェードでつなぐ（重みの瞬時切り替えをしない）。
                // コンボで次の段へ差し替わるときは重みを保ったままつながる。
                float oneShotTarget = 0f;
                if (rig.HasOneShot && IsOneShotPlaying)
                {
                    float remainingClip = rig.OneShotClipDuration - (float)rig.OneShot.GetTime();
                    int step = ComboStepOf(rig.OneShotState);
                    float tempo = step >= 0 ? ComboTempoMultiplier(step, OneShotProgress) : 1f;
                    float remaining = remainingClip / Mathf.Max(0.1f, _oneShotBaseSpeed * tempo);
                    oneShotTarget = rig.OneShotFadeOut > 0f
                        ? Mathf.Clamp01(remaining / rig.OneShotFadeOut)
                        : 1f;
                }
                float fadeSeconds = oneShotTarget > rig.OneShotWeight
                    ? Mathf.Max(0.01f, rig.OneShotFadeIn)
                    : Mathf.Max(0.01f, rig.OneShotFadeOut);
                rig.OneShotWeight = Mathf.MoveTowards(
                    rig.OneShotWeight, oneShotTarget, deltaTime / fadeSeconds);

                float locomotionScale = 1f - rig.OneShotWeight;
                rig.Mixer.SetInputWeight(0, idleW * locomotionScale);
                rig.Mixer.SetInputWeight(1, walkW * locomotionScale);
                rig.Mixer.SetInputWeight(2, runW * locomotionScale);
                // 一回再生同士の重ね合わせ（コンボ段間・ダッシュから攻撃等で姿勢が跳ねない）
                if (rig.CrossFadeTimer > 0f) rig.CrossFadeTimer -= deltaTime;
                float crossFade = rig.HasPreviousOneShot
                    ? Mathf.Clamp01(1f - rig.CrossFadeTimer
                        / Mathf.Max(0.01f, KuutabiConfig.OneShotCrossFadeSeconds))
                    : 1f;
                crossFade = crossFade * crossFade * (3f - 2f * crossFade);
                int currentSlot = rig.OneShotSlot;
                int previousSlot = currentSlot == 3 ? 4 : 3;
                rig.Mixer.SetInputWeight(currentSlot, rig.OneShotWeight * crossFade);
                rig.Mixer.SetInputWeight(previousSlot,
                    rig.HasPreviousOneShot ? rig.OneShotWeight * (1f - crossFade) : 0f);
                if (rig.HasPreviousOneShot && rig.CrossFadeTimer <= 0f)
                {
                    rig.Graph.Disconnect(rig.Mixer, previousSlot);
                    if (rig.PreviousOneShot.IsValid()) rig.PreviousOneShot.Destroy();
                    rig.HasPreviousOneShot = false;
                }

                // walk/runは共通の歩行位相へ固定する。別々に再生すると
                // ブレンド時に脚の位相がずれて姿勢がにじむため、速度は0にして
                // 位相から再生位置を直接決める(進みはGaitFrequencyが担う)。
                AnimationClipPlayable walkPlayable;
                if (rig.Locomotion.TryGetValue(HeroState.Walk, out walkPlayable))
                {
                    walkPlayable.SetSpeed(0f);
                    walkPlayable.SetTime(_gaitPhase * KuutabiConfig.GaitWalkClipSeconds);
                }
                AnimationClipPlayable runPlayable;
                if (rig.Locomotion.TryGetValue(HeroState.Run, out runPlayable))
                {
                    runPlayable.SetSpeed(0f);
                    runPlayable.SetTime(_gaitPhase * KuutabiConfig.GaitRunClipSeconds);
                }

                // idle等のループ継ぎ目対策として、長さを超えたら巻き戻す
                foreach (var pair in rig.Locomotion)
                {
                    if (pair.Key == HeroState.Walk || pair.Key == HeroState.Run) continue;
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

        /// <summary>
        /// 実移動速度に合う歩行周期の周波数(Hz)。歩幅は補助の脚振り拡大込みで、
        /// クリップ本来の周波数のGaitMaxPlaybackScale倍を上限とする。
        /// </summary>
        private float GaitFrequency(float actualSpeed, float runBlend)
        {
            float legLength = KuutabiConfig.GaitLegLength[_currentForm];
            float walkStride = 4f * legLength * Mathf.Sin(
                (KuutabiConfig.GaitWalkClipSwingDegrees
                    + KuutabiConfig.GaitWalkExtraSwingDegrees) * Mathf.Deg2Rad);
            float runStride = 4f * legLength * Mathf.Sin(
                (KuutabiConfig.GaitRunClipSwingDegrees
                    + KuutabiConfig.GaitRunExtraSwingDegrees) * Mathf.Deg2Rad);
            float stride = Mathf.Lerp(walkStride, runStride, runBlend);
            float naturalFrequency = Mathf.Lerp(
                1f / KuutabiConfig.GaitWalkClipSeconds,
                1f / KuutabiConfig.GaitRunClipSeconds, runBlend);
            float desired = actualSpeed / Mathf.Max(0.1f, stride);
            return Mathf.Min(desired,
                naturalFrequency * KuutabiConfig.GaitMaxPlaybackScale);
        }

        /// <summary>
        /// 歩行補助の回転(度)。脚振りの拡大と腕の自然な振り。
        /// 脚はクリップ本来の振りと同方向に足すため右=+sin・左=-sin。
        /// 腕は反対側の脚と同方向に振るため右=-sin・左=+sin(QA確認済み。
        /// 脚だけ符号を直し、全体反転はしない)。
        /// </summary>
        private Vector3 GaitEuler(string name)
        {
            float weight = _gaitWeight * (1f - _forms[_currentForm].OneShotWeight);
            if (weight <= 0.001f) return Vector3.zero;
            float runBlend = Mathf.Clamp01((_smoothedSpeedRatio - 0.5f) * 2f);
            float sin = Mathf.Sin(_walkPhase);
            bool isRight = name.EndsWith("R");
            float side = isRight ? -1f : 1f;
            if (name == "legR" || name == "legL")
            {
                float legSide = isRight ? 1f : -1f;
                float extra = Mathf.Lerp(KuutabiConfig.GaitWalkExtraSwingDegrees,
                    KuutabiConfig.GaitRunExtraSwingDegrees, runBlend);
                return new Vector3(legSide * sin * extra * weight, 0f, 0f);
            }
            if (name.StartsWith("upperArm"))
            {
                float extra = Mathf.Lerp(KuutabiConfig.GaitWalkArmExtraDegrees,
                    KuutabiConfig.GaitRunArmExtraDegrees, runBlend);
                return new Vector3(side * sin * extra * weight, 0f, 0f);
            }
            if (name.StartsWith("forearm"))
            {
                // 前腕は少し遅れて追いつく
                float delayed = Mathf.Sin(_walkPhase - 0.25f);
                return new Vector3(side * delayed
                    * KuutabiConfig.GaitForearmExtraDegrees * weight, 0f, 0f);
            }
            return Vector3.zero;
        }

        /// <summary>
        /// attack / skill / jump / roar / エモート等を一回再生する。クリップが無ければ何もしない。
        /// 入り・戻りは SetLocomotion 側でフェードする。playbackSpeed で再生速度を調整できる。
        /// </summary>
        public bool PlayOneShot(HeroState state, float playbackSpeed = 1f)
        {
            var rig = _forms[_currentForm];
            AnimationClip clip;
            if (!rig.Graph.IsValid() || !rig.Clips.TryGetValue(state, out clip) || clip == null)
                return false;
            try
            {
                // 前の一回再生は消さずに短く重ね、姿勢の連続性を保つ。
                // 接続状態の正はミキサー側(GetInput)で確認する。フラグと
                // 実接続がずれた状態でConnectすると
                // "Cannot connect input 3, it is already connected" になるため、
                // 接続先スロットは必ず空けてから使う。
                int previousSlot = rig.OneShotSlot == 3 ? 4 : 3;
                if (rig.Mixer.GetInput(previousSlot).IsValid())
                    rig.Graph.Disconnect(rig.Mixer, previousSlot);
                if (rig.HasPreviousOneShot && rig.PreviousOneShot.IsValid())
                    rig.PreviousOneShot.Destroy();
                rig.HasPreviousOneShot = false;
                if (rig.HasOneShot && rig.OneShot.IsValid()
                    && rig.Mixer.GetInput(rig.OneShotSlot).IsValid())
                {
                    rig.PreviousOneShot = rig.OneShot;
                    rig.HasPreviousOneShot = true;
                    rig.OneShotSlot = previousSlot;
                    rig.CrossFadeTimer = KuutabiConfig.OneShotCrossFadeSeconds;
                }
                else if (rig.Mixer.GetInput(rig.OneShotSlot).IsValid())
                {
                    // フラグ上は無いのに接続が残っている場合も空ける
                    rig.Graph.Disconnect(rig.Mixer, rig.OneShotSlot);
                    if (rig.OneShot.IsValid()) rig.OneShot.Destroy();
                }
                rig.OneShot = AnimationClipPlayable.Create(rig.Graph, clip);
                rig.OneShot.SetApplyFootIK(false);
                rig.Graph.Connect(rig.OneShot, 0, rig.Mixer, rig.OneShotSlot);
                rig.OneShot.SetTime(0);
                _oneShotBaseSpeed = Mathf.Max(0.1f, playbackSpeed);
                _hitStopUntil = 0f;
                rig.OneShot.SetSpeed(_oneShotBaseSpeed);
                rig.OneShot.Play();
                rig.HasOneShot = true;
                rig.OneShotState = state;
                float clipDuration = ClipMap.Info(state).DurationSeconds;
                if (clipDuration <= 0f) clipDuration = clip.length;
                rig.OneShotClipDuration = clipDuration;
                float duration = clipDuration / Mathf.Max(0.1f, playbackSpeed);
                rig.OneShotDuration = duration;
                rig.OneShotStartedAt = Time.time;
                rig.OneShotEndsAt = Time.time + duration;
                rig.OneShotFadeIn = KuutabiConfig.OneShotFadeInSeconds;
                rig.OneShotFadeOut = Mathf.Min(
                    KuutabiConfig.OneShotFadeOutSeconds, duration * 0.5f);
                _hitStopUntil = 0f; // 新しい一回再生へ前のヒットストップを持ち越さない
                return true;
            }
            catch (System.Exception)
            {
                rig.HasOneShot = false;
                return false;
            }
        }

        /// <summary>
        /// ヒットストップ。当たった瞬間に主人公の一回再生だけを一瞬遅らせる
        /// （全体の時間は止めないため、敵のhit反応とは競合しない）。
        /// </summary>
        public void ApplyHitStop(float seconds, float speedScale)
        {
            var rig = _forms[_currentForm];
            if (rig == null || !rig.HasOneShot || !rig.OneShot.IsValid()) return;
            if (seconds <= 0f) return;
            // 速度の反映は SetLocomotion 側で毎フレーム行う（緩急と競合しない）。
            // 進み具合はクリップ再生位置で測るため、終了時刻の補正は不要。
            _hitStopScale = Mathf.Clamp(speedScale, 0.01f, 1f);
            _hitStopUntil = Time.time + seconds;
        }

        /// <summary>
        /// 骨格相当の仕組み（アニメーション評価後の上乗せ）。
        /// 1) 各パーツ回転の指数平滑で、疎なキーフレームの速度の角（かくかく）を丸める。
        /// 2) コンボの補助回転を肩→上腕→前腕→手と時間差で連鎖させ、手先に弧を描かせる。
        /// 3) 頭・顎・coreはばねで遅れて追従する二次動作。
        /// 4) 歩行の左右重心移動、待機の呼吸、ベノムノヴァの溜め・反動。
        /// 毎フレームの評価結果を入力とし、補助回転は蓄積させない。
        /// クリップで動いていないノードは、前回適用値との一致で素の姿勢を見分ける。
        /// </summary>
        private void LateUpdate()
        {
            var rig = _forms[_currentForm];
            if (rig == null || rig.Nodes.Count == 0 || _visualRoot == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            int comboStep = IsOneShotPlaying ? ComboStepOf(rig.OneShotState) : -1;
            float comboProgress = comboStep >= 0 ? OneShotProgress : 0f;
            float chargeAmount = 0f;
            if (IsOneShotPlaying && rig.OneShotState == HeroState.BeamCharge)
            {
                chargeAmount = Mathf.Clamp01(
                    (Time.time - rig.OneShotStartedAt)
                    / Mathf.Max(0.01f, KuutabiConfig.VenomNovaChargeSeconds));
                chargeAmount = chargeAmount * chargeAmount * (3f - 2f * chargeAmount);
            }
            bool auxActive = comboStep >= 0 || chargeAmount > 0f || _recoilTimer > 0f;
            if (comboStep >= 0)
            {
                _lastComboStep = comboStep;
                _lastComboProgress = comboProgress;
            }
            if (chargeAmount > 0f) _lastChargeAmount = chargeAmount;
            // 中断（ダッシュ・被弾・変身）時に姿勢が跳ねないよう重みをフェードする
            float auxTarget = auxActive ? 1f : 0f;
            float auxRate = auxActive ? 22f : 11f;
            _auxWeight = Mathf.MoveTowards(_auxWeight, auxTarget, dt * auxRate);
            if (_auxWeight <= 0.001f && !auxActive)
            {
                _lastComboStep = -1;
                    _lastChargeAmount = 0f;
            }
            int poseStep = comboStep >= 0 ? comboStep : _lastComboStep;
            float poseProgress = comboStep >= 0 ? comboProgress : _lastComboProgress;
            float poseCharge = chargeAmount > 0f ? chargeAmount : _lastChargeAmount;

            float recoilAmount = 0f;
            if (_recoilTimer > 0f)
            {
                _recoilTimer -= dt;
                float t = 1f - Mathf.Clamp01(
                    _recoilTimer / KuutabiConfig.VenomNovaRecoilSeconds);
                recoilAmount = _recoilStrength * (1f - t) * (1f - t);
            }

            float formScale = KuutabiConfig.ComboSwingFormScale[_currentForm];
            float moveFactor = Mathf.Clamp01(_smoothedSpeedRatio * 2f);
            float breathing = Mathf.Sin(Time.time * KuutabiConfig.BreathingRate)
                * KuutabiConfig.BreathingPitchDegrees * (1f - moveFactor);

            // 体の捻り・倒れ（二次動作の駆動源）
            float torsoYaw = 0f;
            float torsoPitch = breathing;
            float hipSink = 0f;
            if (poseStep >= 0)
            {
                float sTorso = SwingCurve(poseStep, poseProgress,
                    KuutabiConfig.ComboDelayTorso);
                // 捻り方向は主腕に合わせる。1段目は形態で主腕が違う
                // （第一形態=右、第二形態=左。クリップ実測）ため捻りも反転する。
                bool leftMain = poseStep == 1
                    || (poseStep == 0
                        && !KuutabiConfig.ComboAttackMainArmIsRight[_currentForm]);
                float twistDir = leftMain ? 1f : -1f;
                torsoYaw = twistDir * sTorso
                    * KuutabiConfig.ComboTorsoTwist[poseStep] * formScale;
                torsoPitch += sTorso
                    * KuutabiConfig.ComboTorsoPitch[poseStep] * formScale;
                float sinkScale = KuutabiConfig.FormHeight[_currentForm]
                    / KuutabiConfig.FormHeight[0];
                hipSink = (0.4f + 0.6f * Mathf.Max(0f, sTorso))
                    * KuutabiConfig.ComboHipSink[poseStep] * sinkScale;
            }
            torsoPitch -= poseCharge * 6f;
            torsoPitch -= recoilAmount * KuutabiConfig.VenomNovaRecoilPitchDegrees;
            hipSink += poseCharge * 0.03f * KuutabiConfig.FormHeight[_currentForm]
                / KuutabiConfig.FormHeight[0];

            // 二次動作: 体の動きへ遅れてついてくるばね（減衰振動）
            var drive = new Vector2(torsoPitch, torsoYaw) * _auxWeight;
            UpdateSpring(ref _headSpring, ref _headSpringVelocity,
                -drive * KuutabiConfig.SecondaryHeadScale, dt);
            UpdateSpring(ref _jawSpring, ref _jawSpringVelocity,
                -drive * KuutabiConfig.SecondaryJawScale, dt);
            UpdateSpring(ref _coreSpring, ref _coreSpringVelocity,
                -drive * KuutabiConfig.SecondaryCoreScale, dt);

            bool striking = comboStep >= 0
                && comboProgress >= KuutabiConfig.ComboWindupEnd[comboStep]
                && comboProgress <= KuutabiConfig.ComboHoldEnd[comboStep];
            float smoothRate = striking
                ? KuutabiConfig.JointSmoothRateStrike
                : KuutabiConfig.JointSmoothRate;
            float smoothBlend = 1f - Mathf.Exp(-smoothRate * dt);

            foreach (var name in RigNodeNames)
            {
                Transform node;
                if (!rig.Nodes.TryGetValue(name, out node) || node == null) continue;

                Vector3 auxEuler = AuxiliaryEuler(name, poseStep, poseProgress,
                    poseCharge, recoilAmount, torsoYaw, torsoPitch, breathing,
                    moveFactor, formScale);
                auxEuler *= _auxWeight;
                // 歩行補助(脚振り拡大・腕振り)はコンボ補助の重みと独立に常時効かせる
                auxEuler += GaitEuler(name);
                // 呼吸と歩行の揺れは補助姿勢の重みに関係なく常時効かせる
                if (name == "torso") auxEuler.x += breathing;
                if (name == "head")
                {
                    auxEuler.x += _headSpring.x - breathing * 0.5f;
                    auxEuler.y += _headSpring.y;
                }
                if (name == "jaw")
                {
                    auxEuler.x += _jawSpring.x;
                    auxEuler.y += _jawSpring.y;
                }
                if (name == "core")
                {
                    auxEuler.x += _coreSpring.x;
                    auxEuler.y += _coreSpring.y;
                }
                // 位相0.25で右脚が前・接地側になるため、重心は右(-x)側へ寄せる
                if (name == "hips")
                    auxEuler.z -= Mathf.Sin(_walkPhase) * 3f * moveFactor;
                if (name == "torso")
                    auxEuler.z += Mathf.Sin(_walkPhase) * 2f * moveFactor;

                // 素の姿勢の見分け: 前回適用した回転のままなら、
                // クリップで動いていないノードなので前回の素の姿勢を使う。
                Quaternion evaluated = node.localRotation;
                Quaternion baseRotation;
                Quaternion lastApplied;
                if (rig.LastApplied.TryGetValue(name, out lastApplied)
                    && Quaternion.Angle(evaluated, lastApplied) < 0.01f
                    && rig.BaseRotation.TryGetValue(name, out baseRotation))
                {
                    // baseRotation は前回の素の姿勢のまま
                }
                else
                {
                    baseRotation = evaluated;
                    rig.BaseRotation[name] = baseRotation;
                }

                Quaternion smoothed;
                if (!rig.SmoothState.TryGetValue(name, out smoothed))
                    smoothed = baseRotation;
                smoothed = Quaternion.Slerp(smoothed, baseRotation, smoothBlend);
                rig.SmoothState[name] = smoothed;

                Quaternion applied = smoothed;
                if (auxEuler.sqrMagnitude > 0.0001f)
                {
                    // 補助回転は主人公の向き基準（前後・捻り・開き）で掛ける。
                    // ノードのローカル軸の向きに依存しないため、素材の軸規約が変わっても破綻しにくい。
                    Quaternion aux = Quaternion.AngleAxis(auxEuler.y, Vector3.up)
                        * Quaternion.AngleAxis(auxEuler.x, Vector3.right)
                        * Quaternion.AngleAxis(auxEuler.z, Vector3.forward);
                    Quaternion worldAux = _visualRoot.rotation * aux
                        * Quaternion.Inverse(_visualRoot.rotation);
                    Transform parent = node.parent;
                    if (parent != null)
                    {
                        applied = Quaternion.Inverse(parent.rotation) * worldAux
                            * parent.rotation * smoothed;
                    }
                    else
                    {
                        applied = worldAux * smoothed;
                    }
                }
                node.localRotation = applied;
                rig.LastApplied[name] = applied;

                if (name == "hips")
                {
                    ApplyHipsOffset(rig, node, hipSink * _auxWeight, moveFactor);
                }
            }
        }

        private static void UpdateSpring(ref Vector2 state, ref Vector2 velocity,
            Vector2 target, float dt)
        {
            // 半陰的オイラー。振幅が暴れないよう速度と状態に上限を付ける。
            Vector2 acceleration = (target - state)
                * KuutabiConfig.SecondarySpringStiffness
                - velocity * KuutabiConfig.SecondarySpringDamping;
            velocity += acceleration * dt;
            velocity = Vector2.ClampMagnitude(velocity, 240f);
            state += velocity * dt;
            state = Vector2.ClampMagnitude(state, 24f);
        }

        /// <summary>hipsの沈み込み・左右重心移動・上下動の追加分。</summary>
        private void ApplyHipsOffset(FormRig rig, Transform hips,
            float sink, float moveFactor)
        {
            Vector3 evaluated = hips.localPosition;
            Vector3 basePosition;
            if (rig.HipsPositionKnown
                && Vector3.Distance(evaluated, rig.HipsLastAppliedPosition) < 0.0001f)
            {
                basePosition = rig.HipsBasePosition;
            }
            else
            {
                basePosition = evaluated;
                rig.HipsBasePosition = basePosition;
                rig.HipsPositionKnown = true;
            }
            // 上下動はクリップ側に既にある（walk約0.04m/run約0.09m）ため追加分は控えめ。
            // 左右の重心移動はクリップに無いため、こちらが硬さ対策の主役。
            float sway = -Mathf.Sin(_walkPhase)
                * KuutabiConfig.WalkSwayAmplitude[_currentForm] * moveFactor;
            float bob = Mathf.Abs(Mathf.Sin(_walkPhase))
                * KuutabiConfig.WalkBobExtraAmplitude[_currentForm] * moveFactor;
            var offsetRoot = new Vector3(sway, bob - sink, 0f);
            Vector3 offsetLocal = offsetRoot;
            if (hips.parent != null)
            {
                offsetLocal = hips.parent.InverseTransformDirection(
                    _visualRoot.TransformDirection(offsetRoot));
            }
            hips.localPosition = basePosition + offsetLocal;
            rig.HipsLastAppliedPosition = hips.localPosition;
        }

        /// <summary>
        /// ノードごとの補助回転（度、x=前後・y=捻り・z=開き）。
        /// 正のxは腕を後ろへ（振り上げ）、負のxは前へ（振り下ろし）。
        /// </summary>
        private Vector3 AuxiliaryEuler(string name, int step, float progress,
            float chargeAmount, float recoilAmount, float torsoYaw,
            float torsoPitch, float breathing, float moveFactor, float formScale)
        {
            var euler = Vector3.zero;
            if (name == "hips")
            {
                if (step >= 0)
                {
                    float s = SwingCurve(step, progress, KuutabiConfig.ComboDelayHips);
                    euler.y = torsoYaw * 0.5f;
                    euler.x = s * KuutabiConfig.ComboTorsoPitch[step] * 0.45f * formScale;
                }
                euler.x -= recoilAmount * 4f;
                return euler;
            }
            if (name == "torso")
            {
                euler.y = torsoYaw;
                euler.x = torsoPitch - breathing; // 呼吸分は呼び出し側で常時加える
                return euler;
            }
            if (name == "head" || name == "jaw" || name == "core")
                return euler; // 二次動作のばねで動かす

            bool isRight = name.EndsWith("R");
            bool isLeft = name.EndsWith("L");
            if (!isRight && !isLeft) return euler;
            // 腕の開き方向は実ノード位置の左右で決める（素材の軸規約に依存しない）
            float sideSign = isRight ? 1f : -1f;
            Transform node;
            var rig = _forms[_currentForm];
            if (rig.Nodes.TryGetValue(name, out node) && node != null)
            {
                Vector3 local = _visualRoot.InverseTransformPoint(node.position);
                if (Mathf.Abs(local.x) > 0.01f) sideSign = Mathf.Sign(local.x);
            }

            float delay;
            float swing;
            if (name.StartsWith("shoulder"))
            {
                delay = KuutabiConfig.ComboDelayShoulder;
                swing = step >= 0 ? KuutabiConfig.ComboShoulderSwing[step] : 0f;
            }
            else if (name.StartsWith("upperArm"))
            {
                delay = KuutabiConfig.ComboDelayUpperArm;
                swing = step >= 0 ? KuutabiConfig.ComboUpperArmSwing[step] : 0f;
            }
            else if (name.StartsWith("forearm"))
            {
                delay = KuutabiConfig.ComboDelayForearm;
                swing = step >= 0 ? KuutabiConfig.ComboForearmSwing[step] : 0f;
            }
            else if (name.StartsWith("hand"))
            {
                delay = KuutabiConfig.ComboDelayHand;
                swing = step >= 0 ? KuutabiConfig.ComboHandSwing[step] : 0f;
            }
            else
            {
                return euler; // 脚の歩行補助はGaitEuler側で足す
            }

            if (step >= 0)
            {
                // 主腕の決め方: 1段目は形態別（第一形態=右、第二形態=左。
                // クリップ実測でattackの主腕が形態ごとに違うため補助も合わせる）、
                // 2段目=左、3段目=両腕で反動、最終段=両腕
                bool mainIsRight = step == 0
                    ? KuutabiConfig.ComboAttackMainArmIsRight[_currentForm]
                    : step != 1;
                bool isMainArm = isRight == mainIsRight;
                float armScale;
                if (step == 0 || step == 1) armScale = isMainArm ? 1f : 0.35f;
                else if (step == 2) armScale = isRight ? 0.8f : 0.65f;
                else armScale = 1f;
                float s = SwingCurve(step, progress, delay);
                // 3段目（蹴り）は左腕を逆向きに振って反動を作る
                float direction = step == 2 && isLeft ? -1f : 1f;
                euler.x = -s * swing * armScale * direction * formScale;
                // 開き: 振り上げで外へ開き、振り下ろしで内へ巻き込む（弧の軌道）
                float open = -s * KuutabiConfig.ComboArmOpenSwing[step]
                    * armScale * formScale;
                euler.z = sideSign * open;
                // 横薙ぎ（2段目）は捻り方向の掃きも足す
                if (step == 1 && isLeft) euler.y = s * 20f * formScale;
                // 1段目の掃きは主腕側へ。左主（第二形態）では向きを反転する
                if (step == 0 && isMainArm)
                    euler.y = s * 8f * formScale * (mainIsRight ? 1f : -1f);
            }
            // ベノムノヴァの溜め: 両腕を引いて光を集める姿勢
            euler.x += chargeAmount * KuutabiConfig.VenomNovaChargeArmDegrees
                * (name.StartsWith("shoulder") ? 0.5f : 1f);
            // 発射反動: 腕が跳ね上がる
            euler.x += recoilAmount * KuutabiConfig.VenomNovaRecoilArmDegrees
                * (name.StartsWith("shoulder") ? 0.5f : 1f);
            return euler;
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
