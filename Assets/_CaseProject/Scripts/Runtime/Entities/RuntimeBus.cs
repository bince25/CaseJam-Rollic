using CaseJam.Data;
using TMPro;
using UnityEngine;

namespace CaseJam.Runtime
{
    public class RuntimeBus : MonoBehaviour
    {
        private const float BoardingOffsetStep = 0.4f;

        [SerializeField] private TMP_Text capacityText;

        private MaterialPropertyBlock propertyBlock;

        public PassengerColor Color { get; private set; }

        public int Capacity { get; private set; }

        public int FilledCount { get; private set; }

        public int QueueIndex { get; private set; }

        public bool HasDeparted { get; private set; }

        public bool IsFull => FilledCount >= Capacity;

        public int RemainingCapacity => Mathf.Max(0, Capacity - FilledCount);

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            UpdateCapacityText();
        }

        public void Initialize(PassengerColor color, int capacity, int queueIndex)
        {
            Color = color;
            Capacity = Mathf.Max(1, capacity);
            QueueIndex = Mathf.Max(0, queueIndex);
            FilledCount = 0;
            HasDeparted = false;
            ApplyBusColor(Color);
            UpdateCapacityText();
            gameObject.SetActive(true);
        }

        public Vector3 GetBoardTargetWorldPosition()
        {
            float laneOffset = (FilledCount % 3) * BoardingOffsetStep;
            float rowOffset = (FilledCount / 3) * BoardingOffsetStep;
            return transform.position + new Vector3(-0.4f + laneOffset, 0.6f, -0.4f + rowOffset);
        }

        public void BoardOne()
        {
            FilledCount = Mathf.Min(Capacity, FilledCount + 1);
            UpdateCapacityText();
        }

        public void UnboardOne()
        {
            FilledCount = Mathf.Max(0, FilledCount - 1);
            UpdateCapacityText();
        }

        public void MarkDeparted()
        {
            HasDeparted = true;
            gameObject.SetActive(false);
        }

        private void UpdateCapacityText()
        {
            capacityText.text = RemainingCapacity.ToString();
        }

        private void ApplyBusColor(PassengerColor color)
        {
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            Color runtimeColor = ToRuntimeColor(color);
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer.sharedMaterials.Length <= 1)
                {
                    continue;
                }

                renderer.GetPropertyBlock(propertyBlock, 1);
                propertyBlock.SetColor("_BaseColor", runtimeColor);
                renderer.SetPropertyBlock(propertyBlock, 1);
            }
        }

        private Color ToRuntimeColor(PassengerColor color)
        {
            switch (color)
            {
                case PassengerColor.Red:
                    return new Color(0.9f, 0.2f, 0.2f, 1f);
                case PassengerColor.Blue:
                    return new Color(0.2f, 0.45f, 0.95f, 1f);
                case PassengerColor.Green:
                    return new Color(0.2f, 0.75f, 0.3f, 1f);
                case PassengerColor.Yellow:
                    return new Color(0.95f, 0.85f, 0.25f, 1f);
                case PassengerColor.Purple:
                    return new Color(0.62f, 0.35f, 0.8f, 1f);
                case PassengerColor.Orange:
                    return new Color(0.95f, 0.5f, 0.15f, 1f);
                default:
                    return new Color(0.8f, 0.8f, 0.8f, 1f);
            }
        }
    }
}
