#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
#else
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
#endif
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace Bonkipelago
{
    internal static class LockedTint
    {
        const float IconAlpha = 0.05f;

        static readonly Color ModelGray = new Color(0.32f, 0.32f, 0.35f, 1f);
        static readonly Dictionary<int, State> Applied = new();
        static readonly HashSet<int> ScanKeep = new();
        static readonly List<int> ReleaseDrop = new();
        static int _releasing;

        public static void Tick()
        {
            if (Applied.Count == 0)
                return;
            HoldApplied();
            if (_releasing > 0)
                AdvanceReleases();
        }

        internal static void Apply(Component owner)
        {
            if (owner == null || !IsLocked(owner))
                return;
            TintRenderers(owner, null);
        }

        internal static void Forget(Component owner)
        {
            if (owner == null)
                return;
            var renderers = Cache.ChildComponents<Renderer>(VisualRoot(owner));
            for (var r = 0; r < renderers.Length; r++)
            {
                var renderer = renderers[r];
                if (renderer == null)
                    continue;
                var id = renderer.GetInstanceID();
                if (!Applied.TryGetValue(id, out var state))
                    continue;
                if (state.Releasing)
                    _releasing--;
                Restore(state);
                Applied.Remove(id);
            }
        }

        static bool IsLocked(Component owner)
        {
            var box = owner as Il2CppObjectBase;
            if (box == null)
                return false;
            if (box.TryCast<ChargeShrine>() != null)
                return Shrines.IsChargeLocked() && !Save.HasShrineCharge();
            if (box.TryCast<InteractableShrineMoai>() != null)
                return !RunInteractables.AllowsMoai();
            if (box.TryCast<InteractableShrineBalance>() != null)
                return !RunInteractables.AllowsBalance();
            if (box.TryCast<InteractableShrineMagnet>() != null)
                return !RunInteractables.AllowsSucc();
            var shady = box.TryCast<InteractableShadyGuy>();
            if (shady != null)
                return !RunInteractables.AllowsShady(shady.rarity);
            var microwave = box.TryCast<InteractableMicrowave>();
            if (microwave != null)
                return !RunInteractables.AllowsMicrowave(microwave.rarity);
            if (box.TryCast<InteractableTumbleWeed>() != null)
                return !RunInteractables.AllowsTumbleweeds();
            var pot = box.TryCast<InteractablePot>();
            if (pot != null)
                return !RunInteractables.AllowsPot(pot.isSilver);
            var chest = box.TryCast<InteractableChest>();
            if (chest != null)
                return !RunInteractables.AllowsChest(chest);
            if (box.TryCast<InteractableCrypt>() != null)
                return !RunInteractables.AllowsCrypt();
            if (box.TryCast<InteractableShrineGreed>() != null)
                return !RunInteractables.AllowsDifficulty("Greed");
            if (box.TryCast<InteractableShrineCursed>() != null)
                return !RunInteractables.AllowsDifficulty("Boss Curse");
            if (box.TryCast<InteractableShrineChallenge>() != null)
                return !RunInteractables.AllowsDifficulty("Challenge");
            return false;
        }

        static void TintRenderers(Component owner, HashSet<int> keep)
        {
            var renderers = Cache.ChildComponents<Renderer>(VisualRoot(owner));
            for (var r = 0; r < renderers.Length; r++)
                if (renderers[r] != null) Consider(renderers[r], keep);
        }

        public static void Refresh()
        {
            var keep = ScanKeep;
            keep.Clear();
            Tint<ChargeShrine>(keep, shrine => Shrines.IsChargeLocked() && !Save.HasShrineCharge());
            Tint<InteractableShrineMoai>(keep, _ => !RunInteractables.AllowsMoai());
            Tint<InteractableShrineBalance>(keep, _ => !RunInteractables.AllowsBalance());
            Tint<InteractableShrineMagnet>(keep, _ => !RunInteractables.AllowsSucc());
            Tint<InteractableShadyGuy>(keep, shady => !RunInteractables.AllowsShady(shady.rarity));
            Tint<InteractableMicrowave>(keep, microwave => !RunInteractables.AllowsMicrowave(microwave.rarity));
            Tint<InteractableTumbleWeed>(keep, _ => !RunInteractables.AllowsTumbleweeds());
            Tint<InteractablePot>(keep, pot => !RunInteractables.AllowsPot(pot.isSilver));
            Tint<InteractableChest>(keep, chest => !RunInteractables.AllowsChest(chest));
            Tint<InteractableCrypt>(keep, _ => !RunInteractables.AllowsCrypt());
            Tint<InteractableShrineGreed>(keep, _ => !RunInteractables.AllowsDifficulty("Greed"));
            Tint<InteractableShrineCursed>(keep, _ => !RunInteractables.AllowsDifficulty("Boss Curse"));
            Tint<InteractableShrineChallenge>(keep, _ => !RunInteractables.AllowsDifficulty("Challenge"));
            ClearStale(keep);
        }

        static void Tint<T>(HashSet<int> keep, System.Func<T, bool> locked) where T : Component
        {
            var owners = Cache.FindObjects<T>(true);
            for (var i = 0; i < owners.Length; i++)
            {
                var owner = owners[i];
                if (owner == null || !locked(owner))
                    continue;
                TintRenderers(owner, keep);
            }
        }

        static Transform VisualRoot(Component owner)
        {
            var current = owner.transform;
            var parent = current.parent;
            if (parent == null)
                return current;
            for (var i = 0; i < parent.childCount; i++)
            {
                var sibling = parent.GetChild(i);
                if (sibling == current)
                    continue;
                if (sibling.name.Contains("Minimap"))
                    return parent;
            }
            return current;
        }

        static void Consider(Renderer renderer, HashSet<int> keep)
        {
            if (renderer is ParticleSystemRenderer)
                return;
            var shared = renderer.sharedMaterial;
            if (shared == null || shared.shader == null)
                return;
            var shader = shared.shader.name;
            if (shader.Contains("VFX") || shader.Contains("BasicGlow"))
                return;
            var minimap = renderer.name.Contains("Minimap") || shader.Contains("Minimap");
            if (!minimap && !shared.HasProperty("_Saturation") && !shared.HasProperty("_Color") && !shared.HasProperty("_MainColor") && !shared.HasProperty("_AlbedoColor"))
                return;
            var id = renderer.GetInstanceID();
            if (keep != null)
                keep.Add(id);
            if (Applied.TryGetValue(id, out var existing))
            {
                Hold(existing);
                return;
            }
            var originals = renderer.sharedMaterials;
            var instances = new Material[originals.Length];
            for (var i = 0; i < originals.Length; i++)
                instances[i] = minimap ? FadeIcon(originals[i]) : TintModel(originals[i]);
            var state = new State { Renderer = renderer, Originals = originals, Instances = instances, Minimap = minimap };
            RememberFades(state);
            renderer.sharedMaterials = instances;
            PointFadeAtTint(state);
            Applied[id] = state;
        }

        static void HoldApplied()
        {
            foreach (var pair in Applied)
            {
                if (pair.Value.Renderer != null)
                    Hold(pair.Value);
            }
        }

        static void Hold(State state)
        {
            if (state.Releasing)
                return;
            PointFadeAtTint(state);
            if (Fading(state))
                return;
            var current = state.Renderer.sharedMaterial;
            if (current == state.Instances[0])
                return;
            state.Renderer.sharedMaterials = state.Instances;
        }

        static void RememberFades(State state)
        {
            var root = state.Renderer.transform.parent != null ? state.Renderer.transform.parent : state.Renderer.transform;
            var found = root.GetComponentsInChildren<CameraFadeObject>(true);
            var count = 0;
            for (var i = 0; i < found.Length; i++)
                if (found[i] != null && found[i].renderer == state.Renderer)
                    count++;
            var fades = new CameraFadeObject[count];
            var n = 0;
            for (var i = 0; i < found.Length; i++)
            {
                var fade = found[i];
                if (fade == null || fade.renderer != state.Renderer)
                    continue;
                fades[n++] = fade;
            }
            state.Fades = fades;
            state.OriginalFades = new Material[fades.Length];
            state.FadeCopies = new Material[fades.Length];
            for (var i = 0; i < fades.Length; i++)
            {
                var fade = fades[i];
                if (fade.fadeMaterial == null)
                    continue;
                state.OriginalFades[i] = fade.fadeMaterial;
                var copy = new Material(fade.fadeMaterial);
                if (copy.HasProperty("_Color"))
                {
                    var color = copy.GetColor("_Color");
                    copy.SetColor("_Color", new Color(ModelGray.r, ModelGray.g, ModelGray.b, color.a));
                }
                state.FadeCopies[i] = copy;
                fade.fadeMaterial = copy;
            }
        }

        static void PointFadeAtTint(State state)
        {
            if (state.Fades == null)
                return;
            for (var i = 0; i < state.Fades.Length; i++)
            {
                var fade = state.Fades[i];
                if (fade == null)
                    continue;
                fade.defaultMaterial = state.Instances[0];
            }
        }

        static bool Fading(State state)
        {
            if (state.Fades == null)
                return false;
            var current = state.Renderer.sharedMaterial;
            for (var i = 0; i < state.Fades.Length; i++)
            {
                var fade = state.Fades[i];
                if (fade == null)
                    continue;
                if (fade.fading)
                    return true;
                if (fade.fadeMaterial != null && current == fade.fadeMaterial)
                    return true;
                if (state.FadeCopies[i] != null && current == state.FadeCopies[i])
                    return true;
            }
            return false;
        }

        static Material TintModel(Material source)
        {
            var material = new Material(source);
            if (material.HasProperty("_Saturation"))
            {
                material.EnableKeyword("_MK_COLOR_GRADING");
                material.SetFloat("_ColorGrading", 1f);
                material.SetFloat("_Saturation", 0f);
                material.SetFloat("_Brightness", 0.4f);
                SetGray(material, "_AlbedoColor");
                SetGray(material, "_Color");
                SetGray(material, "_GoochBrightColor");
                SetGray(material, "_GoochDarkColor");
                SetGray(material, "_RimColor");
                SetGray(material, "_RimBrightColor");
                return material;
            }
            Mix(material, "_MainColor", 0.92f);
            Mix(material, "_Color", 0.92f);
            return material;
        }

        static Material FadeIcon(Material source)
        {
            var color = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            color.a = IconAlpha;
            var shader = Cache.FindShader("UI/Default");
            if (shader == null)
                shader = Cache.FindShader("Sprites/Default");
            if (shader == null)
            {
                var fallback = new Material(source);
                var dim = color;
                dim.r *= IconAlpha;
                dim.g *= IconAlpha;
                dim.b *= IconAlpha;
                fallback.SetColor("_Color", dim);
                return fallback;
            }
            var fade = new Material(shader);
            fade.mainTexture = source.GetTexture("_MainTex");
            fade.color = color;
            if (fade.HasProperty("_RendererColor"))
                fade.SetColor("_RendererColor", Color.white);
            fade.renderQueue = 3000;
            return fade;
        }

        static void SetGray(Material material, string property)
        {
            if (!material.HasProperty(property))
                return;
            var gray = ModelGray;
            gray.a = material.GetColor(property).a;
            material.SetColor(property, gray);
        }

        static void Mix(Material material, string property, float amount)
        {
            if (!material.HasProperty(property))
                return;
            var source = material.GetColor(property);
            var gray = ModelGray;
            gray.a = source.a;
            material.SetColor(property, Color.Lerp(source, gray, amount));
        }

        static void ClearStale(HashSet<int> keep)
        {
            foreach (var pair in Applied)
            {
                if (keep.Contains(pair.Key))
                    continue;
                BeginRelease(pair.Value);
            }
        }

        static void BeginRelease(State state)
        {
            if (state.Releasing)
                return;
            state.Releasing = true;
            state.ReleaseStart = Time.unscaledTime;
            _releasing++;
        }

        static void AdvanceReleases()
        {
            var drop = ReleaseDrop;
            drop.Clear();
            foreach (var pair in Applied)
            {
                var state = pair.Value;
                if (!state.Releasing)
                    continue;
                if (state.Renderer == null)
                {
                    FinishRelease(state);
                    drop.Add(pair.Key);
                    continue;
                }
                var t = (Time.unscaledTime - state.ReleaseStart) / 0.45f;
                if (t >= 1f)
                {
                    FinishRelease(state);
                    drop.Add(pair.Key);
                    continue;
                }
                Blend(state, t);
            }
            for (var i = 0; i < drop.Count; i++)
                Applied.Remove(drop[i]);
        }

        static void Blend(State state, float t)
        {
            for (var i = 0; i < state.Instances.Length; i++)
            {
                var instance = state.Instances[i];
                var original = state.Originals[i];
                if (instance == null || original == null)
                    continue;
                if (state.Minimap)
                {
                    var color = original.HasProperty("_Color") ? original.GetColor("_Color") : Color.white;
                    color.a = Mathf.Lerp(IconAlpha, color.a, t);
                    instance.SetColor("_Color", color);
                    continue;
                }
                if (instance.HasProperty("_Saturation"))
                {
                    instance.SetFloat("_Saturation", Mathf.Lerp(0f, original.GetFloat("_Saturation"), t));
                    instance.SetFloat("_Brightness", Mathf.Lerp(0.4f, original.GetFloat("_Brightness"), t));
                    BlendColor(instance, original, "_AlbedoColor", t);
                    BlendColor(instance, original, "_Color", t);
                    BlendColor(instance, original, "_GoochBrightColor", t);
                    BlendColor(instance, original, "_GoochDarkColor", t);
                    BlendColor(instance, original, "_RimColor", t);
                    BlendColor(instance, original, "_RimBrightColor", t);
                    continue;
                }
                BlendMix(instance, original, "_MainColor", t);
                BlendMix(instance, original, "_Color", t);
            }
        }

        static void BlendColor(Material instance, Material original, string property, float t)
        {
            if (!instance.HasProperty(property) || !original.HasProperty(property))
                return;
            var source = original.GetColor(property);
            var gray = ModelGray;
            gray.a = source.a;
            instance.SetColor(property, Color.Lerp(gray, source, t));
        }

        static void BlendMix(Material instance, Material original, string property, float t)
        {
            if (!instance.HasProperty(property) || !original.HasProperty(property))
                return;
            var source = original.GetColor(property);
            var gray = ModelGray;
            gray.a = source.a;
            var locked = Color.Lerp(source, gray, 0.92f);
            instance.SetColor(property, Color.Lerp(locked, source, t));
        }

        static void FinishRelease(State state)
        {
            if (state.Releasing)
            {
                state.Releasing = false;
                _releasing--;
            }
            Restore(state);
        }

        static void Restore(State state)
        {
            if (state.Fades != null)
            {
                for (var i = 0; i < state.Fades.Length; i++)
                {
                    var fade = state.Fades[i];
                    if (fade == null)
                        continue;
                    if (state.OriginalFades != null)
                        fade.fadeMaterial = state.OriginalFades[i];
                    if (state.Originals != null && state.Originals.Length > 0)
                        fade.defaultMaterial = state.Originals[0];
                    if (state.FadeCopies != null && state.FadeCopies[i] != null)
                        UnityEngine.Object.Destroy(state.FadeCopies[i]);
                }
            }
            if (state.Renderer != null)
                state.Renderer.sharedMaterials = state.Originals;
            for (var i = 0; i < state.Instances.Length; i++)
            {
                if (state.Instances[i] != null)
                    UnityEngine.Object.Destroy(state.Instances[i]);
            }
        }

        sealed class State
        {
            public Renderer Renderer;
            public Material[] Originals;
            public Material[] Instances;
            public CameraFadeObject[] Fades;
            public Material[] OriginalFades;
            public Material[] FadeCopies;
            public bool Minimap;
            public bool Releasing;
            public float ReleaseStart;
        }
    }

    [HarmonyPatch]
    static class LockedTintSpawnPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(InteractableTumbleWeed), "OnEnable");
            yield return AccessTools.Method(typeof(BaseInteractable), "Start");
            yield return AccessTools.Method(typeof(ChargeShrine), "Start");
            yield return AccessTools.Method(typeof(InteractableMicrowave), "Start");
            yield return AccessTools.Method(typeof(InteractableShadyGuy), "Start");
            yield return AccessTools.Method(typeof(InteractableChest), "Start");
        }

        static void Postfix(Component __instance)
        {
            LockedTint.Apply(__instance);
        }
    }

    [HarmonyPatch]
    static class LockedTintDestroyPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BaseInteractable), "OnDestroy");
            yield return AccessTools.Method(typeof(ChargeShrine), "OnDestroy");
            yield return AccessTools.Method(typeof(InteractableShadyGuy), "OnDestroy");
            yield return AccessTools.Method(typeof(InteractableShrineChallenge), "OnDestroy");
            yield return AccessTools.Method(typeof(InteractableChest), "OnDestroy");
        }

        static void Prefix(Component __instance)
        {
            LockedTint.Forget(__instance);
        }
    }
}