#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Hats;
#else
using Assets.Scripts._Data.Hats;
#endif
using UnityEngine;

namespace Bonkipelago
{
    internal sealed record HatDefinition(
        int PreferredId, string SaveKey, string DisplayName)
    {
        internal string ModelPath => $"assets/hats/{SaveKey}/model.asset";
        internal string TexturePath => $"assets/hats/{SaveKey}/texture.asset";
        internal string IconPath => $"assets/hats/{SaveKey}/icon.asset";
        internal EHat MaterialHat { get; init; } = EHat.FrogGreen;
        internal IReadOnlyDictionary<ECharacter, CharacterHatFit> CharacterFits { get; init; } =
            new Dictionary<ECharacter, CharacterHatFit>();
    }

    internal sealed record CharacterHatFit(
        Vector3 Position, Vector3 Rotation, Vector3 Scale, EMeshForHat AlternateMesh);
}
