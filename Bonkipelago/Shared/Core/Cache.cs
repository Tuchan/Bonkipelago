using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bonkipelago
{
    internal static class Cache
    {
        private static readonly Dictionary<string, Component> Components = new();
        private static readonly Dictionary<string, GameObject> GameObjects = new();
        private static readonly Dictionary<(Type, bool, bool), object> ObjectQueries = new();
        private static readonly Dictionary<(Type, bool), UnityEngine.Object> SingleObjects = new();
        private static readonly Dictionary<(int, string), Transform> Children = new();
        private static readonly Dictionary<(int, string), Transform> Descendants = new();
        private static readonly Dictionary<string, Shader> Shaders = new(StringComparer.Ordinal);
        private static readonly Dictionary<(int, Type), ChildComponentQuery> ChildComponentQueries = new();
        private static readonly List<(int, Type)> StaleChildComponents = new();
        private static float _pruneChildComponentsAt;
        private const float QueryLifetime = 1f;

        private sealed class ObjectQuery<T> where T : UnityEngine.Object
        {
            public T[] Objects;
            public float Expires;
            public int Frame;
        }

        private sealed class ChildComponentQuery
        {
            public Transform Root;
            public object Components;
            public float Until;
            public Transform[] Icons;
        }

        static Cache()
        {
            SceneManager.sceneLoaded += (UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)((scene, mode) => ClearReferences());
            SceneManager.sceneUnloaded += (UnityEngine.Events.UnityAction<Scene>)(scene => ClearReferences());
        }

        public static void ClearReferences()
        {
            ChildComponentQueries.Clear();
            StaleChildComponents.Clear();
            _pruneChildComponentsAt = 0;
            Components.Clear();
            GameObjects.Clear();
            ObjectQueries.Clear();
            SingleObjects.Clear();
            Children.Clear();
            Descendants.Clear();
            Shaders.Clear();
        }

        public static T[] FindObjects<T>(bool includeInactive = false) where T : UnityEngine.Object
            => FindObjectsCore<T>(includeInactive, false);

        public static T[] FindAllObjects<T>() where T : UnityEngine.Object
            => FindObjectsCore<T>(true, true);

        public static void InvalidateObjects<T>() where T : UnityEngine.Object
        {
            ObjectQueries.Remove((typeof(T), false, false));
            ObjectQueries.Remove((typeof(T), true, false));
            ObjectQueries.Remove((typeof(T), true, true));
            SingleObjects.Remove((typeof(T), false));
            SingleObjects.Remove((typeof(T), true));
        }

        private static T[] FindObjectsCore<T>(bool includeInactive, bool assets) where T : UnityEngine.Object
        {
            var key = (typeof(T), includeInactive, assets);
            if (ObjectQueries.TryGetValue(key, out var value))
            {
                var query = (ObjectQuery<T>)value;
                var valid = query.Frame == Time.frameCount
                    || (query.Objects.Length > 0 && Time.unscaledTime < query.Expires);
                for (var i = 0; valid && i < query.Objects.Length; i++)
                {
                    var obj = query.Objects[i];
                    valid = obj != null;
                    if (valid && !includeInactive)
                    {
                        var component = obj as Component;
                        var go = component != null ? component.gameObject : obj as GameObject;
                        valid = go == null || go.activeInHierarchy;
                    }
                }
                if (valid)
                    return query.Objects;
            }

            T[] found;
            if (assets)
            {
                var objects = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<T>());
                found = new T[objects.Length];
                for (var i = 0; i < objects.Length; i++)
                    found[i] = objects[i].Cast<T>();
            }
            else
                found = UnityEngine.Object.FindObjectsOfType<T>(includeInactive);
            ObjectQueries[key] = new ObjectQuery<T>
            {
                Objects = found,
                Expires = Time.unscaledTime + QueryLifetime,
                Frame = Time.frameCount,
            };
            return found;
        }

        public static T FindObject<T>(bool includeInactive = false) where T : UnityEngine.Object
        {
            var key = (typeof(T), includeInactive);
            if (SingleObjects.TryGetValue(key, out var cached) && cached != null)
            {
                var component = cached as Component;
                var go = component != null ? component.gameObject : cached as GameObject;
                if (includeInactive || go == null || go.activeInHierarchy)
                    return (T)cached;
            }
            var found = UnityEngine.Object.FindObjectOfType<T>(includeInactive);
            SingleObjects[key] = found;
            return found;
        }

        public static Transform FindChild(Transform parent, string path)
        {
            if (parent == null)
                return null;
            var key = (parent.GetInstanceID(), path);
            if (Children.TryGetValue(key, out var child) && child != null && child.IsChildOf(parent))
            {
                var walk = child;
                var end = path.Length;
                while (end > 0 && walk != null)
                {
                    var slash = path.LastIndexOf('/', end - 1);
                    if (!string.Equals(walk.name, path.Substring(slash + 1, end - slash - 1), StringComparison.Ordinal))
                        break;
                    walk = walk.parent;
                    end = slash;
                }
                if (end < 0 && walk == parent)
                    return child;
            }
            child = parent.Find(path);
            if (child != null)
                Children[key] = child;
            else
                Children.Remove(key);
            return child;
        }

        public static Shader FindShader(string name)
        {
            if (Shaders.TryGetValue(name, out var shader) && shader != null)
                return shader;
            shader = Shader.Find(name);
            if (shader != null)
                Shaders[name] = shader;
            return shader;
        }

        public static Transform FindDescendant(Transform root, string name)
        {
            if (root == null)
                return null;
            var key = (root.GetInstanceID(), name);
            if (Descendants.TryGetValue(key, out var cached) && cached != null
                && cached.name == name && (cached == root || cached.IsChildOf(root)))
                return cached;
            var found = FindDescendantUncached(root, name);
            if (found != null)
                Descendants[key] = found;
            else
                Descendants.Remove(key);
            return found;
        }

        private static Transform FindDescendantUncached(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindDescendantUncached(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        public static T[] ChildComponents<T>(Transform root) where T : Component
            => (T[])LookupChildComponents<T>(root).Components;

        public static Transform[] MinimapIcons(Transform root)
        {
            var entry = LookupChildComponents<Renderer>(root);
            if (entry.Icons == null)
            {
                var icons = new List<Transform>();
                foreach (var renderer in (Renderer[])entry.Components)
                    if (renderer != null && renderer.name.Contains("Minimap")) icons.Add(renderer.transform);
                entry.Icons = icons.ToArray();
            }
            return entry.Icons;
        }

        private static ChildComponentQuery LookupChildComponents<T>(Transform root) where T : Component
        {
            var now = Time.unscaledTime;
            if (now >= _pruneChildComponentsAt)
            {
                _pruneChildComponentsAt = now + QueryLifetime;
                StaleChildComponents.Clear();
                foreach (var pair in ChildComponentQueries)
                    if (pair.Value.Root == null) StaleChildComponents.Add(pair.Key);
                foreach (var key in StaleChildComponents) ChildComponentQueries.Remove(key);
            }
            var id = (root.GetInstanceID(), typeof(T));
            if (!ChildComponentQueries.TryGetValue(id, out var entry) || entry.Root != root || now >= entry.Until)
            {
                T[] components = root.GetComponentsInChildren<T>(true);
                entry = new ChildComponentQuery { Root = root, Components = components, Until = now + QueryLifetime };
                ChildComponentQueries[id] = entry;
            }
            return entry;
        }

        private static void RegisterGameObject(string key, GameObject value)
        {
            GameObjects[key] = value;
            // Log.Msg($"[Cache] GameObject: {key}");
        }

        private static void RegisterComponent(string key, Component value)
        {
            Components[key] = value;
            // Log.Msg($"[Cache] Component: {key}");
        }

        public static bool IsGameObjectActive(string path)
        {
            var go = GetGameObjectWithoutError(path);
            return go != null && go.activeInHierarchy;
        }

        public static GameObject GetGameObjectWithoutError(string path)
        {
            if (GameObjects.TryGetValue(path, out var go) && go != null)
                return go;

            go = GameObject.Find(path);
            if (go == null) return null;
            RegisterGameObject(path, go);
            return go;
        }

        public static GameObject GetGameObject(string path)
        {
            var go = GetGameObjectWithoutError(path);
            if (go == null)
            {
                Log.Error($"Could not find game object at path: {path}");
                return null;
            }
            return go;
        }

        public static GameObject GetChildWithoutError(string parentPath, string childPath)
        {
            var parent = GetGameObject(parentPath);
            var child = parent != null ? FindChild(parent.transform, childPath) : null;
            return child != null ? child.gameObject : null;
        }

        public static GameObject GetChild(string parentPath, string childPath)
        {
            var go = GetChildWithoutError(parentPath, childPath);
            if (go == null)
            {
                Log.Error($"GetChild: Could not find child at path: {parentPath}/{childPath}");
                return null;
            }
            return go;
        }

        public static GameObject GetChildWithoutError(GameObject parent, string childPath)
        {
            if (parent == null)
            {
                Log.Error($"GetChild: Parent is null");
                return null;
            }

            var child = FindChild(parent.transform, childPath);
            return child != null ? child.gameObject : null;
        }

        public static GameObject GetChild(GameObject parent, string childPath)
        {
            var child = GetChildWithoutError(parent, childPath);
            if (child == null)
            {
                Log.Error($"GetChild: Could not find child at path: {childPath}");
                return null;
            }
            return child;
        }

        public static GameObject CacheGameObject(GameObject gameObject)
        {
            if (gameObject == null)
            {
                Log.Error($"CacheGameObject: GameObject is null");
                return null;
            }

            RegisterGameObject(gameObject.GetInstanceID().ToString(), gameObject);
            return gameObject;
        }

        public static T GetComponent<T>(string gameObjectPath) where T : Component
        {
            var go = GetGameObject(gameObjectPath);
            if (go == null)
            {
                Log.Error($"GetComponent: Could not find game object at path: {gameObjectPath}");
                return null;
            }
            return CacheComponent<T>(go.GetInstanceID().ToString(), go);
        }

        public static T GetComponent<T>(GameObject gameObject) where T : Component
        {
            if (gameObject == null)
            {
                Log.Error($"GetComponent: GameObject is null");
                return null;
            }
            return CacheComponent<T>(gameObject.GetInstanceID().ToString(), gameObject);
        }

        public static T GetComponent<T>(Transform transform) where T : Component
        {
            if (transform == null)
            {
                Log.Error($"GetComponent: Transform is null");
                return null;
            }
            return GetComponent<T>(transform.gameObject);
        }

        public static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
        {
            if (gameObject == null)
            {
                Log.Error($"GetOrAddComponent: GameObject is null");
                return null;
            }
            var key = gameObject.GetInstanceID() + "::" + typeof(T).FullName;

            if (Components.TryGetValue(key, out var cached) && cached)
                return (T)cached;

            var component = gameObject.GetComponent<T>();
            if (component == null)
                component = gameObject.AddComponent<T>();

            RegisterComponent(key, component);
            return component;
        }

        private static T CacheComponent<T>(string instanceId, GameObject gameObject) where T : Component
        {
            if (instanceId == null || gameObject == null)
            {
                Log.Error($"CacheComponent: InstanceId or GameObject is null");
                return null;
            }

            var key = instanceId + "::" + typeof(T).FullName;

            if (Components.TryGetValue(key, out var cached) && cached)
                return (T)cached;

            var component = gameObject.GetComponent<T>();
            if (component == null)
            {
                Log.Error($"CacheComponent: Component is null");
                return null;
            }

            RegisterComponent(key, component);
            return component;
        }
    }
}