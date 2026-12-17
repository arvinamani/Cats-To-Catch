using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LostCatsPrototype
{
    [DefaultExecutionOrder(100)]
    public sealed class CatHud : MonoBehaviour
    {
        public GameManager gameManager;
        public FirstPersonPlayer player;
        public Text counters, prompt, diagnostics;
        public GameObject debugPanel;
        [Header("Grab feedback")]
        public Text reticle;
        public Color readyColor = new Color(.38f,1,.64f);
        public Color missColor = new Color(1,.56f,.34f);
        [Min(.25f)] public float messageDuration = 2;
        string lastMessage;
        float messageUntil;
        Color idleColor;

        void Awake() => idleColor = reticle.color;
        readonly StringBuilder lines = new StringBuilder();
        int lastTime = -1, lastFood = -1, lastCaptured = -1, lastTotal = -1;
        float refresh;

        void LateUpdate()
        {
            var game = gameManager;
            int seconds = Mathf.CeilToInt(game.Remaining);
            if (seconds != lastTime || lastFood != game.FoodLeft || lastCaptured != game.Captured || lastTotal != game.cats.Length)
            {
                lastTime = seconds;
                lastFood = game.FoodLeft;
                lastCaptured = game.Captured;
                lastTotal = game.cats.Length;
                string clock = game.duration > 0 ? $"{seconds/60:00}:{seconds%60:00}" : "Untimed";
                counters.text = $"Cats   {lastCaptured} / {game.cats.Length}      Food   {lastFood}      {clock}";
            }

            var grab = player.grab;
            if (lastMessage != game.Message)
            {
                lastMessage = game.Message;
                messageUntil = Time.time + messageDuration;
            }
            bool ready = grab.Target && player.Looking && !game.Finished;
            reticle.color = grab.Missed ? missColor : ready ? readyColor : idleColor;
            reticle.text = grab.Missed ? "×" : ready ? "[+]" : "+";
            if (game.Finished) prompt.text = game.Message;
            else if (!player.Looking) prompt.text = "Paused    •    Click or press Esc to resume";
            else if (grab.Missed) prompt.text = "Missed";
            else if (ready) prompt.text = "Left click   Catch " + grab.Target.catName;
            else prompt.text = Time.time < messageUntil ? game.Message : "";
            if (prompt.gameObject.activeSelf != (prompt.text.Length > 0))
                prompt.gameObject.SetActive(prompt.text.Length > 0);

            if (debugPanel.activeSelf != CatSession.DebugVisible) debugPanel.SetActive(CatSession.DebugVisible);
            if (!CatSession.DebugVisible || Time.time < refresh) return;
            refresh = Time.time + .15f;
            lines.Clear();
            foreach (var cat in game.cats)
            {
                if (!cat) continue;
                lines.Append(cat.catName).Append("    ").Append(cat.CurrentState);
                if (cat.Shelter) lines.Append("    ").Append(cat.Shelter.name);
                else if (cat.CurrentState == CatController.State.Patrol) lines.Append("    ").Append(cat.Decision);
                if (cat.SecondsLeft > 0) lines.Append("    ").Append(Mathf.CeilToInt(cat.SecondsLeft)).Append("s");
                if (cat.isActiveAndEnabled && cat.SeesPlayer) lines.Append("    In sight");
                lines.AppendLine();
            }
            diagnostics.text = lines.ToString();
        }
    }
}
