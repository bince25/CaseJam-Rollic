using System;
using UnityEngine;

namespace CaseJam.Data
{
    [Serializable]
    public class CellData
    {
        [SerializeField] private Vector2Int gridPosition;
        [SerializeField] private bool isActive = true;
        [SerializeField] private bool hasPassenger;
        [SerializeField] private PassengerData passenger;
        [SerializeField] private bool isHiddenPassenger;
        [SerializeField] private bool isTunnel;
        [SerializeField] private TunnelData tunnelData;

        public Vector2Int GridPosition
        {
            get => gridPosition;
            set => gridPosition = value;
        }

        public bool IsActive
        {
            get => isActive;
            set => isActive = value;
        }

        public bool HasPassenger
        {
            get => hasPassenger && passenger != null;
            set => hasPassenger = value;
        }

        public PassengerData Passenger
        {
            get => passenger;
            set
            {
                passenger = value;
                hasPassenger = passenger != null;
                if (passenger == null)
                {
                    isHiddenPassenger = false;
                }
            }
        }

        public bool IsHiddenPassenger
        {
            get => hasPassenger && passenger != null && isHiddenPassenger;
            set => isHiddenPassenger = value;
        }

        public bool IsTunnel
        {
            get => isTunnel;
            set => isTunnel = value;
        }

        public TunnelData TunnelData
        {
            get => tunnelData;
            set => tunnelData = value;
        }

        public CellData Clone()
        {
            return new CellData
            {
                gridPosition = gridPosition,
                isActive = isActive,
                hasPassenger = hasPassenger,
                passenger = passenger != null ? passenger.Clone() : null,
                isHiddenPassenger = isHiddenPassenger,
                isTunnel = isTunnel,
                tunnelData = tunnelData != null ? tunnelData.Clone() : null
            };
        }
    }
}
