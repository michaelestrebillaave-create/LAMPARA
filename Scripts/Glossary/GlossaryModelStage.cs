using System.Collections.Generic;
using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// A little studio, far from the scene, where one glossary model is lit and filmed into a RenderTexture:
    /// the book's page and the inspect window both just show that texture. Only this stage's own layer is
    /// filmed and lit, so nothing of the Lobby or a quest can wander into the shot.
    ///
    /// The model turns by itself until the player drags it.
    /// </summary>
    public class GlossaryModelStage : MonoBehaviour
    {
        public const string LayerName = "GlossaryModel";
        private static readonly Vector3 StagePosition = new Vector3(0f, -6000f, 0f);

        private static GlossaryModelStage instance;

        public static GlossaryModelStage Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("GlossaryModelStage");
                DontDestroyOnLoad(go);
                go.transform.position = StagePosition;
                instance = go.AddComponent<GlossaryModelStage>();
                instance.Build();
                return instance;
            }
        }

        public RenderTexture Texture { get; private set; }

        /// <summary>The hotspots of the model on show, empty for anything without clues.</summary>
        public IReadOnlyList<ArtifactHotspot> Hotspots => hotspots;

        public bool HasModel => model != null;

        [Tooltip("Degrees per second the model turns while nobody is dragging it.")]
        public float idleSpin = 12f;

        private Camera stageCamera;
        private Transform pivot;
        private GameObject model;
        private readonly List<ArtifactHotspot> hotspots = new List<ArtifactHotspot>();
        private int layer;
        private float radius = 1f, distance = 3f, zoom = 1f;
        private float yaw, pitch = 8f;
        private bool freeTilt;   // artifacts tilt up and down as well as spin; a character only spins (SetModel)
        private float sinceDrag;
        private Transform followHead;     // head shot of a rigged character: keeps the face framed while it idles
        private Vector3 headAnchor;

        private void Build()
        {
            layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0) layer = 0;   // the layer is added by the editor script; fall back to Default

            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(transform, false);

            var cameraGo = new GameObject("StageCamera");
            cameraGo.transform.SetParent(transform, false);
            stageCamera = cameraGo.AddComponent<Camera>();
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = new Color(0.12f, 0.09f, 0.07f, 1f);
            stageCamera.cullingMask = 1 << layer;
            stageCamera.fieldOfView = 32f;
            stageCamera.nearClipPlane = 0.02f;
            stageCamera.farClipPlane = 60f;
            stageCamera.enabled = false;         // rendered on demand, never every frame for nothing

            // key light and a softer fill, both limited to this stage
            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.96f, 0.88f);
            key.intensity = 1.5f;
            key.cullingMask = 1 << layer;
            key.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.62f, 0.78f);
            fill.intensity = 0.7f;
            fill.cullingMask = 1 << layer;
            fill.transform.rotation = Quaternion.Euler(20f, -40f, 0f);

            Texture = new RenderTexture(1024, 1024, 24) { name = "GlossaryModelRT" };
            Texture.Create();
            stageCamera.targetTexture = Texture;
        }

        /// <summary>
        /// Puts a model on the stage. A head shot frames the face and shoulders, which is what a character
        /// needs; anything else is framed whole. Returns false when the prefab is missing.
        /// With a material override every part of the model is drawn with it (Simoun's black silhouette).
        /// </summary>
        public bool SetModel(GameObject prefab, bool headShot = false, Material materialOverride = null)
        {
            Clear();
            if (prefab == null) return false;

            model = Instantiate(prefab, pivot);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            SetLayer(model.transform);
            if (materialOverride != null)
            {
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                    for (int i = 0; i < materials.Length; i++) materials[i] = materialOverride;
                    renderer.sharedMaterials = materials;
                }
            }
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(behaviour is ArtifactHotspot)) behaviour.enabled = false;   // no quest logic runs in the book
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            // A rigged character stands in its idle rather than the pose it was exported in, turned to face the reader
            model.transform.localRotation = Quaternion.Euler(0f, GlossaryModelLibrary.FacingYawFor(prefab), 0f);
            var rig = model.GetComponentInChildren<Animator>(true);
            var library = GlossaryModelLibrary.Instance;
            if (rig != null && rig.isHuman && library != null && library.idleController != null)
            {
                rig.runtimeAnimatorController = library.idleController;
                rig.applyRootMotion = false;
                rig.updateMode = AnimatorUpdateMode.UnscaledTime;      // the book can be open while the game is paused
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // filmed by a camera that is only rendered by hand
                string idle = GlossaryModelLibrary.IdleStateFor(prefab);
                if (rig.HasState(0, Animator.StringToHash(idle)))
                {
                    rig.Rebind();
                    rig.Play(idle, 0, 0f);
                    rig.Update(0f);   // frame the idle pose, not the export pose
                }
            }

            hotspots.Clear();
            hotspots.AddRange(model.GetComponentsInChildren<ArtifactHotspot>(true));

            // centre the model on the pivot and frame it
            var bounds = ModelBounds();
            Vector3 aim = bounds.center;
            if (headShot)
            {
                // Aim at the middle of the face, not at the top of the model: measuring down from the
                // crown put the frame's centre on the jaw and left the head riding high. A rigged
                // character can say exactly where its head is; anything else falls back to the bounds.
                Transform head = HeadBone();
                if (head != null)
                {
                    float crown = bounds.max.y;
                    float jaw = head.position.y;            // the head bone sits at the base of the skull
                    aim = new Vector3(head.position.x, (crown + jaw) * 0.5f, head.position.z);
                    // Tight enough that the shoulder line falls below the frame: these stand-in models
                    // are in a T-pose, and an arm reaching in from the side made the portrait look
                    // lopsided even though the face was centred.
                    radius = Mathf.Max(0.05f, (crown - jaw) * 0.85f);
                }
                else
                {
                    aim = new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * 0.07f, bounds.center.z);
                    radius = Mathf.Max(0.05f, bounds.size.y * 0.16f);
                }
            }
            else
            {
                radius = Mathf.Max(0.05f, bounds.extents.magnitude);
            }
            model.transform.localPosition = -(aim - pivot.position);
            followHead = headShot ? HeadBone() : null;
            if (followHead != null) headAnchor = pivot.InverseTransformPoint(followHead.position);
            distance = radius / Mathf.Tan(stageCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            zoom = 1f;
            // The NPC and artifact models all face +Z and the camera sits on -Z, so start turned round to see the
            // front (starting at 0 showed the back of the decree, the goggles, the crate...). A long, thin object
            // lying along Z (Tales's revolver) points straight at the camera either way, so it is shown side-on.
            yaw = 180f;
            if (!headShot)
            {
                var size = bounds.size;
                if (size.z > 1.6f * Mathf.Max(size.x, size.y)) yaw = 90f;
            }
            pitch = 8f;
            freeTilt = !headShot;   // character portraits are head shots; artifacts (book page and inspect window) are not
            sinceDrag = 99f;
            Render();
            return true;
        }

        public void Clear()
        {
            if (model != null) Destroy(model);
            model = null;
            followHead = null;
            hotspots.Clear();
        }

        /// <summary>Clears the stage if one exists, without creating it (safe from OnDestroy while the game quits). Fix_EH.</summary>
        public static void ClearIfExists()
        {
            if (instance != null) instance.Clear();
        }

        /// <summary>The head of a rigged character, or null for a prop or an unrigged model.</summary>
        private Transform HeadBone()
        {
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman) return null;
            return animator.GetBoneTransform(HumanBodyBones.Head);
        }

        private Bounds ModelBounds()
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(pivot.position, Vector3.one * 0.5f);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private void SetLayer(Transform root)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) SetLayer(child);
        }

        // ── turning and zooming ──

        public void Drag(Vector2 delta)
        {
            float speed = 0.28f * Lampara.Settings.GameSettings.SpinSensitivity;   // the Options slider applies here too
            yaw -= delta.x * speed;
            // A character only spins left and right: the view angle (pitch) stays at its framed 8 degrees, so an
            // up-or-down drag no longer tips the person over (Fix_BN). An artifact turns every way, so a clue on its
            // top or base can be reached (Fix_CE); up and down follow the finger like left and right do.
            if (freeTilt) pitch = Mathf.Clamp(pitch - delta.y * speed, -75f, 75f);
            sinceDrag = 0f;
            Render();
        }

        public void Zoom(float amount)
        {
            zoom = Mathf.Clamp(zoom * (1f - amount), 0.45f, 2.2f);
            sinceDrag = 0f;
            Render();
        }

        public void ResetView()
        {
            yaw = 0f;
            pitch = 8f;
            zoom = 1f;
            Render();
        }

        private void Update()
        {
            if (model == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            sinceDrag += dt;
            if (sinceDrag > 2.5f) yaw -= idleSpin * dt;   // a slow turntable once the player lets go
            if (followHead != null)
            {
                // the idle sways the head a little: slide the model so the face stays where it was framed
                Vector3 drift = pivot.InverseTransformPoint(followHead.position) - headAnchor;
                model.transform.localPosition -= drift * (1f - Mathf.Exp(-10f * dt));
            }
            Render();
        }

        /// <summary>Points the camera at the pivot from the current angle and takes one frame.</summary>
        public void Render()
        {
            if (model == null || stageCamera == null) return;
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var offset = Quaternion.Euler(pitch, 0f, 0f) * Vector3.back * (distance * zoom);
            stageCamera.transform.position = pivot.position + offset;
            stageCamera.transform.LookAt(pivot.position);
            stageCamera.Render();
        }

        /// <summary>Where a hotspot sits on the picture, as 0-1 across and up. z is negative when behind.</summary>
        public Vector3 ViewportPoint(Vector3 worldPoint) =>
            stageCamera != null ? stageCamera.WorldToViewportPoint(worldPoint) : Vector3.zero;

        /// <summary>True when the hotspot faces the camera rather than sitting on the far side.</summary>
        public bool FacesCamera(ArtifactHotspot hotspot)
        {
            if (hotspot == null || stageCamera == null) return false;
            Vector3 toCamera = (stageCamera.transform.position - hotspot.transform.position).normalized;
            return Vector3.Dot(hotspot.transform.forward, toCamera) > -0.1f;
        }
    }
}
