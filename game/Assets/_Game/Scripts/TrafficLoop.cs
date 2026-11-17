using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Drives a few cars along the street and wraps them around, so the town never looks frozen.
    public sealed class TrafficLoop : MonoBehaviour
    {
        private const float MinX = -26f;
        private const float MaxX = 64f;
        private readonly List<Transform> cars = new List<Transform>();
        private readonly List<float> speeds = new List<float>();

        public void Add(Transform car, float speed)
        {
            cars.Add(car);
            speeds.Add(speed);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < cars.Count; i++)
            {
                Vector3 p = cars[i].position;
                p.x += speeds[i] * dt;
                if (p.x > MaxX) p.x = MinX;
                else if (p.x < MinX) p.x = MaxX;
                cars[i].position = p;
            }
        }
    }
}
