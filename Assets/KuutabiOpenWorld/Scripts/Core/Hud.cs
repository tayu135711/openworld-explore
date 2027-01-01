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
        }

        private void Update()
        {
            float current = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;
            _fps = _fps <= 0f ? current : Mathf.Lerp(_fps, current, Time.deltaTime * 2f);
        }

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 15,
                padding = new RectOffset(10, 10, 8, 8),
            };
            var warnStyle = new GUIStyle(style);
            warnStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);

            string formLabel = _player != null && _player.Form == 1 ? "第二形態" : "第一形態";
            string assetLabel = _player != null && _player.Hero != null
                ? _player.Hero.LoadSummary
                : "";
            string text =
                KuutabiConfig.VersionLabel + "  /  " + formLabel +
                "  /  FPS " + Mathf.RoundToInt(_fps) + "\n" +
                assetLabel + "\n" +
                "WASD: 移動 / Shift: 走る / Space: ジャンプ / R: 変身（自由切替）\n" +
                "マウス: 視点（画面をクリックで固定、Escで解除）/ 矢印キーでも視点\n" +
                "J: 攻撃 / K: 技 / 1: ダンス / 2: お辞儀 / 3: 勝利 / 4: 眠る";
            GUI.Box(new Rect(10f, 10f, 560f, 118f), text, style);

            float y = 136f;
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
