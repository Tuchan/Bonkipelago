#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Game.Spawning;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Saves___Serialization.SaveFiles;
using Il2CppAssets.Scripts.Utility;
using Il2CppTMPro;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Game.Spawning;
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Saves___Serialization.SaveFiles;
using Assets.Scripts.Utility;
using TMPro;
#endif
using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;
using Newtonsoft.Json.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bonkipelago
{
    internal static partial class ArchipelagoChests
    {
        internal static bool Is(InteractableChest chest)
        {
            return chest != null && Ids.Contains(chest.GetInstanceID());
        }

        internal static void RegisterTracker(ShrineInformationUi tracker)
        {
            ForgetTracker(tracker);
            if (tracker.entries == null)
                return;
            foreach (var row in tracker.entries)
            {
                if (row == null || row.debugName != "Archipelago Chests")
                    continue;
                TrackerRows[tracker.GetInstanceID()] = row;
                if (row.t_name != null)
                {
                    var localize = row.t_name.GetComponent<LocalizeStringEvent>();
                    if (localize != null)
                        localize.enabled = false;
                }
                break;
            }
            RefreshTracker();
        }

        internal static void ForgetTracker(ShrineInformationUi tracker)
        {
            TrackerRows.Remove(tracker.GetInstanceID());
        }

        internal static void RefreshTracker()
        {
            if (!Network.IsConnectionActive())
                return;
            var total = SpawnTotal();
            var used = Spent.Count;
            foreach (var row in TrackerRows.Values)
            {
                if (row == null || !row.gameObject.scene.IsValid() || row.debugName != "Archipelago Chests")
                    continue;
                if (row.container != null)
                {
                    row.container.numTotal = total;
                    row.container.numUsed = used;
                }
                if (row.t_name != null)
                {
                    if (row.t_name.text != "AP Chests")
                        row.t_name.text = "AP Chests";
                }
                var value = used + " / " + total;
                if (row.t_values != null && row.t_values.text != value)
                    row.t_values.text = value;
            }
        }

        static void MarkSpent(InteractableChest chest)
        {
            if (!Spent.Add(chest.GetInstanceID()))
                return;
            RecordingUse = true;
            try
            {
                InteractablesStatus.OnInteractableUse(chest, true);
            }
            finally
            {
                RecordingUse = false;
            }
            InteractableChest.A_ChestOpened?.Invoke();
            RefreshTracker();
        }

        internal static void MarkArmed(InteractableChest chest)
        {
            if (!_arm)
                return;
            _arm = false;
            Ids.Add(chest.GetInstanceID());
        }

        internal static void Forget(InteractableChest chest)
        {
            if (chest == null)
                return;
            var id = chest.GetInstanceID();
            Ids.Remove(id);
            Spent.Remove(id);
            if (_pending != null && _pending.GetInstanceID() == id)
                ClearPending();
        }

        internal static void PaintWorld(InteractableChest chest)
        {
            EnsureTrapAudio();
            if (_texture == null)
            {
                if (!WaitingForTexture.Contains(chest))
                    WaitingForTexture.Add(chest);
                LoadWorldModel();
                return;
            }

            var filter = chest.GetComponent<MeshFilter>();
            if (_mesh == null)
            {
                if (!WaitingForMesh.Contains(chest))
                    WaitingForMesh.Add(chest);
                EnsureMesh();
            }
            else if (filter != null)
            {
                filter.sharedMesh = _mesh;
            }

            var renderer = chest.GetComponent<MeshRenderer>();
            if (renderer == null)
                return;
            var mat = renderer.material;
            mat.SetTexture("_AlbedoMap", _texture);
            mat.SetTexture("_MainTex", _texture);
        }

        internal static void PaintIcon(InteractableChest chest)
        {
            var texture = Items.LogoSmallOutlineColorTexture != null ? Items.LogoSmallOutlineColorTexture : _icon;
            if (texture == null)
            {
                if (!WaitingForIcon.Contains(chest))
                    WaitingForIcon.Add(chest);
                EnsureIcon();
                return;
            }

            var renderer = chest.icon.GetComponent<MeshRenderer>();
            var mat = renderer.material;
            mat.SetTexture("_MainTex", texture);
        }

        internal static void PaintOpening()
        {
            if (_pending == null)
                return;
            var window = ChestWindow();
            var opening = window.chestOpening;
            if (opening == null || opening.chestRenderer == null)
                return;
            var renderer = opening.chestRenderer;
            if (_openingRenderer != renderer)
            {
                _openingMaterial = renderer.sharedMaterial;
                _openingRenderer = renderer;
            }
            EnsureOpeningMesh();
            if (renderer.sharedMesh != null && renderer.sharedMesh != _openingSkinned)
                _openingMesh = renderer.sharedMesh;
            if (_openingSkinned != null && renderer.sharedMesh != _openingSkinned)
                renderer.sharedMesh = _openingSkinned;
            if (_texture == null)
                return;
            var source = _openingMaterial != null ? _openingMaterial : renderer.sharedMaterial;
            var mat = new Material(source);
            mat.SetTexture("_AlbedoMap", _texture);
            mat.SetTexture("_MainTex", _texture);
            renderer.material = mat;
        }

        internal static void RememberOpeningBase(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || _pending == null)
                return;
            if (_openingRenderer == renderer && renderer.sharedMaterial == _openingMaterial)
                return;
            if (renderer.sharedMaterial != null && renderer.sharedMaterial != _openingMaterial)
            {
                _openingMaterial = renderer.sharedMaterial;
                _openingRenderer = renderer;
            }
        }

        internal static void ForcePrompt(DetectInteractables detect)
        {
            var current = detect.currentInteractable;
            if (current == null)
                return;
            var chest = current.GetComponent<InteractableChest>();
            if (!Is(chest) || detect.t_interact == null)
                return;
            detect.t_interact.text = InteractionText;
        }

        internal static void SpawnExtra(SpawnInteractables spawner)
        {
            var prefab = spawner.chest;
            if (prefab == null)
                return;
            LoadWorldModel();
            for (var i = 0; i < SpawnTotal(); i++)
            {
                Vector3 normal;
                var pos = SpawnPositions.GetObjectSpawnPosition(
                    spawner.worldCenter,
                    spawner.worldArea,
                    2f,
                    ~0,
                    out normal,
                    16,
                    true,
                    false,
                    false,
                    60f,
                    0f);
                _arm = true;
                var go = UnityEngine.Object.Instantiate(prefab, pos, prefab.transform.rotation, spawner.transform);
                go.SetActive(true);
                if (_arm)
                {
                    _arm = false;
                    var chest = go.GetComponent<InteractableChest>();
                    if (chest != null)
                    {
                        Ids.Add(chest.GetInstanceID());
                        PaintWorld(chest);
                        PaintIcon(chest);
                    }
                }
            }
        }

        internal static Mesh PreviewMesh => _mesh;
        internal static Texture PreviewTexture => _texture;

        static void LoadWorldModel()
        {
            EnsureTexture();
            EnsureMesh();
        }

        static void EnsureMesh()
        {
            if (_mesh != null || _meshLoading)
                return;
            _meshLoading = true;
            Utils.LoadMeshFromAssetBundleAsync("assets/chest_bonkipelago_mesh.asset", mesh =>
            {
                _meshLoading = false;
                if (mesh == null)
                {
                    WaitingForMesh.Clear();
                    return;
                }
                _mesh = mesh;
                for (var i = 0; i < WaitingForMesh.Count; i++)
                {
                    var chest = WaitingForMesh[i];
                    if (chest != null)
                        PaintWorld(chest);
                }
                WaitingForMesh.Clear();
                if (_pending != null)
                    PaintOpening();
                RefreshShopPreview();
            });
        }

        static void EnsureTexture()
        {
            if (_texture != null || _textureLoading)
                return;
            _textureLoading = true;
            Utils.LoadTextureFromAssetBundleAsync("assets/chest_bonkipelago.png", texture =>
            {
                _textureLoading = false;
                if (texture == null)
                {
                    WaitingForTexture.Clear();
                    return;
                }
                _texture = texture;
                for (var i = 0; i < WaitingForTexture.Count; i++)
                {
                    var chest = WaitingForTexture[i];
                    if (chest != null)
                        PaintWorld(chest);
                }
                WaitingForTexture.Clear();
                PaintOpening();
                RefreshShopPreview();
            });
        }

        static void RefreshShopPreview()
        {
            if (_steps > 0 && _mesh != null && _texture != null)
                UI.ChestUpgrade.RefreshOpen();
        }

        static void EnsureIcon()
        {
            if (_icon != null || Items.LogoSmallOutlineColorTexture != null || _iconLoading)
                return;
            _iconLoading = true;
            Utils.LoadTextureFromAssetBundleAsync("assets/logo_small_outline_color.png", texture =>
            {
                _iconLoading = false;
                if (texture == null)
                {
                    WaitingForIcon.Clear();
                    return;
                }
                _icon = texture;
                for (var i = 0; i < WaitingForIcon.Count; i++)
                {
                    var chest = WaitingForIcon[i];
                    if (chest != null)
                        PaintIcon(chest);
                }
                WaitingForIcon.Clear();
                RefreshHud();
            });
        }

        static void PlaceHudIcon(TextMeshProUGUI label, Texture2D texture, float iconSize)
        {
            var existing = Cache.FindChild(label.transform, "ArchipelagoIcon");
            if (texture == null)
            {
                if (existing != null)
                    existing.gameObject.SetActive(false);
                return;
            }
            RawImage image;
            if (existing == null)
            {
                var icon = new GameObject("ArchipelagoIcon");
                icon.transform.SetParent(label.transform, false);
                image = icon.AddComponent<RawImage>();
                image.raycastTarget = false;
            }
            else
            {
                image = existing.GetComponent<RawImage>();
            }
            image.texture = texture;
            image.color = Color.white;
            label.ForceMeshUpdate();
            var coinLeft = 0f;
            var coinMid = -label.rectTransform.rect.height * 0.5f;
            var info = label.textInfo;
            for (var i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (character.elementType != TMP_TextElementType.Sprite)
                    continue;
                coinLeft = character.bottomLeft.x;
                coinMid = (character.bottomLeft.y + character.topRight.y) * 0.5f;
                break;
            }
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(iconSize, iconSize);
            rect.anchoredPosition = new Vector2(coinLeft - label.characterSpacing, coinMid);
            image.gameObject.SetActive(true);
        }

    }
}