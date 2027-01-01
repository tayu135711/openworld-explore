using UnityEngine;

namespace KuutabiOpenWorld.World
{
    /// <summary>雲をゆっくり流す。島の上空を回り続ける。</summary>
    public class CloudDrifter : MonoBehaviour
    {
        private float _speed;

        public void Init(float speed)
        {
            _speed = speed;
        }

        private void Update()
        {
            transform.position += Vector3.right * (_speed * Time.deltaTime);
            if (transform.position.x > 340f)
            {
                var p = transform.position;
                p.x = -340f;
                transform.position = p;
            }
        }
    }
}
