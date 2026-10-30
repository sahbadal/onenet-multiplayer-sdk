using UnityEngine;

namespace OneNet
{
    [AddComponentMenu("OneNet/Spawn Point")]
    public sealed class SpawnPoint : MonoBehaviour
    {
        [Tooltip("Lower values are used first.")]
        [SerializeField] private int order;

        public int Order => order;

        private void OnDrawGizmos()
        {
            var center = transform.position + Vector3.up * 0.5f;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireSphere(center, 0.5f);
            Gizmos.DrawLine(center, center + transform.forward);
        }
    }
}
