using System;
using UnityEngine;

namespace CaseJam.Data
{
    [Serializable]
    public class BusData
    {
        [SerializeField] private PassengerColor color;
        [SerializeField] private int capacity = 3;
        [SerializeField] private int orderIndex;

        public PassengerColor Color
        {
            get => color;
            set => color = value;
        }

        public int Capacity
        {
            get => capacity;
            set => capacity = Mathf.Max(1, value);
        }

        public int OrderIndex => orderIndex;

        public void SetOrderIndex(int index)
        {
            orderIndex = Mathf.Max(0, index);
        }

        public BusData Clone()
        {
            return new BusData
            {
                color = color,
                capacity = capacity,
                orderIndex = orderIndex
            };
        }
    }
}
