using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Bonkipelago.UI
{
    internal sealed class UnlockPreviewCamera : IDisposable
    {
        private const int Layer = 31;
        private readonly GameObject _root = new("Bonkipelago Unlock Preview");
        private readonly Camera _camera;
        private readonly GameObject _inactive = new("Idle Poses");
        private readonly Dictionary<int, Mesh> _poses = new();
        private readonly MaterialPropertyBlock _properties = new();
        private readonly MeshFilter _filter;
        private readonly MeshRenderer _renderer;

        internal UnlockPreviewCamera()
        {
            _root.hideFlags = HideFlags.HideAndDontSave;
            _inactive.SetActive(false);
            _inactive.transform.SetParent(_root.transform, false);
            _root.transform.position = new Vector3(0, -10000, 0);
            _camera = _root.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.cullingMask = 1 << Layer;
            _camera.orthographic = true;
            _camera.aspect = 1;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 30;
            _camera.allowHDR = false;
            _camera.useOcclusionCulling = false;

            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(_root.transform, false);
            light.transform.localRotation = Quaternion.Euler(25, 30, 0);
            light.type = LightType.Directional;
            light.cullingMask = _camera.cullingMask;

            var model = new GameObject("Model");
            model.layer = Layer;
            model.transform.SetParent(_root.transform, false);
            _filter = model.AddComponent<MeshFilter>();
            _renderer = model.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        internal Mesh IdleMesh(GameObject prefab)
        {
            var id = prefab.GetInstanceID();
            if (_poses.TryGetValue(id, out var cached)) return cached;
            var clips = prefab.GetComponent<Animator>()?.runtimeAnimatorController?.animationClips;
            var idle = clips?.FirstOrDefault(c => c != null && c.name.Contains("Idle"));
            if (idle == null) return null;

            var copy = Object.Instantiate(prefab, _inactive.transform, false);
            var skins = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skins.Length == 0) return null;
            idle.SampleAnimation(copy, 0);
            var mesh = new Mesh { name = prefab.name };
            try
            {
                skins[0].BakeMesh(mesh);
                mesh.RecalculateBounds();
            }
            catch
            {
                Object.Destroy(mesh);
                throw;
            }
            _poses.Add(id, mesh);
            return mesh;
        }

        internal RenderTexture Render(Mesh mesh, Material[] materials, Color? tint = null, Texture albedo = null, Bounds? bounds = null)
        {
            _properties.Clear();
            if (tint.HasValue) _properties.SetColor("_AlbedoColor", tint.Value);
            if (albedo != null) _properties.SetTexture("_AlbedoMap", albedo);
            SetModel(mesh, materials, bounds ?? mesh.bounds, ModelRotation(-14, 158));
            var extents = _renderer.bounds.extents;
            _camera.orthographicSize = Mathf.Max(extents.x, extents.y) * 1.06f;
            return Capture(mesh.name);
        }

        internal RenderTexture RenderEnemy(Mesh mesh, Material[] materials, float yaw, float zoom = 1, float lift = 0)
        {
            _properties.Clear();
            SetModel(mesh, materials, mesh.bounds, ModelRotation(-5, yaw));
            var extents = mesh.bounds.extents;
            _camera.orthographicSize = Mathf.Max(extents.x, extents.z) * 1.04f / zoom;
            _filter.transform.localPosition += Vector3.up * (mesh.bounds.size.z * lift);
            return Capture(mesh.name);
        }

        private void SetModel(Mesh mesh, Material[] materials, Bounds bounds, Quaternion rotation)
        {
            _root.SetActive(true);
            _filter.sharedMesh = mesh;
            _renderer.sharedMaterials = materials;
            _renderer.localBounds = bounds;
            _renderer.SetPropertyBlock(_properties);
            _filter.transform.localRotation = rotation;
            _filter.transform.localPosition = Vector3.forward * 15 - rotation * bounds.center;
        }

        private static Quaternion ModelRotation(float pitch, float yaw) =>
            Quaternion.Euler(pitch, 0, 0) * Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-90, 0, 0);

        internal RenderTexture RenderGroup((Mesh Mesh, Material[] Materials)[] poses)
        {
            _root.SetActive(true);
            _renderer.enabled = false;
            var group = new GameObject("Enemy group");
            group.transform.SetParent(_root.transform, false);
            group.transform.localPosition = Vector3.forward * 15;

            void Place(int index, float x, float y, float z, float yaw)
            {
                var (mesh, materials) = poses[index];
                var model = new GameObject(mesh.name) { layer = Layer };
                model.transform.SetParent(group.transform, false);
                var rotation = ModelRotation(-10, yaw);
                var size = mesh.bounds.size;
                var scale = 4f / Mathf.Max(size.x, size.z);
                model.transform.localScale = Vector3.one * scale;
                model.transform.localRotation = rotation;
                model.transform.localPosition = new Vector3(x, y, z) * 4 - rotation * (mesh.bounds.center * scale);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = model.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            try
            {
                if (poses.Length == 2)
                {
                    Place(0, -0.28f, 0.06f, 0.28f, 155);
                    Place(1, 0.28f, -0.06f, -0.28f, 205);
                }
                else
                {
                    Place(1, -0.39f, 0.18f, 0.28f, 155);
                    Place(2, 0.39f, 0.18f, 0.28f, 205);
                    Place(0, 0, -0.18f, -0.28f, 175);
                }
                var extents = Vector3.zero;
                foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>())
                {
                    var bounds = renderer.bounds;
                    var offset = bounds.center - group.transform.position;
                    extents.x = Mathf.Max(extents.x, Mathf.Abs(offset.x) + bounds.extents.x);
                    extents.y = Mathf.Max(extents.y, Mathf.Abs(offset.y) + bounds.extents.y);
                }
                _camera.orthographicSize = Mathf.Max(extents.x, extents.y) * 1.02f;
                return Capture("Enemy group");
            }
            finally
            {
                group.SetActive(false);
                Object.Destroy(group);
                _renderer.enabled = true;
            }
        }

        private RenderTexture Capture(string name)
        {
            var texture = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGB32);
            texture.name = "Bonkipelago " + name;
            texture.wrapMode = TextureWrapMode.Clamp;
            var previous = RenderTexture.active;
            try
            {
                _camera.targetTexture = texture;
                _camera.Render();
                return texture;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
            finally
            {
                _root.SetActive(false);
                _camera.targetTexture = null;
                RenderTexture.active = previous;
            }
        }

        public void Dispose()
        {
            _root.SetActive(false);
            Object.Destroy(_root);
            foreach (var mesh in _poses.Values)
                Object.Destroy(mesh);
        }
    }
}
