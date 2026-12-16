using System;
using UnityEngine;

namespace CourierDash.City
{
    [Serializable] public sealed class CPCheckpoint
    {
        public Transform street, roof;
        /// <summary>Street respawn below 2.5 m, roof respawn above it.</summary>
        public Vector3 RespawnFor(Vector3 position)
        {
            if (roof != null && (position.y > 2.5f || street == null)) return roof.position;
            return street != null ? street.position : position;
        }
    }

    /// <summary>
    /// One delivery route. The city is shared by all routes; this object only holds the markers
    /// (parcel pedestal, customer door, checkpoint gates) that are visible while the route is active.
    /// </summary>
    public sealed class CPLevel : MonoBehaviour
    {
        public string routeId, title, description;
        public float timeLimit = 90, goldTime = 35, silverTime = 55;
        public Transform spawn, pickup, delivery;
        public GameObject startGate;
        public CPCheckpoint[] checkpoints;
        public CPMovingPlatform[] movingPlatforms;
        public void ResetPlatforms()
        {
            if (movingPlatforms == null) return;
            foreach (CPMovingPlatform platform in movingPlatforms) if (platform != null) platform.ResetMotion();
        }
    }
}
