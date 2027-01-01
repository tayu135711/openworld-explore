using UnityEngine;
using KuutabiOpenWorld.Player;

namespace KuutabiOpenWorld
{
    /// <summary>画面表示（操作説明・形態・FPS・お知らせ）。日本語で平易に。</summary>
    public class Hud : MonoBehaviour
    {
        private static Hud _instance;
        private PlayerController _player;
        private string _message = "";
        private float _messageUntil;
        private float _fps;

        // 操作説明（チュートリアル）は小さく薄く出し、開始後しばらくで消える。
        // Hキーでいつでも表示/非表示を切り替えられる（kani要望で邪魔にならない形に）。
        private const float HelpShowSeconds = 12f;
        private const float HelpFadeSeconds = 2f;
        private float _startedAt;
        private bool _helpManual;
        private bool _helpShown = true;

        public static void ShowMessage(string message)
        {
            if (_instance == null) return;
            _instance._message = message;
            _instance._messageUntil = Time.time + 3.5f;
        }

        public void Init(PlayerController player)
        {
            _instance = this;
            _player = player;
            _startedAt = Time.time;
        }

        private void Update()
        {
            float current = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;
            _fps = _fps <= 0f ? current : Mathf.Lerp(_fps, current, Time.deltaTime * 2f);

            if (InputReader.Pressed(HeroKey.ToggleHelp))
            {
                // 現在見えているかどうかを基準に切り替える
                _helpShown = HelpAlpha() <= 0.01f;
                _helpManual = true;
            }
        }

        private float HelpAlpha()
        {
            if (_helpManual) return _helpShown ? 0.85f : 0f;
            float elapsed = Time.time - _startedAt;
            float fade = Mathf.Clamp01((HelpShowSeconds + HelpFadeSeconds - elapsed) / HelpFadeSeconds);
            return fade * 0.85f;
        }

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                padding = new RectOffset(8, 8, 5, 5),
            };
            var smallStyle = new GUIStyle(style) { fontSize = 12 };
            var warnStyle = new GUIStyle(style);
            warnStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);

            string formLabel = _player != null && _player.Form == 1 ? "第二形態" : "第一形態";
            string assetLabel = _player != null && _player.Hero != null
                ? _player.Hero.LoadSummary
                : "";

            // 目印（版・形態・FPS・素材）は小さく薄く1行だけ常時残す
            string marker =
                KuutabiConfig.VersionLabel + "  /  " + formLabel +
                "  /  FPS " + Mathf.RoundToInt(_fps) + "  /  " + assetLabel;
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.Box(new Rect(10f, 10f, 640f, 24f), marker, smallStyle);
            GUI.color = Color.white;

            // スキルの残り時間は目印の下に小さく薄く常時出す
            if (_player != null)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.65f);
                GUI.Box(new Rect(10f, 36f, 640f, 22f), _player.SkillCooldownLabel, smallStyle);
                GUI.color = Color.white;
            }

            float y = 62f;
            float helpAlpha = HelpAlpha();
            if (helpAlpha > 0.01f)
            {
                string help =
                    "WASD: 移動 / 左Shift: 走る / Space: ジャンプ / R: 変身（自由切替）\n" +
                    "マウス: 視点（クリックで固定、Escで解除）/ ホイール: 距離 / 矢印キーでも視点\n" +
                    "左クリック: 攻撃（連打で連続攻撃）/ 右クリック: ダッシュ / J: 攻撃\n" +
                    "E: ブレス / Q: ベノムノヴァ / K: 技\n" +
                    "1: ダンス / 2: お辞儀 / 3: 勝利 / 4: 眠る / H: この説明の表示切替\n" +
                    "F11: 全画面／ウィンドウ切替（ビルド時）";
                GUI.color = new Color(1f, 1f, 1f, helpAlpha);
                GUI.Box(new Rect(10f, y, 560f, 94f), help, smallStyle);
                GUI.color = Color.white;
                y += 100f;
            }
            if (_player != null && _player.Hero != null && !_player.Hero.AnyAssetLoaded)
            {
                GUI.Box(new Rect(10f, y, 560f, 44f),
                    "主人公の素材が読み込めず、仮の姿で表示しています。\n" +
                    "glTFast（com.unity.cloud.gltfast）が入っているか確認してください。",
                    warnStyle);
                y += 52f;
            }
            if (_player != null && _player.Hero != null && _player.Hero.AnyClipsMissing)
            {
                GUI.Box(new Rect(10f, y, 560f, 44f),
                    "主人公の素材は読めましたが、動き（クリップ）が0本です。\n" +
                    "glTFastの取り込み設定を確認してください。",
                    warnStyle);
                y += 52f;
            }
            if (!string.IsNullOrEmpty(InputReader.Warning))
            {
                GUI.Box(new Rect(10f, y, 560f, 44f), InputReader.Warning, warnStyle);
                y += 52f;
            }
            if (!string.IsNullOrEmpty(_message) && Time.time < _messageUntil)
            {
                GUI.Box(new Rect(10f, Screen.height - 54f, 560f, 40f), _message, style);
            }
        }
    }
}
