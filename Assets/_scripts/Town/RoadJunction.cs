using System.Collections.Generic;
using UnityEngine;

namespace LostCatsPrototype
{
    // Position at the intersection of the road centre lines. A single
    // connection marks the centre of a turnaround at the end of a street.
    public sealed class RoadJunction : MonoBehaviour
    {
        [Tooltip("Include the reverse connection at the other end of each street.")]
        public RoadJunction[] exits;
        public bool IsEnd => exits.Length == 1;
        public Vector3 Position => transform.position;

        readonly List<TrafficCar> waiting = new List<TrafficCar>();
        TrafficCar occupant;

        public RoadJunction ChooseExit(RoadJunction from, float straightWeight)
        {
            if (IsEnd) return exits[0];
            var incoming = (Position - from.Position).normalized;
            float total = 0;
            RoadJunction choice = null;
            foreach (var exit in exits)
            {
                if (!exit || exit == from || !exit.enabled || !exit.gameObject.activeInHierarchy) continue;
                bool straight = Vector3.Dot(incoming, (exit.Position - Position).normalized) > .95f;
                float weight = straight ? straightWeight : 1;
                total += weight;
                if (!choice || Random.value * total < weight) choice = exit;
            }
            return choice;
        }

        // Admit one car at a time. Keep the queue in arrival order even
        // when a car has to wait for a pedestrian before it can leave.
        public bool Request(TrafficCar car)
        {
            if (occupant == car) return true;
            if (!waiting.Contains(car)) waiting.Add(car);
            if (occupant || waiting[0] != car) return false;
            waiting.RemoveAt(0);
            occupant = car;
            return true;
        }

        public void Release(TrafficCar car)
        {
            if (occupant == car) occupant = null;
            waiting.Remove(car);
        }

        void OnDrawGizmosSelected()
        {
            if (exits == null) return;
            Gizmos.color = IsEnd ? Color.yellow : Color.cyan;
            Gizmos.DrawWireSphere(Position, .85f);
            foreach (var exit in exits)
                if (exit) Gizmos.DrawLine(Position,exit.Position);
        }
    }
}
