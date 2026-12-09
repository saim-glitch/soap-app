using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>Receives the blade's strokes. Implemented by LevelController.</summary>
    public interface IBladeListener
    {
        bool AcceptsInput { get; }
        void OnStrokeBegin(BladePose pose);
        /// <summary>Returns 0..1: how much of the edge is biting (used for drag).</summary>
        float OnStrokeMove(BladePose from, BladePose to, float dt);
        void OnStrokeEnd(BladePose pose);
        float SurfaceY(Vector3 worldPosition, bool stroking);
        Bounds PlayBounds { get; }
        float Hardness { get; }
    }

    /// <summary>
    /// One finger control of the blade. The blade follows the finger with slight
    /// smoothing, turns so its edge stays across the direction of travel, leans
    /// into the movement, and lags more in hard soap so it feels like pushing
    /// through real material.
    /// </summary>
    public sealed class BladeController : MonoBehaviour
    {
        IBladeListener listener;
        Camera cam;
        BladeBalance tuning;

        Transform visual, tilt;
        MeshFilter meshFilter;
        MeshRenderer meshRenderer;
        TrailRenderer trail;
        Rigidbody pusherBody;
        BoxCollider pusher;
        Material bladeMaterial, trailMaterial;

        ToolDef tool;
        ToolLevelDef toolLevel;
        bool leftHanded;

        bool stroking;
        Vector3 position;
        Vector3 travel = Vector3.forward;
        float speed, bite, currentTilt, lift = 1f;
        BladePose pose;

        public bool IsStroking { get { return stroking; } }
        public Vector3 Position { get { return position; } }
        public float Speed { get { return speed; } }
        public float Width { get { return toolLevel != null ? toolLevel.width : 0.35f; } }
        /// <summary>Screen X of the finger, -1 (left) to 1 (right). Used to pan sound.</summary>
        public float Pan { get; private set; }

        public void Init(IBladeListener bladeListener, Camera camera, BladeBalance balance)
        {
            listener = bladeListener;
            cam = camera;
            tuning = balance;

            visual = new GameObject("BladeVisual").transform;
            visual.SetParent(transform, false);
            tilt = new GameObject("Tilt").transform;
            tilt.SetParent(visual, false);
            meshFilter = tilt.gameObject.AddComponent<MeshFilter>();
            meshRenderer = tilt.gameObject.AddComponent<MeshRenderer>();
            bladeMaterial = Materials.VertexColored(0.85f, 0.05f);
            meshRenderer.sharedMaterial = bladeMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.On;

            var trailGo = new GameObject("FlowTrail");
            trailGo.transform.SetParent(visual, false);
            trailGo.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            trail = trailGo.AddComponent<TrailRenderer>();
            trailMaterial = Materials.Fx(true, Materials.SoftDot);
            trail.sharedMaterial = trailMaterial;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.03f;
            trail.alignment = LineAlignment.TransformZ;
            trailGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lie flat on the soap
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            // Kinematic body that pushes loose pieces out of the way.
            var pusherGo = new GameObject("BladePusher");
            pusherGo.transform.SetParent(transform, false);
            pusherBody = pusherGo.AddComponent<Rigidbody>();
            pusherBody.isKinematic = true;
            pusherBody.interpolation = RigidbodyInterpolation.None;
            pusher = pusherGo.AddComponent<BoxCollider>();
            pusher.enabled = false;
        }

        public void SetTool(ToolDef def, int level, bool leftHand)
        {
            tool = def;
            leftHanded = leftHand;
            int i = Mathf.Clamp(level, 0, def.levels.Length - 1);
            toolLevel = def.levels[i];
            if (meshFilter.sharedMesh != null) Destroy(meshFilter.sharedMesh);
            meshFilter.sharedMesh = BuildToolMesh(def, toolLevel, leftHand);

            Color trailColor = ColorUtil.Hex(def.trailColor);
            float w = toolLevel.width * Mathf.Lerp(0.5f, 1f, toolLevel.trail);
            trail.widthMultiplier = w;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor, 1f) },
                new[] { new GradientAlphaKey(Mathf.Lerp(0.35f, 0.9f, toolLevel.trail), 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            pusher.size = new Vector3(toolLevel.width, 0.14f, 0.03f);
            pusher.center = new Vector3(0f, 0.07f, 0f);
        }

        static Mesh BuildToolMesh(ToolDef def, ToolLevelDef level, bool leftHand)
        {
            var b = new MeshBuilder();
            Color32 steel = ColorUtil.Hex(def.bladeColor);
            Color32 handle = ColorUtil.Hex(def.handleColor);
            float w = level.width;
            float side = leftHand ? -1f : 1f;
            int blades = Mathf.Max(1, def.blades);
            switch (def.shape)
            {
                case "rake":
                {
                    float each = w / blades;
                    for (int i = 0; i < blades; i++)
                    {
                        float x = -w * 0.5f + each * (i + 0.5f);
                        MeshLib.AppendBox(b, new Vector3(x, 0.07f, 0f), new Vector3(each * 0.86f, 0.14f, 0.01f), steel);
                    }
                    MeshLib.AppendBox(b, new Vector3(0f, 0.155f, 0f), new Vector3(w, 0.035f, 0.03f), steel);
                    MeshLib.AppendBox(b, new Vector3(0f, 0.31f, 0f), new Vector3(0.055f, 0.28f, 0.05f), handle);
                    break;
                }
                case "scraper":
                    MeshLib.AppendBox(b, new Vector3(0f, 0.08f, 0f), new Vector3(w, 0.16f, 0.01f), steel);
                    MeshLib.AppendBox(b, new Vector3(0f, 0.19f, 0f), new Vector3(w * 0.9f, 0.06f, 0.035f), handle);
                    MeshLib.AppendBox(b, new Vector3(0f, 0.33f, 0f), new Vector3(0.07f, 0.22f, 0.05f), handle);
                    break;
                default: // knife: long edge down, handle off to the player's hand side
                    MeshLib.AppendBox(b, new Vector3(0f, 0.09f, 0f), new Vector3(w, 0.18f, 0.01f), steel);
                    MeshLib.AppendBox(b, new Vector3(side * (w * 0.5f + 0.13f), 0.12f, 0f), new Vector3(0.26f, 0.07f, 0.045f), handle);
                    break;
            }
            return b.ToMesh("Tool_" + def.id);
        }

        /// <summary>Puts the blade at rest above the near end of the soap.</summary>
        public void ResetTo(Vector3 worldPosition)
        {
            stroking = false;
            position = worldPosition;
            travel = Vector3.forward;
            speed = 0f; bite = 0f; lift = 1f;
            trail.Clear();
            trail.emitting = false;
            pusher.enabled = false;
            ApplyVisual(0f);
        }

        public void SetFlowTrail(bool on) { trail.emitting = on && stroking; }

        public void SetVisible(bool on) { visual.gameObject.SetActive(on); }

        static bool PointerDown(out Vector2 screen, out bool began, out int fingerId)
        {
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                screen = t.position;
                fingerId = t.fingerId;
                began = t.phase == TouchPhase.Began;
                return t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
            }
            screen = Input.mousePosition;
            fingerId = -1;
            began = Input.GetMouseButtonDown(0);
            return Input.GetMouseButton(0);
        }

        static bool OverUi(int fingerId)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            return fingerId >= 0 ? es.IsPointerOverGameObject(fingerId) : es.IsPointerOverGameObject();
        }

        bool ScreenToSurface(Vector2 screen, bool isStroking, out Vector3 world)
        {
            // Aim slightly above the finger so the blade is not hidden under it.
            screen.y += Screen.height * tuning.fingerOffset;
            Ray ray = cam.ScreenPointToRay(screen);
            float y = listener.SurfaceY(position, isStroking);
            world = position;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = (y - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            world = ray.origin + ray.direction * t;
            Bounds bounds = listener.PlayBounds;
            const float margin = 0.45f;
            world.x = Mathf.Clamp(world.x, bounds.min.x - margin, bounds.max.x + margin);
            world.z = Mathf.Clamp(world.z, bounds.min.z - margin, bounds.max.z + margin);
            world.y = y;
            return true;
        }

        BladePose MakePose()
        {
            Vector3 edge = Vector3.Cross(Vector3.up, travel).normalized;
            return new BladePose
            {
                position = position, travel = travel, edge = edge,
                width = toolLevel.width, blades = Mathf.Max(1, tool.blades), speed = speed
            };
        }

        void Update()
        {
            if (listener == null || tool == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);

            Vector2 screen; bool began; int finger;
            bool down = PointerDown(out screen, out began, out finger);
            Pan = Mathf.Clamp((screen.x / Mathf.Max(1, Screen.width)) * 2f - 1f, -1f, 1f);

            if (!stroking)
            {
                if (down && began && listener.AcceptsInput && !OverUi(finger))
                {
                    Vector3 target;
                    if (ScreenToSurface(screen, true, out target))
                    {
                        stroking = true;
                        position = target;
                        speed = 0f; bite = 0f;
                        pose = MakePose();
                        // Jump the pusher to the finger first, so it does not sweep across
                        // the table from where the last stroke ended.
                        pusherBody.position = position;
                        pusherBody.rotation = Quaternion.LookRotation(travel, Vector3.up);
                        pusher.enabled = true;
                        trail.Clear();
                        listener.OnStrokeBegin(pose);
                    }
                }
            }
            else if (!down || !listener.AcceptsInput)
            {
                stroking = false;
                pusher.enabled = false;
                trail.emitting = false;
                listener.OnStrokeEnd(MakePose());
                speed = 0f; bite = 0f;
            }
            else
            {
                Vector3 target;
                if (ScreenToSurface(screen, true, out target))
                {
                    // Hard soap and a dull blade make the blade lag behind the finger.
                    float sharp = Mathf.Clamp01(toolLevel.sharpness);
                    float drag = listener.Hardness * tuning.dragByHardness * (1f - sharp) * bite;
                    float follow = tuning.followRate / (1f + drag);
                    Vector3 next = Vector3.Lerp(position, target, 1f - Mathf.Exp(-follow * dt));
                    Vector3 delta = next - position;
                    delta.y = 0f;
                    float instantSpeed = delta.magnitude / dt;
                    speed = Mathf.Lerp(speed, instantSpeed, 1f - Mathf.Exp(-18f * dt));
                    if (instantSpeed > 0.12f)
                    {
                        Vector3 dir = delta.normalized;
                        // A sharp reversal (scrubbing back and forth) flips the blade at once;
                        // turning through 180 degrees would sweep its edge over a whole disc.
                        if (Vector3.Dot(dir, travel) < -0.5f) travel = dir;
                        travel = Vector3.Slerp(travel, dir, 1f - Mathf.Exp(-tuning.turnRate * dt)).normalized;
                        travel.y = 0f;
                        if (travel.sqrMagnitude < 1e-6f) travel = dir;
                        travel.Normalize();
                    }
                    BladePose from = pose;
                    position = next;
                    pose = MakePose();
                    float newBite = listener.OnStrokeMove(from, pose, dt);
                    bite = Mathf.Lerp(bite, newBite, 1f - Mathf.Exp(-14f * dt));
                    position.y = listener.SurfaceY(position, true);
                }
            }

            lift = Mathf.Lerp(lift, stroking ? 0f : 1f, 1f - Mathf.Exp(-12f * dt));
            ApplyVisual(dt);
        }

        void ApplyVisual(float dt)
        {
            float targetTilt = tuning.restTiltDegrees + tuning.travelTiltDegrees * Mathf.Clamp01(speed / Mathf.Max(0.1f, tuning.speedForFullScrape));
            currentTilt = dt > 0f ? Mathf.Lerp(currentTilt, targetTilt, 1f - Mathf.Exp(-10f * dt)) : targetTilt;
            visual.SetPositionAndRotation(position + Vector3.up * (lift * 0.06f), Quaternion.LookRotation(travel, Vector3.up));
            // Lean the top of the blade back, away from the direction of travel.
            tilt.localRotation = Quaternion.Euler(-currentTilt, 0f, 0f);
        }

        void FixedUpdate()
        {
            if (pusherBody == null) return;
            pusherBody.MovePosition(position);
            pusherBody.MoveRotation(Quaternion.LookRotation(travel, Vector3.up));
        }

        void OnDestroy()
        {
            if (meshFilter != null && meshFilter.sharedMesh != null) Destroy(meshFilter.sharedMesh);
            if (bladeMaterial != null) Destroy(bladeMaterial);
            if (trailMaterial != null) Destroy(trailMaterial);
        }
    }
}
