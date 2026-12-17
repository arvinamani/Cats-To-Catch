using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(TownWanderer))]
    public sealed class OfficerDialogue : MonoBehaviour
    {
        public FirstPersonPlayer player;
        public Key talkKey = Key.E;
        [Min(.5f)] public float talkRange = 3.5f;
        [Range(5, 70)] public float lookAngle = 25;
        [Min(1)] public float lineDuration = 5;
        public string speaker = "Officer Rivera";
        [TextArea(1, 3)] public string[] lines;
        [Header("HUD")]
        public GameObject panel;
        public Text heading, speech;

        public bool CanTalk { get; private set; }
        public bool Speaking => remaining > 0;
        TownWanderer walker;
        float remaining;
        int last = -1;

        void Awake() => walker = GetComponent<TownWanderer>();

        void OnDisable()
        {
            remaining = 0;
            CanTalk = false;
            if (walker) walker.Talking = false;
            if (panel) panel.SetActive(false);
        }

        void Update()
        {
            var game = player.gameManager;
            if (game.Finished || game.Paused || !player.Looking)
            {
                CanTalk = false;
                if (game.Finished) { remaining = 0; walker.Talking = false; }
                if (panel.activeSelf) panel.SetActive(false);
                return;
            }

            Transform eyes = player.eyes.transform;
            Vector3 point = transform.position + Vector3.up * 1.4f;
            Vector3 delta = point - eyes.position;
            bool visible = delta.sqrMagnitude <= talkRange * talkRange && game.grid.Visible(eyes.position, point);
            int count = lines == null ? 0 : lines.Length;
            CanTalk = visible && Vector3.Angle(eyes.forward, delta) <= lookAngle &&
                player.grab.Current == PlayerGrab.Phase.Ready && !player.grab.Target && count > 0;
            remaining = visible && last < count ? Mathf.Max(0, remaining - Time.deltaTime) : 0;
            if (CanTalk && Keyboard.current != null && talkKey != Key.None && Keyboard.current[talkKey].wasPressedThisFrame)
            {
                // A non-zero offset avoids repeating the previous line.
                last = count > 1 && last >= 0 && last < count ?
                    (last + Random.Range(1, count)) % count : Random.Range(0, count);
                remaining = lineDuration;
            }

            walker.Talking = Speaking;
            bool show = Speaking || CanTalk;
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) return;
            heading.text = speaker;
            speech.text = Speaking ? lines[last] : $"[{talkKey}]  Talk";
        }
    }
}
