using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaseJam.Data
{
    public enum TunnelDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    [Serializable]
    public class TunnelData
    {
        [SerializeField] private Vector2Int cell;
        [SerializeField] private TunnelDirection direction = TunnelDirection.Up;
        [SerializeField] private List<PassengerColor> passengers = new List<PassengerColor>();
        [SerializeField] private int capacity = 1;

        public Vector2Int Cell
        {
            get => cell;
            set => cell = value;
        }

        public TunnelDirection Direction
        {
            get => direction;
            set => direction = value;
        }

        public List<PassengerColor> Passengers => passengers;

        public int Capacity
        {
            get => capacity;
            set => capacity = Mathf.Max(0, value);
        }

        public TunnelData Clone()
        {
            TunnelData clone = new TunnelData
            {
                cell = cell,
                direction = direction,
                capacity = capacity
            };

            clone.passengers = new List<PassengerColor>(passengers);
            return clone;
        }
    }
}
