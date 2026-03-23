using CaseJam.Data;
using UnityEngine;

namespace CaseJam.Runtime
{
    public enum PassengerRuntimeState
    {
        Grid,
        Dock,
        Boarding,
        Boarded
    }

    public class RuntimePassenger : MonoBehaviour
    {
        private static readonly Color HiddenColor = UnityEngine.Color.black;

        private MaterialPropertyBlock propertyBlock;
        private Renderer[] cachedRenderers;
        private Color normalColor = UnityEngine.Color.white;

        public PassengerColor Color { get; private set; }

        public Vector2Int GridPosition { get; private set; }

        public PassengerRuntimeState State { get; private set; }

        public bool StartsHidden { get; private set; }

        public bool IsHiddenVisual { get; private set; }

        public void Initialize(PassengerColor color, Vector2Int gridPosition)
        {
            Initialize(color, gridPosition, false);
        }

        public void Initialize(PassengerColor color, Vector2Int gridPosition, bool startsHidden)
        {
            Color = color;
            GridPosition = gridPosition;
            State = PassengerRuntimeState.Grid;
            StartsHidden = startsHidden;

            normalColor = LevelSpawner.ToRuntimeColor(color);
            gameObject.SetActive(true);

            SetHiddenVisual(startsHidden);
        }

        public void SetState(PassengerRuntimeState state)
        {
            State = state;
        }

        public void UpdateHiddenVisualFromPath(bool hasPathToExit)
        {
            if (!StartsHidden)
            {
                return;
            }

            SetHiddenVisual(!hasPathToExit);
        }

        private void SetHiddenVisual(bool hidden)
        {
            IsHiddenVisual = hidden;
            ApplyVisualColor(hidden ? HiddenColor : normalColor);
        }

        private void ApplyVisualColor(Color color)
        {
            if (cachedRenderers == null)
            {
                cachedRenderers = GetComponentsInChildren<Renderer>(true);
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer renderer = cachedRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
