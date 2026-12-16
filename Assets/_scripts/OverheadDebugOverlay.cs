using UnityEngine;

namespace LostCatsPrototype
{
    // Game view diagnostics, independent of the editor Gizmos switch.
    static class OverheadDebugOverlay
    {
        static Vector2 Project(Camera view, Vector3 p, float scale)
        {
            Vector3 screen = view.WorldToScreenPoint(p);
            return new Vector2(screen.x, Screen.height - screen.y) / scale;
        }

        static void Line(Vector2 a, Vector2 b, Color color, float width = 1.5f)
        {
            Vector2 d = b - a;
            Matrix4x4 saved = GUI.matrix;
            Color tint = GUI.color;
            GUI.color = color;
            GUI.matrix = saved * Matrix4x4.TRS(a, Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg), Vector3.one);
            GUI.DrawTexture(new Rect(0,-width*.5f,d.magnitude,width), Texture2D.whiteTexture);
            GUI.matrix = saved;
            GUI.color = tint;
        }

        static void Route(Camera view, PathFollowingMotor motor, float scale)
        {
            Vector3 start = motor.transform.position + Vector3.up * .2f;
            Vector2 origin = Project(view,start,scale), prev = origin;
            for (int i = motor.Waypoint; i < motor.Path.Count; i++)
            {
                Vector2 next = Project(view,motor.Path[i],scale);
                Line(prev,next,Color.cyan,2);
                prev = next;
            }
            if (motor.HasPath) GUI.DrawTexture(new Rect(prev.x-3,prev.y-3,6,6), Texture2D.whiteTexture);
            Line(origin,Project(view,start + motor.Velocity*.55f,scale),Color.yellow,3);
            Line(origin,Project(view,start + motor.Steering*.09f,scale),Color.magenta,2);
        }

        public static void Draw(OverheadGameManager session, float scale)
        {
            if (Event.current.type != EventType.Repaint) return;
            Camera view = session.view;
            Route(view,session.playerMotor,scale);
            foreach (var cat in session.cats)
            {
                if (cat == null || !cat.isActiveAndEnabled) continue;
                Route(view,cat.Motor,scale);
                Vector3 pos = cat.transform.position;
                Vector2 origin = Project(view,pos,scale);
                Color color = cat.SeesPlayer ? new Color(1,.15f,.1f,.85f) : new Color(.05f,.36f,.24f,.55f);
                float radius = cat.perception.detectionRadius;
                Vector2 prev = Project(view,pos + Vector3.right * radius,scale);
                for (int i = 1; i <= 40; i++)
                {
                    float angle = i * Mathf.PI / 20;
                    Vector2 next = Project(view,pos + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius,scale);
                    Line(prev,next,color);
                    prev = next;
                }
                if (CatPerception.Distance(pos,session.player.position) <= radius)
                    Line(origin,Project(view,session.player.position,scale),color);
                string detail = cat.Decision;
                if (cat.Shelter != null) detail += " / " + cat.Shelter.name;
                if (cat.SecondsLeft > 0) detail += $" {cat.SecondsLeft:0.0}s";
                if (cat.CanCapture()) detail = "E  Catch";
                float y = origin.y < 145 ? origin.y + 13 : origin.y - 64;
                GUI.Box(new Rect(Mathf.Clamp(origin.x - 95, 0, Screen.width / scale - 190), y,190,42),
                    $"{cat.catName}    {cat.CurrentState}\n{detail}");
            }
        }
    }
}
