using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KuutabiOpenWorld.Player
{
    public enum HeroKey
    {
        Forward, Back, Left, Right, Run, Jump, Transform,
        Attack, Skill, SkillAlt, SkillNova, Emote1, Emote2, Emote3, Emote4,
        CameraLeft, CameraRight, CameraUp, CameraDown, Fullscreen, ToggleHelp,
    }

    /// <summary>
    /// 入力の読み取り。Input Systemパッケージがあればリフレクションで読み、
    /// 無ければ旧Inputへ落とす。asmdefへInput System参照を書くと未導入プロジェクトで
    /// コンパイルエラーになるため、この形にしている。
    /// どちらも使えない場合は一度だけ知らせて止まらない。
    /// </summary>
    public static class InputReader
    {
        private static bool _initialized;
        private static bool _useInputSystem;
        private static bool _legacyBroken;
        private static object _keyboard;
        private static object _mouse;
        private static PropertyInfo _keyboardCurrent;
        private static PropertyInfo _mouseCurrent;
        private static readonly Dictionary<HeroKey, PropertyInfo> KeyProperties =
            new Dictionary<HeroKey, PropertyInfo>();
        private static PropertyInfo _isPressed;
        private static PropertyInfo _wasPressed;
        private static PropertyInfo _mouseDelta;
        private static MethodInfo _deltaReadValue;

        public static string Warning { get; private set; }

        private static readonly Dictionary<HeroKey, string> InputSystemKeyNames =
            new Dictionary<HeroKey, string>
            {
                { HeroKey.Forward, "wKey" },
                { HeroKey.Back, "sKey" },
                { HeroKey.Left, "aKey" },
                { HeroKey.Right, "dKey" },
                { HeroKey.Run, "leftShiftKey" },
                { HeroKey.Jump, "spaceKey" },
                { HeroKey.Transform, "rKey" },
                { HeroKey.Attack, "jKey" },
                { HeroKey.Skill, "kKey" },
                { HeroKey.SkillAlt, "eKey" },
                { HeroKey.SkillNova, "qKey" },
                { HeroKey.Emote1, "digit1Key" },
                { HeroKey.Emote2, "digit2Key" },
                { HeroKey.Emote3, "digit3Key" },
                { HeroKey.Emote4, "digit4Key" },
                { HeroKey.CameraLeft, "leftArrowKey" },
                { HeroKey.CameraRight, "rightArrowKey" },
                { HeroKey.CameraUp, "upArrowKey" },
                { HeroKey.CameraDown, "downArrowKey" },
                { HeroKey.Fullscreen, "f11Key" },
                { HeroKey.ToggleHelp, "hKey" },
            };

        private static readonly Dictionary<HeroKey, KeyCode> LegacyKeys =
            new Dictionary<HeroKey, KeyCode>
            {
                { HeroKey.Forward, KeyCode.W },
                { HeroKey.Back, KeyCode.S },
                { HeroKey.Left, KeyCode.A },
                { HeroKey.Right, KeyCode.D },
                { HeroKey.Run, KeyCode.LeftShift },
                { HeroKey.Jump, KeyCode.Space },
                { HeroKey.Transform, KeyCode.R },
                { HeroKey.Attack, KeyCode.J },
                { HeroKey.Skill, KeyCode.K },
                { HeroKey.SkillAlt, KeyCode.E },
                { HeroKey.SkillNova, KeyCode.Q },
                { HeroKey.Emote1, KeyCode.Alpha1 },
                { HeroKey.Emote2, KeyCode.Alpha2 },
                { HeroKey.Emote3, KeyCode.Alpha3 },
                { HeroKey.Emote4, KeyCode.Alpha4 },
                { HeroKey.CameraLeft, KeyCode.LeftArrow },
                { HeroKey.CameraRight, KeyCode.RightArrow },
                { HeroKey.CameraUp, KeyCode.UpArrow },
                { HeroKey.CameraDown, KeyCode.DownArrow },
                { HeroKey.Fullscreen, KeyCode.F11 },
                { HeroKey.ToggleHelp, KeyCode.H },
            };

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                var keyboardType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
                var mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                if (keyboardType == null || mouseType == null) return;

                _keyboardCurrent = keyboardType.GetProperty("current",
                    BindingFlags.Public | BindingFlags.Static);
                _mouseCurrent = mouseType.GetProperty("current",
                    BindingFlags.Public | BindingFlags.Static);
                foreach (var pair in InputSystemKeyNames)
                {
                    var prop = keyboardType.GetProperty(pair.Value,
                        BindingFlags.Public | BindingFlags.Instance);
                    if (prop != null) KeyProperties[pair.Key] = prop;
                }
                _mouseDelta = mouseType.GetProperty("delta",
                    BindingFlags.Public | BindingFlags.Instance);
                if (_mouseDelta != null)
                {
                    _deltaReadValue = _mouseDelta.PropertyType.GetMethod("ReadValue",
                        Type.EmptyTypes);
                }
                _useInputSystem = _keyboardCurrent != null && KeyProperties.Count > 0;
            }
            catch (Exception)
            {
                _useInputSystem = false;
            }
        }

        // Input Systemパッケージはあるのに current が null の状態
        // （Active Input Handling が Old のみ等）を一度だけ知らせる。
        // 旧Inputへフォールバックして動く場合も、設定の食い違いに気付けるようにする。
        private static bool _warnedInputSystemUnavailable;

        private static void NoteInputSystemUnavailable()
        {
            if (_warnedInputSystemUnavailable || _legacyBroken) return;
            _warnedInputSystemUnavailable = true;
            Warning = "Input Systemが有効になっていないため、旧入力で動いています。" +
                      "操作できない場合は Edit > Project Settings > Player > " +
                      "Active Input Handling を Both にして再生し直してください。";
        }

        private static object KeyControl(HeroKey key)
        {
            _keyboard = _keyboardCurrent.GetValue(null, null);
            if (_keyboard == null)
            {
                NoteInputSystemUnavailable();
                return null;
            }
            PropertyInfo prop;
            if (!KeyProperties.TryGetValue(key, out prop)) return null;
            var control = prop.GetValue(_keyboard, null);
            if (control != null && _isPressed == null)
            {
                var type = control.GetType();
                _isPressed = type.GetProperty("isPressed",
                    BindingFlags.Public | BindingFlags.Instance);
                _wasPressed = type.GetProperty("wasPressedThisFrame",
                    BindingFlags.Public | BindingFlags.Instance);
            }
            return control;
        }

        public static bool Held(HeroKey key)
        {
            EnsureInitialized();
            if (_useInputSystem)
            {
                try
                {
                    var control = KeyControl(key);
                    if (control != null && _isPressed != null)
                        return (bool)_isPressed.GetValue(control, null);
                    // Input Systemが入っていても有効でない設定ではcurrentがnullになる。
                    // その場合は旧Inputへ落とす（全キー無反応を防ぐ）。
                }
                catch (Exception)
                {
                    _useInputSystem = false;
                }
            }
            return LegacyHeld(key);
        }

        public static bool Pressed(HeroKey key)
        {
            EnsureInitialized();
            if (_useInputSystem)
            {
                try
                {
                    var control = KeyControl(key);
                    if (control != null && _wasPressed != null)
                        return (bool)_wasPressed.GetValue(control, null);
                    // 上と同じ理由で旧Inputへ落とす。
                }
                catch (Exception)
                {
                    _useInputSystem = false;
                }
            }
            return LegacyPressed(key);
        }

        /// <summary>マウスの移動量。取れなければ0（矢印キーでもカメラを回せる）。</summary>
        public static Vector2 MouseDelta()
        {
            EnsureInitialized();
            if (_useInputSystem)
            {
                try
                {
                    if (_mouseCurrent != null && _mouseDelta != null && _deltaReadValue != null)
                    {
                        _mouse = _mouseCurrent.GetValue(null, null);
                        if (_mouse != null)
                        {
                            var deltaControl = _mouseDelta.GetValue(_mouse, null);
                            if (deltaControl != null)
                            {
                                object value = _deltaReadValue.Invoke(deltaControl, null);
                                return value is Vector2 ? (Vector2)value : Vector2.zero;
                            }
                        }
                        else
                        {
                            NoteInputSystemUnavailable();
                        }
                    }
                    // current が null 等で取れない場合は旧Inputへ落とす。
                }
                catch (Exception)
                {
                    _useInputSystem = false;
                }
            }
            if (_legacyBroken) return Vector2.zero;
            try
            {
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
            }
            catch (Exception)
            {
                MarkLegacyBroken();
                return Vector2.zero;
            }
        }

        /// <summary>マウスホイールの回転量（正で奥へ）。取れなければ0。</summary>
        public static float MouseScroll()
        {
            EnsureInitialized();
            if (_useInputSystem)
            {
                try
                {
                    if (_mouseCurrent != null)
                    {
                        _mouse = _mouseCurrent.GetValue(null, null);
                        if (_mouse != null)
                        {
                            var scroll = _mouse.GetType().GetProperty("scroll",
                                BindingFlags.Public | BindingFlags.Instance);
                            var control = scroll != null ? scroll.GetValue(_mouse, null) : null;
                            var readValue = control != null
                                ? control.GetType().GetMethod("ReadValue", Type.EmptyTypes)
                                : null;
                            if (readValue != null)
                            {
                                object value = readValue.Invoke(control, null);
                                return value is Vector2 ? ((Vector2)value).y : 0f;
                            }
                        }
                        else
                        {
                            NoteInputSystemUnavailable();
                        }
                    }
                    // current が null 等で取れない場合は旧Inputへ落とす。
                }
                catch (Exception)
                {
                    _useInputSystem = false;
                }
            }
            if (_legacyBroken) return 0f;
            try
            {
                return Input.mouseScrollDelta.y;
            }
            catch (Exception)
            {
                MarkLegacyBroken();
                return 0f;
            }
        }

        /// <summary>マウス左クリックがこのフレームに押されたか（カーソル固定・攻撃用）。</summary>
        public static bool MouseClicked()
        {
            return MouseButtonPressed(0, "leftButton");
        }

        /// <summary>マウス右クリックがこのフレームに押されたか（ダッシュ用）。</summary>
        public static bool MouseRightClicked()
        {
            return MouseButtonPressed(1, "rightButton");
        }

        private static bool MouseButtonPressed(int legacyButton, string inputSystemProperty)
        {
            EnsureInitialized();
            if (_useInputSystem)
            {
                try
                {
                    if (_mouseCurrent != null)
                    {
                        _mouse = _mouseCurrent.GetValue(null, null);
                        if (_mouse != null)
                        {
                            var button = _mouse.GetType().GetProperty(inputSystemProperty,
                                BindingFlags.Public | BindingFlags.Instance);
                            var control = button != null
                                ? button.GetValue(_mouse, null)
                                : null;
                            var wasPressed = control != null
                                ? control.GetType().GetProperty("wasPressedThisFrame",
                                    BindingFlags.Public | BindingFlags.Instance)
                                : null;
                            if (wasPressed != null)
                                return (bool)wasPressed.GetValue(control, null);
                        }
                        else
                        {
                            NoteInputSystemUnavailable();
                        }
                    }
                    // current が null 等で取れない場合は旧Inputへ落とす。
                }
                catch (Exception)
                {
                    _useInputSystem = false;
                }
            }
            if (_legacyBroken) return false;
            try
            {
                return Input.GetMouseButtonDown(legacyButton);
            }
            catch (Exception)
            {
                MarkLegacyBroken();
                return false;
            }
        }

        private static bool LegacyHeld(HeroKey key)
        {
            if (_legacyBroken) return false;
            try
            {
                return Input.GetKey(LegacyKeys[key]);
            }
            catch (Exception)
            {
                MarkLegacyBroken();
                return false;
            }
        }

        private static bool LegacyPressed(HeroKey key)
        {
            if (_legacyBroken) return false;
            try
            {
                return Input.GetKeyDown(LegacyKeys[key]);
            }
            catch (Exception)
            {
                MarkLegacyBroken();
                return false;
            }
        }

        private static void MarkLegacyBroken()
        {
            _legacyBroken = true;
            Warning = "キーボード入力が読めません。Edit > Project Settings > Player > " +
                      "Active Input Handling を Both にして再生し直してください。";
        }
    }
}
