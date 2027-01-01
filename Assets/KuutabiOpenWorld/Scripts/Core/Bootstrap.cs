using UnityEngine;
using KuutabiOpenWorld.Enemy;
using KuutabiOpenWorld.Player;
using KuutabiOpenWorld.World;

namespace KuutabiOpenWorld
{
    /// <summary>
    /// 再生開始時に世界・主人公・カメラ・HUDを生成する入口。
    /// 空のシーンでも再生すれば島が始まる。手置きのシーンを正としない。
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        private static bool _started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (_started) return;
            if (FindFirstObjectByType<Bootstrap>() != null) return;
            _started = true;
            var go = new GameObject("[Kuutabi] Root");
            go.AddComponent<Bootstrap>();
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);

            var worldRoot = new GameObject("[Kuutabi] World");
            worldRoot.transform.SetParent(transform, false);
            WorldBuilder.Build(worldRoot.transform);

            var cameraRigGo = new GameObject("[Kuutabi] CameraRig");
            cameraRigGo.transform.SetParent(transform, false);
            var cameraRig = cameraRigGo.AddComponent<CameraRig>();

            var playerGo = new GameObject("[Kuutabi] Player");
            playerGo.transform.SetParent(transform, false);
            var player = playerGo.AddComponent<PlayerController>();
            player.Init(cameraRig);
            cameraRig.Init(playerGo.transform, player.Form);

            var enemyRoot = new GameObject("[Kuutabi] Enemies");
            enemyRoot.transform.SetParent(transform, false);
            EnemySpawner.SpawnAll(enemyRoot.transform, playerGo.transform);

            gameObject.AddComponent<FullscreenToggle>();

            var hud = gameObject.AddComponent<Hud>();
            hud.Init(player);

            Debug.Log("[Kuutabi] " + KuutabiConfig.VersionLabel +
                      " 世界を生成しました。主人公素材: " + player.Hero.LoadSummary);
        }
    }
}
