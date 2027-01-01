using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>雲をゆっくり流す。島の上空を回り続ける。</summary>
    public class CloudDrifter : MonoBehaviour
    {
        private float _speed;
        private int _frame;
        private float _accumulated;

        public void Init(float speed)
        {
            _speed = speed;
        }

        private void Update()
        {
            // 軽量化: 3フレームに1回だけ動かす（雲は遅いので見た目は変わらない）
            _accumulated += Time.deltaTime;
            if (++_frame % 3 != 0) return;
            transform.position += Vector3.right * (_speed * _accumulated);
            _accumulated = 0f;
            if (transform.position.x > 340f)
            {
                var p = transform.position;
                p.x = -340f;
                transform.position = p;
            }
        }
    }
}
