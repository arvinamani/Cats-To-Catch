using System.Collections.Generic;
using UnityEngine;
using static LostCatsPrototype.CatPerception;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(PathFollowingMotor))]
    public sealed class CatController : MonoBehaviour
    {
        public enum State { Patrol, Flee, Hide, ApproachFood, Eat, Captured }
        [Header("Identity and routes")]
        public string catName = "Cat";
        public CatSession session;
        public Transform[] patrolPoints, hidingSpots;
        public CatPerception perception = new CatPerception();
        public CatEscapePlanner escape = new CatEscapePlanner();
        [Tooltip("Seconds between decisions, including checking for a visible player.")]
        [Min(.02f)] public float thinkInterval = .12f;
        [Tooltip("Speed while patrolling or approaching food, in units per second.")]
        [Min(.1f)] public float patrolSpeed = 2;
        [Tooltip("Speed while escaping to shelter, in units per second.")]
        [Min(.1f)] public float fleeSpeed = 4.4f;
        [Header("Interaction")]
        [Min(0)] public float hideDuration = 60;
        [Min(0)] public float eatDuration = 4;
        [Tooltip("Stepping this close to an occupied marker flushes the cat out. A player farther away only delays emergence.")]
        [Min(0)] public float flushRadius = .8f;
        [InspectorName("Overhead Capture Radius"), Tooltip("Only the old overhead scene uses this radius. First person uses Player Grab on the player.")]
        [Min(.1f)] public float captureRadius = 1.25f;
        public State CurrentState { get; private set; }
        public Transform Shelter { get; private set; }
        public string Decision { get; private set; }
        public float SecondsLeft => Mathf.Max(0, stateUntil - Time.time);
        public bool SeesPlayer => perception.Detects(motor.grid, transform.position, session.player.position);
        public PathFollowingMotor Motor => motor;
        public int PatrolIndex => patrolIndex;
        PathFollowingMotor motor;
        CatFood food;
        int patrolIndex = -1;
        float stateUntil, nextThink, nextRetry;
        readonly List<Vector3> candidatePath = new List<Vector3>();
        readonly List<Vector3> foodPath = new List<Vector3>();

        void Awake() => motor = GetComponent<PathFollowingMotor>();
        void OnEnable()
        {
            if (!session)
                foreach (var manager in FindObjectsByType<GameManager>())
                    if (manager.gameObject.scene == gameObject.scene) { session = manager; break; }
            if (session is GameManager game && game) game.Register(this);
        }

        void OnDisable()
        {
            // Rescued cats stay in the total even though their objects are hidden.
            if (CurrentState != State.Captured && session is GameManager game && game)
                game.Unregister(this);
        }

        void Start()
        {
            motor.speed = patrolSpeed;
            Enter(State.Patrol);
        }

        void Update()
        {
            if (CurrentState == State.Captured || session == null || session.Finished) return;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + thinkInterval;
                State action = Decide(out var target);
                if (action != CurrentState) Enter(action, target);
                else if (action == State.Patrol && !motor.HasPath && Time.time >= nextRetry) NextPatrolPoint();
                else if (action == State.Flee && NeedsReplan()) PlanEscape();
            }
            // Apply Inspector edits during the current state without restarting its route or timer.
            motor.speed = CurrentState == State.Flee ? fleeSpeed : patrolSpeed;
        }

        // Reactive selector. Only Enter and the active state's continuation issue movement.
        State Decide(out CatFood target)
        {
            target = null;
            bool danger = SeesPlayer;
            if (CurrentState == State.Eat && SecondsLeft > 0) return State.Eat;
            if (CurrentState == State.Flee)
            {
                if (escape.Available(this, Shelter) && Distance(transform.position, Shelter.position) < .16f)
                    return State.Hide;
                if (Shelter != null || danger || motor.HasPath) return State.Flee;
                return State.Patrol;
            }
            if (CurrentState == State.Hide)
            {
                if (!Shelter || !Shelter.gameObject.activeInHierarchy ||
                    Distance(Shelter.position, session.player.position) < flushRadius)
                    return State.Flee;
                if (danger || Distance(transform.position, session.player.position) < perception.shelterSafetyDistance)
                    return State.Hide;
                target = FindFood();
                if (target != null) return State.ApproachFood;
                return SecondsLeft > 0 ? State.Hide : State.Patrol;
            }
            if (danger) return State.Flee;
            if (CurrentState == State.ApproachFood)
            {
                if (!perception.SafeFood(food, transform.position, session.player.position)) return State.Patrol;
                if (Distance(transform.position, food.transform.position) < .25f) return State.Eat;
                return motor.HasPath ? State.ApproachFood : State.Patrol;
            }
            target = FindFood();
            return target != null ? State.ApproachFood : State.Patrol;
        }

        CatFood FindFood()
        {
            CatFood best = null;
            float shortest = float.PositiveInfinity;
            foreach (var item in session.Foods)
            {
                if (!perception.SafeFood(item, transform.position, session.player.position) ||
                    !motor.grid.FindPath(transform.position, item.transform.position, candidatePath)) continue;
                float length = CatEscapePlanner.Length(transform.position, candidatePath);
                if (length >= shortest) continue;
                shortest = length;
                best = item;
                foodPath.Clear();
                foodPath.AddRange(candidatePath);
            }
            return best;
        }

        void Enter(State state, CatFood target = null)
        {
            if (state == State.Eat && (food == null || !food.TryConsume())) state = State.Patrol;
            if (state != State.Hide) Shelter = null;
            food = target;
            CurrentState = state;
            stateUntil = 0;
            switch (state)
            {
                case State.Patrol:
                    NextPatrolPoint();
                    break;
                case State.Flee:
                    PlanEscape();
                    break;
                case State.Hide:
                    Decision = "Sheltered";
                    stateUntil = Time.time + hideDuration;
                    motor.Stop();
                    break;
                case State.ApproachFood:
                    Decision = "Safe food";
                    motor.Follow(foodPath);
                    break;
                case State.Eat:
                    Decision = "Capture window";
                    stateUntil = Time.time + eatDuration;
                    motor.Stop();
                    break;
                case State.Captured:
                    Decision = "Rescued";
                    motor.Stop();
                    break;
            }
        }

        bool NeedsReplan()
        {
            if (Shelter == null) return Time.time >= nextRetry;
            return !escape.Available(this, Shelter) || !motor.grid.Walkable(Shelter.position) ||
                !motor.HasPath || !escape.RouteSafe(transform.position,motor.Path,motor.Waypoint,session.player.position) ||
                Distance(motor.Path[motor.Path.Count - 1], Shelter.position) > .1f;
        }

        void PlanEscape()
        {
            Shelter = escape.Escape(this, motor);
            Decision = Shelter != null ? "Escape" : "Evade and retry";
            nextRetry = Time.time + escape.retryInterval;
        }

        void NextPatrolPoint()
        {
            nextRetry = Time.time + thinkInterval;
            if (patrolPoints != null)
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                var point = patrolPoints[patrolIndex];
                if (point == null || Distance(transform.position,point.position) < .1f || !motor.GoTo(point.position)) continue;
                Decision = "Waypoint " + (patrolIndex + 1);
                return;
            }
            motor.Stop();
            Decision = "No valid waypoint";
            nextRetry = Time.time + 1;
        }

        public bool Exposed => isActiveAndEnabled && session != null && !session.Finished &&
            CurrentState != State.Hide && CurrentState != State.Captured;

        public bool CanCapture() => session is OverheadGameManager && Exposed &&
            Distance(transform.position, session.player.position) <= captureRadius &&
            perception.Visible(motor.grid, transform.position, session.player.position);

        public void Capture()
        {
            if (CanCapture()) TrySecure();
        }

        // Only the interaction controller validates geometry. The cat owns the state transition.
        internal bool TrySecure()
        {
            if (!Exposed) return false;
            Enter(State.Captured);
            session.RegisterCapture(this);
            gameObject.SetActive(false);
            return true;
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || !CatSession.DebugVisible || motor == null || session == null) return;
            Gizmos.color = SeesPlayer ? Color.red : Color.green;
            Gizmos.DrawLine(transform.position+Vector3.up*.35f,session.player.position+Vector3.up*.65f);
            if (Shelter != null) Gizmos.DrawLine(transform.position, Shelter.position);
        }
    }
}
