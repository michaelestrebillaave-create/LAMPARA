using UnityEngine;

namespace Lampara.Lobby
{
    /// <summary>
    /// Ambient life for the Lobby's night harbour, added beside [MAP_ENTRANCE_HarborDesk] (that map is rebuilt
    /// by EHBuild, so nothing here lives inside it):
    /// - a lighthouse beam that sweeps across the sky, with a halo that flares when it faces the viewer;
    /// - warm dust and embers drifting up in front of the desk;
    /// - a very slight camera sway, so the scene breathes;
    /// - a deeper oil-lamp flicker on the map's window and lantern glows.
    ///
    /// Everything is built at runtime from the map's own additive glow material (no real-time lights), in two
    /// small dynamic meshes.
    /// </summary>
    public class LobbyAtmosphere : MonoBehaviour
    {
        [Tooltip("The map's additive vertex-colour material (EH_Glow).")]
        public Material glowMaterial;
        [Tooltip("Found by name under the harbour map when empty.")]
        public Renderer lighthouse;
        public Camera viewCamera;

        [Header("Lighthouse")]
        public float beamSecondsPerTurn = 11f;
        public float beamLength = 150f;
        public float beamWidth = 36f;
        public Color beamColor = new Color(0.72f, 0.64f, 0.44f);

        [Header("Dust and embers")]
        [Range(0, 60)] public int moteCount = 28;
        public Color moteColor = new Color(1f, 0.74f, 0.42f);

        [Header("Camera sway (degrees)")]
        public float swayPitch = 0.22f;
        public float swayYaw = 0.35f;

        [Header("Lamp flicker")]
        [Range(0f, 0.6f)] public float glowFlickerDepth = 0.3f;

        private Mesh beamMesh, haloMesh, moteMesh;
        private MaterialPropertyBlock haloBlock;
        private MeshRenderer haloRenderer;
        private Vector3 lamp;
        private Quaternion cameraBase;
        private float time;
        private bool started;

        private struct Mote { public Vector3 local; public float speed, size, phase, sway; }
        private Mote[] motes;
        private Vector3[] moteVerts;
        private Color[] moteColors;
        private const int MOTE_SEGMENTS = 6;

        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        private void Start()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (glowMaterial == null || viewCamera == null) { enabled = false; return; }
            cameraBase = viewCamera.transform.localRotation;
            started = true;

            if (lighthouse == null)
            {
                var found = GameObject.Find("Lighthouse");
                if (found != null) lighthouse = found.GetComponent<Renderer>();
            }
            if (lighthouse != null)
            {
                var b = lighthouse.bounds;
                lamp = new Vector3(b.center.x, b.max.y - b.size.y * 0.1f, b.center.z);
                beamMesh = NewMeshObject("LighthouseBeam", out _);
                haloMesh = NewMeshObject("LighthouseHalo", out haloRenderer);
                haloBlock = new MaterialPropertyBlock();
            }

            if (moteCount > 0)
            {
                moteMesh = NewMeshObject("Dust", out _);
                motes = new Mote[moteCount];
                for (int i = 0; i < moteCount; i++) motes[i] = NewMote(randomHeight: true);
                int vertsPer = MOTE_SEGMENTS + 1;
                moteVerts = new Vector3[moteCount * vertsPer];
                moteColors = new Color[moteVerts.Length];
                var tris = new int[moteCount * MOTE_SEGMENTS * 3];
                for (int m = 0, ti = 0; m < moteCount; m++)
                {
                    int c = m * vertsPer;
                    for (int s = 0; s < MOTE_SEGMENTS; s++)
                    {
                        tris[ti++] = c;
                        tris[ti++] = c + 1 + s;
                        tris[ti++] = c + 1 + (s + 1) % MOTE_SEGMENTS;
                    }
                }
                moteMesh.vertices = moteVerts;
                moteMesh.colors = moteColors;
                moteMesh.triangles = tris;
            }

            foreach (var flicker in FindObjectsByType<LamparaEH.EHGlowFlicker>(FindObjectsSortMode.None))
                flicker.flickerDepth = Mathf.Max(flicker.flickerDepth, glowFlickerDepth);
        }

        private Mesh NewMeshObject(string name, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        private Mote NewMote(bool randomHeight)
        {
            return new Mote
            {
                local = new Vector3(Random.Range(-1f, 1f), randomHeight ? Random.Range(-1f, 1f) : -1.1f, Random.Range(3.5f, 10f)),
                speed = Random.Range(0.035f, 0.1f),
                size = Random.Range(0.010f, 0.026f),
                phase = Random.Range(0f, 100f),
                sway = Random.Range(0.01f, 0.04f)
            };
        }

        private void LateUpdate()
        {
            time += Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            var cam = viewCamera.transform;

            // camera sway: two slow, detuned sines
            cam.localRotation = cameraBase * Quaternion.Euler(
                Mathf.Sin(time * Mathf.PI * 2f / 9.5f) * swayPitch,
                Mathf.Sin(time * Mathf.PI * 2f / 13.7f + 1.3f) * swayYaw, 0f);

            if (beamMesh != null) UpdateBeam(cam.position);
            if (moteMesh != null) UpdateMotes(cam);
        }

        private void UpdateBeam(Vector3 camPos)
        {
            float angle = time / beamSecondsPerTurn * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Sin(angle), -0.03f, Mathf.Cos(angle)).normalized;
            var toCam = (camPos - lamp).normalized;
            // an axial billboard: the beam is a flat fan turned to face the camera around its own axis
            var side = Vector3.Cross(dir, toCam);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            var far = lamp + dir * beamLength;
            float facing = Mathf.Max(0f, Vector3.Dot(dir, toCam));
            float fade = 1f - 0.75f * facing * facing * facing;   // pointing straight at the viewer it reads as the halo

            var verts = new[]
            {
                lamp,
                lamp - side * 1.4f,
                lamp + side * 1.4f,
                far - side * beamWidth * 0.5f,
                far,
                far + side * beamWidth * 0.5f,
                lamp + dir * beamLength * 0.45f,
            };
            var core = beamColor * fade;
            // a soft cone: brightest along its axis, still lit toward its edges, fading with distance
            var mid = beamColor * (0.55f * fade);
            var near = beamColor * (0.3f * fade);
            var farEdge = beamColor * (0.06f * fade);
            var cols = new[] { core, near, near, farEdge, beamColor * (0.18f * fade), farEdge, mid };
            beamMesh.vertices = verts;
            beamMesh.colors = cols;
            if (beamMesh.triangles.Length == 0)
                beamMesh.triangles = new[] { 0, 1, 6, 0, 6, 2, 1, 3, 6, 6, 3, 4, 6, 4, 5, 6, 5, 2 };
            beamMesh.RecalculateBounds();   // the beam turns: stale bounds would get it culled off-screen

            // halo at the lamp, flaring as the beam swings toward the viewer
            const int SEG = 10;
            var camRight = Vector3.Cross(toCam, Vector3.up).normalized;
            var camUp = Vector3.Cross(camRight, toCam).normalized;
            float radius = 2.6f + 3.5f * Mathf.Pow(facing, 4f);
            var hv = new Vector3[SEG + 1];
            var hc = new Color[SEG + 1];
            hv[0] = lamp;
            hc[0] = new Color(1f, 0.88f, 0.62f);
            for (int i = 0; i < SEG; i++)
            {
                float a = i / (float)SEG * Mathf.PI * 2f;
                hv[i + 1] = lamp + (camRight * Mathf.Cos(a) + camUp * Mathf.Sin(a)) * radius;
                hc[i + 1] = Color.black;
            }
            haloMesh.vertices = hv;
            haloMesh.colors = hc;
            haloMesh.RecalculateBounds();
            if (haloMesh.triangles.Length == 0)
            {
                var ht = new int[SEG * 3];
                for (int i = 0; i < SEG; i++) { ht[i * 3] = 0; ht[i * 3 + 1] = 1 + i; ht[i * 3 + 2] = 1 + (i + 1) % SEG; }
                haloMesh.triangles = ht;
            }
            haloRenderer.GetPropertyBlock(haloBlock);
            haloBlock.SetFloat(IntensityId, 0.35f + 1.1f * Mathf.Pow(facing, 6f));
            haloRenderer.SetPropertyBlock(haloBlock);
        }

        private void UpdateMotes(Transform cam)
        {
            var c = viewCamera;
            float halfV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfH = halfV * c.aspect;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 15f);
            int vertsPer = MOTE_SEGMENTS + 1;

            for (int m = 0; m < motes.Length; m++)
            {
                var mote = motes[m];
                mote.local.y += mote.speed * dt;
                if (mote.local.y > 1.1f) mote = NewMote(randomHeight: false);
                motes[m] = mote;

                float depth = mote.local.z;
                float x = (mote.local.x + Mathf.Sin(time * 0.7f + mote.phase) * mote.sway) * halfH * depth;
                float y = mote.local.y * halfV * depth;
                var center = cam.position + cam.forward * depth + cam.right * x + cam.up * y;
                float radius = mote.size * depth;
                float twinkle = 0.55f + 0.45f * Mathf.Sin(time * 1.9f + mote.phase * 3f);
                float edgeFade = Mathf.Clamp01((1.1f - Mathf.Abs(mote.local.y)) * 4f);
                var col = moteColor * (0.5f * twinkle * edgeFade);

                int b = m * vertsPer;
                moteVerts[b] = center;
                moteColors[b] = col;
                for (int s = 0; s < MOTE_SEGMENTS; s++)
                {
                    float a = s / (float)MOTE_SEGMENTS * Mathf.PI * 2f;
                    moteVerts[b + 1 + s] = center + (cam.right * Mathf.Cos(a) + cam.up * Mathf.Sin(a)) * radius;
                    moteColors[b + 1 + s] = Color.black;
                }
            }
            moteMesh.vertices = moteVerts;
            moteMesh.colors = moteColors;
            moteMesh.RecalculateBounds();
        }

        private void OnDisable()
        {
            if (started && viewCamera != null) viewCamera.transform.localRotation = cameraBase;
        }
    }
}
