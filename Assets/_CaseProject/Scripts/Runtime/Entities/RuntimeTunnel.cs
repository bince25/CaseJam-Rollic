using TMPro;
using UnityEngine;
using CaseJam.Data;

namespace CaseJam.Runtime
{
    public sealed class RuntimeTunnel : MonoBehaviour
    {
        [SerializeField] private TMP_Text remainingCountText;
        [SerializeField] private Transform arrowTransform;

        public int RemainingCount { get; private set; }

        private void Awake()
        {
            RefreshLabel();
        }

        public void Initialize(int remainingCount)
        {
            SetRemainingCount(remainingCount);
            gameObject.SetActive(true);
        }

        public void SetDirection(TunnelDirection direction)
        {
            float zRotation;
            switch (direction)
            {
                case TunnelDirection.Up:
                    zRotation = 0f;
                    break;
                case TunnelDirection.Down:
                    zRotation = 180f;
                    break;
                case TunnelDirection.Right:
                    zRotation = -90f;
                    break;
                case TunnelDirection.Left:
                    zRotation = 90f;
                    break;
                default:
                    zRotation = 0f;
                    break;
            }

            arrowTransform.localRotation = Quaternion.Euler(0f, 0f, zRotation);
        }

        public void SetRemainingCount(int remainingCount)
        {
            RemainingCount = Mathf.Max(0, remainingCount);
            RefreshLabel();
        }

        private void RefreshLabel()
        {
            remainingCountText.text = RemainingCount.ToString();
        }
    }
}
