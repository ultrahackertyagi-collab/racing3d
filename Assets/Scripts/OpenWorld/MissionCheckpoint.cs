using UnityEngine;
using VelocityRush.Cars;

namespace VelocityRush.OpenWorld
{
    [RequireComponent(typeof(Collider))]
    public class MissionCheckpoint : MonoBehaviour
    {
        [SerializeField, Min(0)] private int checkpointIndex;

        public void SetCheckpointIndex(int index) => checkpointIndex = index < 0 ? 0 : index;

        private void OnTriggerEnter(Collider other)
        {
            CarController car = other.GetComponentInParent<CarController>();
            if (car == null || !car.IsPlayer) return;
            OpenWorldManager manager = FindObjectOfType<OpenWorldManager>();
            if (manager != null) manager.RegisterMissionCheckpoint(checkpointIndex);
        }
    }
}
