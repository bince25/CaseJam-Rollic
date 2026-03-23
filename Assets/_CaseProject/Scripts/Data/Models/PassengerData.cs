using System;
using UnityEngine;

namespace CaseJam.Data
{
    [Serializable]
    public class PassengerData
    {
        [SerializeField] private PassengerColor color;
        [SerializeField] private int variant;

        public PassengerColor Color
        {
            get => color;
            set => color = value;
        }

        public int Variant
        {
            get => variant;
            set => variant = value;
        }

        public PassengerData Clone()
        {
            return new PassengerData
            {
                color = color,
                variant = variant
            };
        }
    }
}
