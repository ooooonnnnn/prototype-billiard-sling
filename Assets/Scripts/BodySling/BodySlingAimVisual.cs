using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Aim visuals of the body sling, shown only while dragging: a dashed line from the drag start to the
    /// player, a ghost outline at the drag start and a line in the launch direction. All grow with power.
    /// </summary>
    public class BodySlingAimVisual : MonoBehaviour
    {
        private const int GhostPoints = 48;
        private const float LinearBlendExponent = 1.5f;

        [SerializeField] private BodySlingPlayer player;

        [Header("Dashed pull line")]
        [Tooltip("One dash; copies of it are made as needed.")]
        [SerializeField] private LineRenderer dash;
        [SerializeField] private Color pullColor = new Color(123f / 255f, 238f / 255f, 233f / 255f, 1f);
        [Tooltip("Opacity at zero (x) and full (y) power (as perceived, in gamma space).")]
        [SerializeField] private Vector2 pullAlpha = new Vector2(0.4f, 0.9f);
        [Tooltip("Width at zero (x) and full (y) power.")]
        [SerializeField] private Vector2 pullWidth = new Vector2(0.0714f, 0.1786f);
        [SerializeField, Min(0.01f)] private float dashLength = 0.2143f;
        [SerializeField, Min(0f)] private float dashGap = 0.1786f;

        [Header("Ghost at the drag start")]
        [SerializeField] private LineRenderer ghost;
        [SerializeField] private Color ghostColor = new Color(166f / 255f, 1f, 241f / 255f, 1f);
        [Tooltip("Opacity at zero (x) and full (y) power (as perceived, in gamma space).")]
        [SerializeField] private Vector2 ghostAlpha = new Vector2(0.28f, 0.63f);
        [SerializeField, Min(0f)] private float ghostWidth = 0.0714f;

        [Header("Launch direction line")]
        [SerializeField] private LineRenderer launchLine;
        [SerializeField] private Color launchColor = new Color(180f / 255f, 1f, 240f / 255f, 1f);
        [Tooltip("Opacity at zero (x) and full (y) power (as perceived, in gamma space).")]
        [SerializeField] private Vector2 launchAlpha = new Vector2(0.4f, 0.95f);
        [SerializeField, Min(0f)] private float launchWidth = 0.1071f;
        [Tooltip("Hidden at or below this power.")]
        [SerializeField, Range(0f, 1f)] private float launchMinPower = 0.06f;
        [Tooltip("Where the line starts, from the player's centre.")]
        [SerializeField, Min(0f)] private float launchStart = 0.7857f;
        [Tooltip("Where the line ends at zero (x) and full (y) power, from the player's centre.")]
        [SerializeField] private Vector2 launchEnd = new Vector2(1.7143f, 3.5714f);

        private readonly List<LineRenderer> dashes = new List<LineRenderer>();

        private void Awake()
        {
            dashes.Add(dash);
            Hide();
        }

        private void OnDisable() => Hide();

        private void LateUpdate()
        {
            if (!player.IsDragging)
            {
                Hide();
                return;
            }

            float power = player.Power;
            DrawDashes(player.Anchor, player.Position, power);
            DrawGhost(player.Anchor, player.Radius, power);

            launchLine.enabled = power > launchMinPower;
            if (launchLine.enabled)
            {
                Vector2 direction = player.LaunchDirection;
                SetLine(launchLine, player.Position + direction * launchStart,
                    player.Position + direction * Mathf.Lerp(launchEnd.x, launchEnd.y, power));
                SetStyle(launchLine, launchColor, Mathf.Lerp(launchAlpha.x, launchAlpha.y, power), launchWidth);
            }
        }

        private void Hide()
        {
            foreach (LineRenderer line in dashes)
            {
                if (line != null)
                    line.enabled = false;
            }
            if (ghost != null)
                ghost.enabled = false;
            if (launchLine != null)
                launchLine.enabled = false;
        }

        private void DrawDashes(Vector2 from, Vector2 to, float power)
        {
            float length = Vector2.Distance(from, to);
            Vector2 direction = (to - from).normalized;
            int count = Mathf.CeilToInt(length / (dashLength + dashGap));
            while (dashes.Count < count)
                dashes.Add(Instantiate(dash, dash.transform.parent));

            float alpha = Mathf.Lerp(pullAlpha.x, pullAlpha.y, power);
            float width = Mathf.Lerp(pullWidth.x, pullWidth.y, power);
            for (int i = 0; i < dashes.Count; i++)
            {
                LineRenderer line = dashes[i];
                line.enabled = i < count;
                if (!line.enabled)
                    continue;
                float start = i * (dashLength + dashGap);
                SetLine(line, from + direction * start, from + direction * Mathf.Min(start + dashLength, length));
                SetStyle(line, pullColor, alpha, width);
            }
        }

        private void DrawGhost(Vector2 centre, float radius, float power)
        {
            ghost.enabled = true;
            ghost.loop = true;
            ghost.positionCount = GhostPoints;
            for (int i = 0; i < GhostPoints; i++)
            {
                float angle = i * 2f * Mathf.PI / GhostPoints;
                ghost.SetPosition(i, centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
            SetStyle(ghost, ghostColor, Mathf.Lerp(ghostAlpha.x, ghostAlpha.y, power), ghostWidth);
        }

        private static void SetLine(LineRenderer line, Vector2 from, Vector2 to)
        {
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        /// <summary>
        /// The alphas are meant for blending in gamma space, like the reference; this project blends in
        /// linear space, where they would look more opaque. Same correction as <see cref="ComboCounter"/>,
        /// with the exponent that fits these colours and higher alphas on the arena's background.
        /// </summary>
        private static void SetStyle(LineRenderer line, Color color, float alpha, float width)
        {
            color.a = Mathf.Pow(alpha, LinearBlendExponent);
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
        }
    }
}
