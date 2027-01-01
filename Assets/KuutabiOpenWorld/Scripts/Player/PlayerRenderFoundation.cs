using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace KuutabiOpenWorld.Player
{
    /// <summary>
    /// 描画の土台（霧・環境光・カメラ設定・URP Volume）。
    /// 空・海・地形・植生そのものはコンテンツ担当の範囲で、ここでは作らない。
    /// URP の Volume オーバーライド型は、asmdef の参照有無でコンパイルが
    /// 壊れないようリフレクションで解決する。URPが無ければ警告を出して
    /// 霧と環境光だけ適用する（止まらない）。
    /// ブートストラップから付けて Apply(camera) を呼ぶ想定。
    /// </summary>
    public class PlayerRenderFoundation : MonoBehaviour
    {
        [SerializeField] private bool _applyOnAwake = true;
        [SerializeField] private bool _overrideFogAndAmbient = false; // 霧・環境光はWorld側が設定する前提
        private Camera _appliedCamera;

        private GameObject _volumeObject;
        private ScriptableObject _profile;

        public bool VolumeApplied { get; private set; }
        private int _appliedOverrides;

        // 自動品質段階（0=通常、1=ビネット無効＋ブルーム簡易、2=さらに描画解像度とMSAAを落とす）。
        // FPSが落ちたときだけ段階的に落とし、十分回復したら戻す（ヒステリシス付き）。
        // 実機FPS188の通常時は発動しない想定で、重い場面での保険。
        public int QualityTier { get; private set; }
        private float _frameTimeEma;
        private float _lowFpsTimer;
        private float _highFpsTimer;
        private object _bloomComponent;
        private object _vignetteComponent;
        private float _baseRenderScale = -1f; // URPアセットの元の描画解像度倍率（未取得は-1）

        // ブートストラップ側で付けなくても土台が立つよう、再生開始時に自動で用意する。
        // 統合側で明示的に付ける場合は、この自動生成を外してよい。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<PlayerRenderFoundation>() != null) return;
            var go = new GameObject("[Kuutabi] RenderFoundation");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerRenderFoundation>();
        }

        private void Awake()
        {
            if (_applyOnAwake)
            {
                Apply(Camera.main);
            }
        }

        public void Apply(Camera camera)
        {
            if (_overrideFogAndAmbient) ApplyFogAndAmbient();
            ApplyCamera(camera);
            _appliedCamera = camera;
            ApplyVolume();
        }

        private void Update()
        {
            // CameraRig が後から生成したカメラへもHDR等の設定を届ける
            if (Camera.main != null && Camera.main != _appliedCamera)
            {
                ApplyCamera(Camera.main);
                _appliedCamera = Camera.main;
            }
            UpdateAutoQuality(Time.unscaledDeltaTime);
        }

        private void UpdateAutoQuality(float dt)
        {
            if (dt <= 0f || dt > 0.5f) return; // 起動直後や一時停止の大きなdtは数えない
            _frameTimeEma = _frameTimeEma <= 0f
                ? dt
                : _frameTimeEma + (dt - _frameTimeEma) * (dt / (dt + 0.5f));
            float fps = 1f / Mathf.Max(0.0001f, _frameTimeEma);

            if (fps < KuutabiConfig.AutoQualityDropFps)
            {
                _lowFpsTimer += dt;
                _highFpsTimer = 0f;
                if (_lowFpsTimer >= KuutabiConfig.AutoQualityDropSeconds && QualityTier < 2)
                {
                    _lowFpsTimer = 0f;
                    SetQualityTier(QualityTier + 1);
                }
            }
            else if (fps > KuutabiConfig.AutoQualityRecoverFps)
            {
                _highFpsTimer += dt;
                _lowFpsTimer = 0f;
                if (_highFpsTimer >= KuutabiConfig.AutoQualityRecoverSeconds && QualityTier > 0)
                {
                    _highFpsTimer = 0f;
                    SetQualityTier(QualityTier - 1);
                }
            }
            else
            {
                _lowFpsTimer = 0f;
                _highFpsTimer = 0f;
            }
        }

        private void SetQualityTier(int tier)
        {
            QualityTier = Mathf.Clamp(tier, 0, 2);
            // ブルームは残す。段階1ではビネットを切り、ブルームの高品質フィルタを切る。
            if (_vignetteComponent != null)
                SetMember(_vignetteComponent, "active", QualityTier == 0);
            if (_bloomComponent != null)
                SetParameter(_bloomComponent, "highQualityFiltering", QualityTier == 0);
            // 段階2では描画解像度とMSAAも落とす（戻すときは上限値まで）。
            ApplyUrpAssetCaps();
            Debug.Log("[Kuutabi] 描画品質段階を " + QualityTier + " にしました。");
        }

        private static void ApplyFogAndAmbient()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = KuutabiConfig.FogColor;
            RenderSettings.fogDensity = 0.0035f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = KuutabiConfig.SkyHorizon;
            RenderSettings.ambientEquatorColor = KuutabiConfig.FogColor;
            RenderSettings.ambientGroundColor = KuutabiConfig.SandColor * 0.55f;
        }

        private void ApplyCamera(Camera camera)
        {
            if (camera == null) return;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            camera.nearClipPlane = 0.1f;
            // 実機FPS279と余裕があるため質優先。ただし描画距離には上限を明示する
            // （島512m四方＋外海の水平線が見える範囲。数値はCore移行依頼中）。
            camera.farClipPlane = KuutabiConfig.CameraFarClip;
            camera.backgroundColor = KuutabiConfig.SkyHorizon;

            // 軽量化の上限: MSAAと影距離が際限なく上がらないようにする。
            // 影距離はWorld側の設定を上書きせず、上限を超えた場合だけ戻す。
            if (QualitySettings.antiAliasing > KuutabiConfig.MsaaCap)
                QualitySettings.antiAliasing = KuutabiConfig.MsaaCap;
            if (QualitySettings.shadowDistance > KuutabiConfig.ShadowDistanceCap)
                QualitySettings.shadowDistance = KuutabiConfig.ShadowDistanceCap;
            if (QualitySettings.shadowCascades > KuutabiConfig.ShadowCascadeCap)
                QualitySettings.shadowCascades = KuutabiConfig.ShadowCascadeCap;

            // URPでは影距離・カスケード・影解像度・MSAAはURPアセット側の設定が
            // 優先され、QualitySettings側の上限だけでは効かないことがある。
            // そのためアセット側へもリフレクションで上限を掛ける（失敗しても止まらない）。
            ApplyUrpAssetCaps();
        }

        private void ApplyUrpAssetCaps()
        {
            try
            {
                object asset = GraphicsSettings.currentRenderPipeline;
                if (asset == null) asset = QualitySettings.renderPipeline;
                if (asset == null) return;

                CapFloatMember(asset, "shadowDistance", KuutabiConfig.ShadowDistanceCap);
                CapIntMember(asset, "shadowCascadeCount", KuutabiConfig.ShadowCascadeCap);
                CapIntMember(asset, "mainLightShadowmapResolution",
                    KuutabiConfig.MainLightShadowResolutionCap);
                CapIntMember(asset, "additionalLightsShadowmapResolution",
                    KuutabiConfig.AdditionalLightShadowResolutionCap);

                int msaaCap = QualityTier >= 2 ? 1 : KuutabiConfig.MsaaCap;
                CapIntMember(asset, "msaaSampleCount", msaaCap);
                if (QualityTier < 2)
                {
                    // 段階を戻したとき、MSAAが1のままにならないよう上限値へ戻す。
                    object msaa = GetMemberValue(asset, "msaaSampleCount");
                    if (msaa is int && (int)msaa < KuutabiConfig.MsaaCap)
                        SetMember(asset, "msaaSampleCount", KuutabiConfig.MsaaCap);
                }

                object renderScale = GetMemberValue(asset, "renderScale");
                if (renderScale is float)
                {
                    if (_baseRenderScale < 0f) _baseRenderScale = (float)renderScale;
                    float target = QualityTier >= 2
                        ? Mathf.Min(_baseRenderScale, KuutabiConfig.ReducedRenderScale)
                        : _baseRenderScale;
                    if (Mathf.Abs((float)renderScale - target) > 0.001f)
                        SetMember(asset, "renderScale", target);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Kuutabi] URPアセットへ描画上限を適用できませんでした: " + e.Message);
            }
        }

        private static object GetMemberValue(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name);
            if (property != null && property.CanRead)
                return property.GetValue(target, null);
            FieldInfo field = type.GetField(name);
            if (field != null) return field.GetValue(target);
            return null;
        }

        private static void CapFloatMember(object target, string name, float cap)
        {
            object value = GetMemberValue(target, name);
            if (value is float && (float)value > cap)
                SetMember(target, name, cap);
        }

        private static void CapIntMember(object target, string name, int cap)
        {
            object value = GetMemberValue(target, name);
            if (value is int && (int)value > cap)
                SetMember(target, name, cap);
        }

        private void ApplyVolume()
        {
            Type volumeType = FindType("UnityEngine.Rendering.Volume");
            Type profileType = FindType("UnityEngine.Rendering.VolumeProfile");
            if (volumeType == null || profileType == null)
            {
                Debug.LogWarning(
                    "[Kuutabi] URP Volumeが見つからないため、ポストプロセスなしで動きます。" +
                    "Universal Render Pipelineパッケージを確認してください。");
                VolumeApplied = false;
                return;
            }

            if (_volumeObject == null)
            {
                _volumeObject = new GameObject("[Kuutabi] Global Volume");
                _volumeObject.transform.SetParent(transform, false);
            }

            Component volume = _volumeObject.GetComponent(volumeType);
            if (volume == null) volume = _volumeObject.AddComponent(volumeType);

            if (_profile == null)
            {
                _profile = ScriptableObject.CreateInstance(profileType);
                _profile.name = "[Kuutabi] PlayerVolumeProfile";
            }

            SetMember(volume, "isGlobal", true);
            SetMember(volume, "priority", 1f);
            // sharedProfile ではなく profile（実行時用コピー）へ差す
            if (!SetMember(volume, "profile", _profile))
            {
                SetMember(volume, "sharedProfile", _profile);
            }

            _bloomComponent = AddOverride("UnityEngine.Rendering.Universal.Bloom", component =>
            {
                SetParameter(component, "threshold", KuutabiConfig.BloomThreshold);
                SetParameter(component, "intensity", KuutabiConfig.BloomIntensity);
            });
            AddOverride("UnityEngine.Rendering.Universal.Tonemapping", component =>
            {
                SetEnumParameter(component, "mode", "ACES");
            });
            AddOverride("UnityEngine.Rendering.Universal.ColorAdjustments", component =>
            {
                SetParameter(component, "postExposure", KuutabiConfig.PostExposure);
                SetParameter(component, "contrast", KuutabiConfig.ColorContrast);
                SetParameter(component, "saturation", KuutabiConfig.ColorSaturation);
            });
            _vignetteComponent = AddOverride("UnityEngine.Rendering.Universal.Vignette", component =>
            {
                SetParameter(component, "intensity", KuutabiConfig.VignetteIntensity);
                SetParameter(component, "smoothness", KuutabiConfig.VignetteSmoothness);
            });

            VolumeApplied = _appliedOverrides > 0;
            if (!VolumeApplied)
                Debug.LogWarning("[Kuutabi] ポストプロセスを1つも適用できませんでした。");
        }

        private object AddOverride(string typeName, Action<object> configure)
        {
            Type type = FindType(typeName);
            if (type == null)
            {
                Debug.LogWarning("[Kuutabi] ポストプロセス " + typeName + " が見つからないため飛ばします。");
                return null;
            }

            MethodInfo addMethod = _profile.GetType().GetMethod(
                "Add", new[] { typeof(Type), typeof(bool) });
            if (addMethod == null)
            {
                Debug.LogWarning("[Kuutabi] VolumeProfile.Add が見つからないため、ポストプロセスを飛ばします。");
                return null;
            }

            // VolumeComponentはComponentではなくScriptableObject派生。
            // objectのまま扱わないと型判定が常にfalseになり、値が一切入らない。
            object component = addMethod.Invoke(_profile, new object[] { type, true });
            if (component != null)
            {
                SetMember(component, "active", true);
                configure(component);
                _appliedOverrides++;
                return component;
            }
            Debug.LogWarning("[Kuutabi] ポストプロセス " + typeName + " を追加できませんでした。");
            return null;
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName);
                if (type != null) return type;
            }
            return null;
        }

        private static bool SetMember(object target, string name, object value)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name);
            if (property != null && property.CanWrite)
            {
                property.SetValue(target, value, null);
                return true;
            }
            FieldInfo field = type.GetField(name);
            if (field != null)
            {
                field.SetValue(target, value);
                return true;
            }
            return false;
        }

        /// <summary>VolumeParameter&lt;T&gt; の value と overrideState を設定する。</summary>
        private static void SetParameter(object component, string fieldName, object value)
        {
            FieldInfo field = component.GetType().GetField(fieldName);
            if (field == null) return;
            object parameter = field.GetValue(component);
            if (parameter == null) return;

            Type parameterType = parameter.GetType();
            PropertyInfo valueProperty = parameterType.GetProperty("value");
            if (valueProperty != null && valueProperty.CanWrite)
            {
                valueProperty.SetValue(parameter, value, null);
            }
            PropertyInfo overrideProperty = parameterType.GetProperty("overrideState");
            if (overrideProperty != null && overrideProperty.CanWrite)
            {
                overrideProperty.SetValue(parameter, true, null);
            }
        }

        private static void SetEnumParameter(object component, string fieldName, string enumName)
        {
            FieldInfo field = component.GetType().GetField(fieldName);
            if (field == null) return;
            object parameter = field.GetValue(component);
            if (parameter == null) return;

            PropertyInfo valueProperty = parameter.GetType().GetProperty("value");
            if (valueProperty == null || !valueProperty.CanWrite) return;
            Type enumType = valueProperty.PropertyType;
            if (!enumType.IsEnum) return;
            object enumValue = Enum.Parse(enumType, enumName);
            valueProperty.SetValue(parameter, enumValue, null);

            PropertyInfo overrideProperty = parameter.GetType().GetProperty("overrideState");
            if (overrideProperty != null && overrideProperty.CanWrite)
            {
                overrideProperty.SetValue(parameter, true, null);
            }
        }

        private void OnDestroy()
        {
            if (_profile != null)
            {
                Destroy(_profile);
                _profile = null;
            }
        }
    }
}
