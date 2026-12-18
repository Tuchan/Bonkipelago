#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Hats;
using HatOrientations = Il2CppSystem.Collections.Generic.List<Il2CppAssets.Scripts._Data.Hats.HatOrientation>;
#else
using Assets.Scripts._Data.Hats;
using HatOrientations = Il2CppSystem.Collections.Generic.List<Assets.Scripts._Data.Hats.HatOrientation>;
#endif
using Bonkipelago.UI;
using UnityEngine;

namespace Bonkipelago
{
    internal sealed class BundledHat(HatDefinition definition, EHat runtimeId)
    {
        private Mesh _mesh;
        private Texture2D _texture;
        private Texture2D _icon;
        private HatData _hat;
        private bool _failed;

        internal HatDefinition Definition => definition;
        internal EHat RuntimeId => runtimeId;

        internal void Preload()
        {
            void Load(Action<Action> start)
            {
                MainMenuIntro.Hold();
                try
                {
                    start(MainMenuIntro.Release);
                }
                catch
                {
                    MainMenuIntro.Release();
                    throw;
                }
            }

            Load(done => Utils.LoadMeshFromAssetBundleAsync(definition.ModelPath, mesh =>
            {
                _mesh = mesh;
                done();
            }));
            Load(done => Utils.LoadTextureFromAssetBundleAsync(definition.TexturePath, texture =>
            {
                _texture = texture;
                done();
            }));
            Load(done => Utils.LoadTextureFromAssetBundleAsync(definition.IconPath, icon =>
            {
                _icon = icon;
                done();
            }));
        }

        internal HatData Resolve()
        {
            if (_hat != null || _failed || _mesh == null || _texture == null || _icon == null)
                return _hat;

            var data = AlwaysManager.Instance?.dataManager;
            if (data == null)
                return null;

            try
            {
                var materialHat = data.GetHat(definition.MaterialHat);
                var hat = ScriptableObject.CreateInstance<HatData>();
                hat.hideFlags = HideFlags.HideAndDontSave;
                hat.name = "Bonkipelago_" + definition.SaveKey;
                hat.eHat = runtimeId;
                hat.isEnabled = true;
                hat.showInUnlocks = false;
                hat.mesh = _mesh;
                hat.material = new Material(materialHat.material)
                {
                    name = definition.DisplayName,
                    hideFlags = HideFlags.HideAndDontSave,
                    mainTexture = _texture
                };
                if (hat.material.HasProperty("_MainTex"))
                    hat.material.SetTexture("_MainTex", _texture);
                hat.icon = _icon;
                hat.orientations = BuildOrientations();
                hat.useCharacterAltMesh = true;
                hat.localizedName = Utils.CreateLocalizedString(
                    "ItemsGray", "BonkipelagoHat_" + definition.SaveKey, definition.DisplayName);
                _hat = hat;
                return hat;
            }
            catch (Exception exception)
            {
                _failed = true;
                Log.Error($"Could not load {definition.DisplayName}: {exception}");
                return null;
            }
        }

        private HatOrientations BuildOrientations()
        {
            var orientations = new HatOrientations();
            foreach (var (character, fit) in definition.CharacterFits)
            {
                orientations.Add(new HatOrientation
                {
                    character = character,
                    meshForHat = fit.AlternateMesh,
                    pos = fit.Position,
                    rot = fit.Rotation,
                    scale = fit.Scale
                });
            }

            return orientations;
        }
    }
}
