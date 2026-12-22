using System.Collections.Generic;
using LittleWitch.Game.Combat;
using UnityEngine;

namespace SpellPractice
{
    public sealed class SpellPracticeArena : MonoBehaviour, IMeleeTarget, ISlamSurface
    {
        public const float WaterLeft = 2f;
        public const float WaterRight = 10f;
        public const float WaterSurface = 0.54f;
        public const float JumpShaftX = -20.3f;
        public const float JumpWallTop = 3.85f;
        public const float JumpWallHalfGap = 1.27f;
        public const float JumpWallWidth = 2.5f;
        public const float CrackedFloorX = -6.15f;
        public const float CrackedFloorWidth = 2.5f;
        private const float ArenaLeft = -29f;
        private const float ArenaRight = 17f;

        private const float IceMeltTime = 4.5f;
        private const float GhostSpeed = 13f;
        private const float StraightRange = 12f;
        private const float ReturningRange = 5.5f;
        private const int TargetMaxHealth = 5;
        private const float SlamImpactRadius = 1.15f;
        private const float PulseSpeed = 8f;
        private const float PulseInterval = 2.5f;
        private const float PulseWarning = 0.57f;
        private const float PulseLaneLeft = -4.55f;
        private const float PulseRadius = 0.15f;
        private const float GhostRadius = 0.15f;

        public static readonly Color GhostColor = new(0.37f, 0.74f, 1f);
        public static readonly Color HazardColor = new(1f, 0.38f, 0.28f);
        private static readonly Color TargetColor = new(0.90f, 0.61f, 0.33f);
        private static readonly Color IceColor = new(0.7f, 0.95f, 1f);

        [SerializeField] private SpellPracticePlayer player;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private BoxCollider2D target;
        [SerializeField] private Renderer emitter;
        [SerializeField] private GameObject[] iceTiles;
        [SerializeField] private BoxCollider2D crackedFloor;

        private readonly List<Ghostfire> ghosts = new();
        private MaterialPropertyBlock tint;
        private Renderer targetMesh;
        private GameObject pulse;
        private Vector2 nextPulseOrigin;
        private float[] iceExpiresAt;
        private Vector3 cameraVelocity;
        private float normalCameraSize;
        private float cameraSizeVelocity;
        private float nextPulseAt;
        private float targetReturnsAt;
        private float targetFlashUntil;
        private int targetHealth = TargetMaxHealth;
        private string feedback;
        private float feedbackUntil;
        private GUIStyle titleStyle;
        private GUIStyle textStyle;
        private GUIStyle signStyle;

        private sealed class Ghostfire
        {
            public GameObject Visual;
            public Vector2 Origin;
            public int Direction;
            public bool Returns;
            public bool InReturn;
            public bool HitTarget;
            public float ExpiresAt;
        }

        public void Configure(
            SpellPracticePlayer practicePlayer,
            Camera camera,
            BoxCollider2D practiceTarget,
            Renderer pulseEmitter,
            GameObject[] ice,
            BoxCollider2D floorToBreak)
        {
            player = practicePlayer;
            sceneCamera = camera;
            target = practiceTarget;
            emitter = pulseEmitter;
            iceTiles = ice;
            crackedFloor = floorToBreak;
        }

        private void Awake()
        {
            tint = new MaterialPropertyBlock();
            targetMesh = target.GetComponent<Renderer>();
            iceExpiresAt = new float[iceTiles.Length];
            nextPulseOrigin = emitter.transform.position;
            normalCameraSize = sceneCamera.orthographicSize;
            ShowFeedback("← Wall jumps    ·    Target and staff slam →");
        }

        private void Start() => player.BindMelee(new IMeleeTarget[] { this });

        private void FixedUpdate()
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                if (StepGhost(ghosts[i]))
                    continue;

                Destroy(ghosts[i].Visual);
                ghosts.RemoveAt(i);
            }

            for (int i = 0; i < iceTiles.Length; i++)
            {
                if (iceTiles[i].activeSelf && Time.time >= iceExpiresAt[i])
                    iceTiles[i].SetActive(false);
            }

            StepPulse();
        }

        private void LateUpdate()
        {
            if (!target.gameObject.activeSelf && Time.time >= targetReturnsAt)
            {
                targetHealth = TargetMaxHealth;
                target.gameObject.SetActive(true);
            }

            if (target.gameObject.activeSelf)
                SetColor(targetMesh, Time.time < targetFlashUntil ? Color.white : TargetColor);

            UpdateCamera();
        }

        private void UpdateCamera()
        {
            Vector2 position = player.Position;
            float shaftHalfWidth = JumpWallHalfGap + JumpWallWidth;
            float distanceToShaft = Mathf.Abs(position.x - JumpShaftX);
            float shaftView = Mathf.SmoothStep(1f, 0f,
                Mathf.InverseLerp(shaftHalfWidth + 0.9f, shaftHalfWidth + 4f, distanceToShaft));
            float shaftSize = Mathf.Max(normalCameraSize, (shaftHalfWidth + 0.75f) / sceneCamera.aspect);
            float cameraSize = Mathf.Lerp(normalCameraSize, shaftSize, shaftView);
            sceneCamera.orthographicSize = Mathf.SmoothDamp(sceneCamera.orthographicSize, cameraSize, ref cameraSizeVelocity, 0.14f);

            float halfView = sceneCamera.orthographicSize * sceneCamera.aspect;
            float left = ArenaLeft + halfView;
            float right = ArenaRight - halfView;
            float followX = left <= right ? Mathf.Clamp(position.x + 0.75f, left, right) : (left + right) * 0.5f;
            float followY = 1.4f + Mathf.Max(0f, position.y - 3.4f) * 0.65f;
            float cameraX = Mathf.Lerp(followX, JumpShaftX, shaftView);
            float cameraY = Mathf.Lerp(followY, 2.2f, shaftView);
            var cameraDestination = new Vector3(cameraX, cameraY, -12f);
            sceneCamera.transform.position = Vector3.SmoothDamp(
                sceneCamera.transform.position, cameraDestination, ref cameraVelocity, 0.14f);
        }

        bool IMeleeTarget.TryGetHurtbox(out int id, out Bounds area)
        {
            id = 0;
            area = default;
            if (!this || !isActiveAndEnabled || !target || !target.enabled || !target.gameObject.activeInHierarchy) return false;
            id = target.GetInstanceID();
            area = target.bounds;
            return true;
        }

        MeleeResult IMeleeTarget.Receive(in MeleeAttack attack)
        {
            DamageTarget("Melee hit");
            return new MeleeResult(1, mana: 0.5f);
        }

        public bool IsCrackedFloor(Collider2D surface) => crackedFloor != null && surface == crackedFloor;

        public bool ResolveSlam(Vector2 point, Collider2D surface)
        {
            bool brokeFloor = IsCrackedFloor(surface);
            if (brokeFloor)
                crackedFloor.gameObject.SetActive(false);

            Vector2 center = point + Vector2.up * 0.15f;
            if (target.gameObject.activeSelf &&
                (target.ClosestPoint(center) - center).sqrMagnitude <= SlamImpactRadius * SlamImpactRadius)
            {
                DamageTarget(brokeFloor ? "Slam hit and cracked floor broken" : "Slam hit");
                return true;
            }

            ShowFeedback(brokeFloor ? "Cracked floor broken" : "Staff slam impact");
            return false;
        }

        public void Cast(Vector2 origin, int direction, bool returns)
        {
            var visual = CreateOrb("Blue ghostfire", origin, GhostRadius, GhostColor);
            ghosts.Add(new Ghostfire
            {
                Visual = visual,
                Origin = origin,
                Direction = direction,
                Returns = returns,
                ExpiresAt = Time.time + 2.8f
            });
        }

        private bool StepGhost(Ghostfire ghost)
        {
            if (Time.time >= ghost.ExpiresAt)
                return false;

            Vector2 from = ghost.Visual.transform.position;
            float step = GhostSpeed * Time.fixedDeltaTime;
            float range = ghost.Returns ? ReturningRange : StraightRange;
            Vector2 destination = ghost.InReturn
                ? player.Position
                : ghost.Origin + Vector2.right * (ghost.Direction * range);
            Vector2 to = Vector2.MoveTowards(from, destination, step);
            if (!ghost.HitTarget && target.gameObject.activeSelf
                && Hits(from, to, target.bounds, GhostRadius, out float entry))
            {
                ghost.HitTarget = true;
                DamageTarget("Ghostfire hit");
                player.MarkCombat();
                if (!ghost.Returns)
                {
                    FreezeWaterAlong(from, Vector2.Lerp(from, to, entry));
                    return false;
                }
            }

            FreezeWaterAlong(from, to);
            ghost.Visual.transform.position = to;
            if (to != destination)
                return true;
            if (!ghost.Returns || ghost.InReturn)
                return false;

            ghost.InReturn = true;
            ghost.HitTarget = false;
            return true;
        }

        private void FreezeWaterAlong(Vector2 from, Vector2 to)
        {
            Vector2 surfaceMin = new(WaterLeft, WaterSurface - GhostRadius);
            Vector2 surfaceMax = new(WaterRight, WaterSurface + GhostRadius);
            if (!ClipSegment(from, to, surfaceMin, surfaceMax, out float entry, out float exit))
                return;

            float tileWidth = (WaterRight - WaterLeft) / iceTiles.Length;
            float start = Mathf.Lerp(from.x, to.x, entry);
            float end = Mathf.Lerp(from.x, to.x, exit);
            int first = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(start, end) - WaterLeft) / tileWidth), 0, iceTiles.Length - 1);
            int last = Mathf.Clamp(Mathf.FloorToInt((Mathf.Max(start, end) - WaterLeft) / tileWidth), 0, iceTiles.Length - 1);
            for (int i = first; i <= last; i++)
            {
                iceExpiresAt[i] = Time.time + IceMeltTime;
                if (!iceTiles[i].activeSelf)
                {
                    iceTiles[i].SetActive(true);
                    SetColor(iceTiles[i].GetComponent<Renderer>(), IceColor);
                }
            }
        }

        private void DamageTarget(string hit)
        {
            targetHealth--;
            targetFlashUntil = Time.time + 0.22f;
            ShowFeedback(hit + "   |   Target " + targetHealth + "/" + TargetMaxHealth);
            if (targetHealth == 0)
            {
                targetReturnsAt = Time.time + 1.4f;
                target.gameObject.SetActive(false);
            }
        }

        private void StepPulse()
        {
            if (pulse != null)
            {
                Vector2 from = pulse.transform.position;
                Vector2 to = from + Vector2.left * (PulseSpeed * Time.fixedDeltaTime);
                if (Hits(from, to, player.HitBounds, PulseRadius, out _))
                {
                    player.ReceivePracticePulse();
                    Destroy(pulse);
                    pulse = null;
                }
                else if (to.x < PulseLaneLeft)
                {
                    Destroy(pulse);
                    pulse = null;
                }
                else
                {
                    pulse.transform.position = to;
                }
            }

            float playerX = player.Position.x;
            if (playerX < PulseLaneLeft || playerX > nextPulseOrigin.x - 0.32f)
            {
                SetColor(emitter, HazardColor * 0.5f);
                nextPulseAt = Time.time + PulseWarning;
                return;
            }

            if (nextPulseAt <= 0f)
                nextPulseAt = Time.time + PulseWarning;

            bool warning = Time.time >= nextPulseAt - PulseWarning;
            SetColor(emitter, warning ? HazardColor : HazardColor * 0.5f);
            if (Time.time < nextPulseAt)
                return;

            nextPulseAt = Time.time + PulseInterval;
            if (pulse == null)
                pulse = CreateOrb("Practice pulse", nextPulseOrigin, PulseRadius, HazardColor);
        }

        private GameObject CreateOrb(string title, Vector2 position, float radius, Color color)
        {
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = title;
            orb.transform.SetParent(transform, false);
            orb.transform.position = new Vector3(position.x, position.y, -0.25f);
            orb.transform.localScale = Vector3.one * (radius * 2f);
            Destroy(orb.GetComponent<SphereCollider>());
            Renderer mesh = orb.GetComponent<Renderer>();
            mesh.sharedMaterial = emitter.sharedMaterial;
            SetColor(mesh, color);
            return orb;
        }

        public void SetColor(Renderer mesh, Color color)
        {
            tint.SetColor("_BaseColor", color);
            mesh.SetPropertyBlock(tint);
        }

        public void ShowFeedback(string message)
        {
            feedback = message;
            feedbackUntil = Time.time + 2.25f;
        }

        public void ResetPractice()
        {
            player.ResetPractice();
            targetHealth = TargetMaxHealth;
            targetFlashUntil = 0f;
            target.gameObject.SetActive(true);
            if (crackedFloor != null)
                crackedFloor.gameObject.SetActive(true);
            foreach (Ghostfire ghost in ghosts)
                Destroy(ghost.Visual);
            ghosts.Clear();

            foreach (GameObject tile in iceTiles)
                tile.SetActive(false);

            if (pulse != null)
                Destroy(pulse);
            pulse = null;
            nextPulseAt = 0f;
            ShowFeedback("Practice reset");
        }

        private static bool Hits(Vector2 from, Vector2 to, Bounds bounds, float radius, out float entry)
        {
            bounds.Expand(radius * 2f);
            return ClipSegment(from, to, bounds.min, bounds.max, out entry, out _);
        }

        private static bool ClipSegment(
            Vector2 from, Vector2 to, Vector2 min, Vector2 max, out float entry, out float exit)
        {
            entry = 0f;
            exit = 1f;
            Vector2 delta = to - from;
            return ClipAxis(from.x, delta.x, min.x, max.x, ref entry, ref exit)
                && ClipAxis(from.y, delta.y, min.y, max.y, ref entry, ref exit);
        }

        private static bool ClipAxis(float start, float change, float min, float max, ref float entry, ref float exit)
        {
            if (Mathf.Abs(change) < 0.00001f)
                return start >= min && start <= max;

            float low = (min - start) / change;
            float high = (max - start) / change;
            entry = Mathf.Max(entry, Mathf.Min(low, high));
            exit = Mathf.Min(exit, Mathf.Max(low, high));
            return entry <= exit;
        }

        private void OnGUI()
        {
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                signStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter };
            }

            GUI.Box(new Rect(12, 10, 342, 103), GUIContent.none);
            GUI.Label(new Rect(23, 15, 305, 27), "Ghostfire Practice", titleStyle);
            GUI.Label(new Rect(23, 43, 312, 20), $"HP {player.Health}/{player.MaxHealth}    Mana {player.Mana:0.0}/{player.MaxMana:0.##}", textStyle);
            GUI.Label(new Rect(23, 63, 312, 20), "Selected  " + player.SpellName, textStyle);
            if (player.Slamming)
                GUI.Label(new Rect(23, 84, 312, 20), "Staff slam", textStyle);
            else if (player.OnWall)
                GUI.Label(new Rect(23, 84, 312, 20), "Wall grip", textStyle);
            else if (Time.time <= feedbackUntil)
                GUI.Label(new Rect(23, 84, 312, 20), feedback, textStyle);

            var (move, jump, dodge, attack, guard, cycle, cast, reset, down) = player.Input.Device switch
            {
                PromptDevice.PlayStation => ("Left stick / D-pad", "Cross", "R1", "Square", "L1", "Circle", "Triangle", "Hold Options", "Down"),
                PromptDevice.Gamepad => ("Left stick / D-pad", "A", "RB", "X", "LB", "B", "Y", "Hold Menu", "Down"),
                _ => ("A / D or ← / →", "Space", "Left Shift", "J / Left click", "K / Right mouse", "Q", "E", "R", "S / ↓")
            };
            string actions = $"{move}  Move     {jump}  Jump     {dodge}  Dodge";
            string combat = $"{attack}  Swing     Hold {guard}  Shield";
            string spells = $"{cycle}  Cycle spell     {cast}  Cast     {reset}  Reset";
            string slam = $"Airborne  {down} + ({attack})  Staff slam";
            float controlsWidth = Mathf.Ceil(Mathf.Max(textStyle.CalcSize(new GUIContent(actions)).x,
                textStyle.CalcSize(new GUIContent(combat)).x, textStyle.CalcSize(new GUIContent(spells)).x,
                textStyle.CalcSize(new GUIContent(slam)).x)) + 24f;
            const float controlsHeight = 89f;
            float controlsScale = Mathf.Min(1f, (Screen.width - 24f) / controlsWidth);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(12, Screen.height - 10f - controlsHeight * controlsScale, 0),
                Quaternion.identity, new Vector3(controlsScale, controlsScale, 1f)) * previousMatrix;
            GUI.Box(new Rect(0, 0, controlsWidth, controlsHeight), GUIContent.none);
            GUI.Label(new Rect(11, 3, controlsWidth - 22f, 20), actions, textStyle);
            GUI.Label(new Rect(11, 23, controlsWidth - 22f, 20), combat, textStyle);
            GUI.Label(new Rect(11, 43, controlsWidth - 22f, 20), spells, textStyle);
            GUI.Label(new Rect(11, 63, controlsWidth - 22f, 20), slam, textStyle);
            GUI.matrix = previousMatrix;

            DrawSign(new Vector3(-8.2f, 2.6f, 0f), "Target  " + targetHealth + "/" + TargetMaxHealth);
            if (crackedFloor != null)
                DrawSign(new Vector3(CrackedFloorX, 1.85f, 0f),
                    crackedFloor.gameObject.activeSelf ? $"{down} + ({attack}) to break the floor" : $"Lower level   ·   {jump} to jump out");
            DrawSign(new Vector3(-13.7f, 2.35f, 0f), "← Blue walls · Wall jump");
            DrawSign(new Vector3(JumpShaftX, JumpWallTop + 0.93f, 0f), player.Input.Device == PromptDevice.KeyboardMouse
                ? "Left wall  D / → + Space    ·    Right wall  A / ← + Space"
                : $"Left wall  Right + {jump}    ·    Right wall  Left + {jump}");
            DrawSign(new Vector3(JumpShaftX, JumpWallTop + 0.56f, 0f), "Hold toward the next wall as you jump");
            DrawSign(new Vector3(JumpShaftX, 0.28f, 0f), "Jump toward either wall");
            DrawSign(new Vector3(-1.3f, 2.25f, 0f), "Practice pulse");
            DrawSign(new Vector3(6f, 1.65f, 0f), $"Press {cast} from the bank, then jump onto the ice");
            DrawSign(new Vector3(13f, 2.6f, 0f), "Far bank");
        }

        private void DrawSign(Vector3 position, string label)
        {
            Vector3 point = sceneCamera.WorldToScreenPoint(position);
            float width = signStyle.CalcSize(new GUIContent(label)).x + 8f;
            GUI.Label(new Rect(point.x - width * 0.5f, Screen.height - point.y - 10f, width, 20f), label, signStyle);
        }
    }
}
