using System.Collections.Generic;
using UnityEngine;
using static LostCatsPrototype.CatPerception;

namespace LostCatsPrototype
{
    [System.Serializable]
    public sealed class CatEscapePlanner
    {
        [Min(0)] public float safetyWeight = 1;
        [Min(0)] public float coverBonus = 4;
        [Min(0)] public float travelWeight = .65f;
        [Min(0)] public float routeSafetyDistance = 1.35f;
        [Min(.5f)] public float fallbackDistance = 5;
        [Min(.1f)] public float retryInterval = .8f;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<Vector3> bestPath = new List<Vector3>();

        public static float Length(Vector3 p, List<Vector3> route)
        {
            float length = 0;
            foreach (var q in route) { length += Distance(p,q); p = q; }
            return length;
        }

        public bool Available(CatController cat, Transform spot)
        {
            if (spot == null || !spot.gameObject.activeInHierarchy ||
                Distance(cat.session.player.position, spot.position) < Mathf.Max(cat.flushRadius, cat.perception.shelterSafetyDistance))
                return false;
            foreach (var other in cat.session.cats)
                if (other != null && other != cat && other.isActiveAndEnabled && other.Shelter == spot)
                    return false;
            return true;
        }

        // A covered destination is still a poor choice if the route runs directly
        // through the player. Allow a cat already inside the radius to move out.
        public bool RouteSafe(Vector3 start, List<Vector3> route, int first, Vector3 player)
        {
            float limit = Mathf.Min(routeSafetyDistance, Distance(start,player));
            start.y = player.y = 0;
            for (int i = first; i < route.Count; i++)
            {
                Vector3 end = route[i];
                end.y = 0;
                Vector3 d = end - start;
                float t = Mathf.Clamp01(Vector3.Dot(player-start,d) / Mathf.Max(.0001f,d.sqrMagnitude));
                if (Distance(start + d*t,player) + .01f < limit) return false;
                start = end;
            }
            return true;
        }

        public Transform Escape(CatController cat, PathFollowingMotor motor)
        {
            Vector3 start = cat.transform.position, threat = cat.session.player.position;
            float best = float.NegativeInfinity;
            Transform choice = null;
            if (cat.hidingSpots != null)
            foreach (var spot in cat.hidingSpots)
            {
                if (!Available(cat, spot) || !motor.grid.FindPath(start, spot.position, path) ||
                    !RouteSafe(start,path,0,threat)) continue;
                float cover = cat.perception.Visible(motor.grid, spot.position, threat) ? 0 : coverBonus;
                float score = Distance(threat, spot.position) * safetyWeight + cover - Length(start,path) * travelWeight;
                if (score <= best) continue;
                best = score;
                choice = spot;
                bestPath.Clear();
                bestPath.AddRange(path);
            }
            if (choice != null)
            {
                motor.Follow(bestPath);
                return choice;
            }

            // Try a fan of reachable goals, including shorter moves near boundaries.
            Vector3 away = start - threat;
            away.y = 0;
            if (away.sqrMagnitude < .01f) away = cat.transform.forward;
            for (int scale = 1; scale <= 4; scale *= 2)
            for (int i = 0; i < 9; i++)
            {
                float angle = ((i+1)/2) * (i%2 == 0 ? -30 : 30);
                Vector3 goal = start + Quaternion.Euler(0, angle, 0) * away.normalized * (fallbackDistance / scale);
                if (Distance(goal,threat) <= Distance(start,threat) || !motor.grid.FindPath(start,goal,path) ||
                    !RouteSafe(start,path,0,threat)) continue;
                motor.Follow(path);
                return null;
            }
            motor.Stop();
            return null;
        }
    }
}
