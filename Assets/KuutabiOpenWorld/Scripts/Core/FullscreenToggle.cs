using UnityEngine;
using KuutabiOpenWorld.Player;

namespace KuutabiOpenWorld
{
    /// <summary>
    /// F11で全画面／ウィンドウを切り替える（ビルド時）。
    /// Escはカーソル解除に使うため、全画面の切替には使わない。
    /// Editor再生中はScreen.fullScreenが効かないため、Gameビューの最大化を使う。
    /// </summary>
    public class FullscreenToggle : MonoBehaviour
    {
        private void Update()
        {
            if (!InputReader.Pressed(HeroKey.Fullscreen)) return;
#if UNITY_EDITOR
            Hud.ShowMessage("Editor再生中はGameビューの「Maximize On Play」か、" +
                            "Gameタブの最大化ボタンで全画面表示にできます。");
#else
            Screen.fullScreen = !Screen.fullScreen;
            Hud.ShowMessage(Screen.fullScreen
                ? "全画面にしました。F11でウィンドウに戻ります。"
                : "ウィンドウ表示に戻しました。F11で全画面になります。");
#endif
        }
    }
}
