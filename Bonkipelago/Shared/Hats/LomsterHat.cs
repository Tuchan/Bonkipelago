#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Hats;
#else
using Assets.Scripts._Data.Hats;
#endif
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    internal static class LomsterHat
    {
        internal const string SaveKey = "lomster";
        internal const string DisplayName = "Lomster Hat";

        internal static readonly HatDefinition Definition = new(int.MaxValue, SaveKey, DisplayName)
        {
            CharacterFits = new Dictionary<ECharacter, CharacterHatFit>
            {
                [ECharacter.SirOofie] = new(new Vector3(-1.2983371e-10f, 0.5902001f, 0.008466778f), new Vector3(356.91977f, -8.6506225e-7f, 1.8682552e-7f), new Vector3(1.4995943f, 1.5901704f, 1.7124913f), EMeshForHat.Default),
                [ECharacter.Fox] = new(new Vector3(0f, 0.46307778f, 0.005767502f), new Vector3(356f, 0f, 0f), new Vector3(1.9426783f, 1.670292f, 1.7987761f), EMeshForHat.Low),
                [ECharacter.Dicehead] = new(new Vector3(-0.006f, 0.58496773f, -0.0006915033f), new Vector3(358.175f, -1.0629608e-9f, 3.3381507e-8f), new Vector3(2.197588f, 2.0406172f, 2.197588f), EMeshForHat.Default),
                [ECharacter.Ogre] = new(new Vector3(-3.1216158e-11f, 0.35222006f, -0.04728097f), new Vector3(348.2038f, -6.308582e-8f, 5.305768e-8f), new Vector3(1.9644984f, 2.00459f, 2.1587894f), EMeshForHat.Default),
                [ECharacter.Calcium] = new(new Vector3(-0.0018843537f, 0.67082644f, -0.016706722f), new Vector3(348.17114f, 355.72858f, 0.88856894f), new Vector3(1.7523239f, 1.6271579f, 1.7523239f), EMeshForHat.Default),
                [ECharacter.Megachad] = new(new Vector3(0.00007715908f, 0.3893336f, 0.044759914f), new Vector3(349.98303f, 359.8523f, 359.89752f), new Vector3(1.7394722f, 1.615224f, 1.7394722f), EMeshForHat.Default),
                [ECharacter.Cl4nk] = new(new Vector3(0f, 0.49894542f, 0.027082602f), new Vector3(352.85648f, 0f, 0f), new Vector3(1.9599999f, 1.8199999f, 1.9599999f), EMeshForHat.Default),
                [ECharacter.Athena] = new(new Vector3(-0.002f, 0.40221214f, 0.027449736f), new Vector3(353.01f, 0.000008513018f, 2.0310658e-7f), new Vector3(1.5652064f, 1.4534051f, 1.707368f), EMeshForHat.Lowest),
                [ECharacter.Robinette] = new(new Vector3(-0.0004103522f, 0.41727138f, -0.024934527f), new Vector3(349.4465f, 359.07632f, 0.20543751f), new Vector3(1.6167346f, 1.6752189f, 1.8040818f), EMeshForHat.Low),
                [ECharacter.Monke] = new(new Vector3(-0.000215754f, 0.60426426f, 0.07030021f), new Vector3(330.6872f, 0.27904302f, 359.8884f), new Vector3(3.355716f, 3.1160219f, 3.355716f), EMeshForHat.Default),
                [ECharacter.TonyMcZoom] = new(new Vector3(0.00027107602f, 0.45113325f, 0.009482951f), new Vector3(356.81595f, 359.8879f, 0.2011416f), new Vector3(1.7480961f, 1.5029926f, 1.6186075f), EMeshForHat.Default),
                [ECharacter.Bush] = new(new Vector3(-0.004f, -0.33004466f, -0.038478702f), new Vector3(352.716f, 0f, 0f), new Vector3(3.5354834f, 2.7821603f, 2.9961727f), EMeshForHat.Default),
                [ECharacter.Birdo] = new(new Vector3(-0.000113784765f, 0.40637344f, -0.06603965f), new Vector3(355.4217f, 359.69974f, 0.09235224f), new Vector3(1.9343653f, 1.7961962f, 1.9343653f), EMeshForHat.Lowest),
                [ECharacter.Noelle] = new(new Vector3(-0.001f, 0.41598904f, -0.0064662807f), new Vector3(2.352954f, -6.936645e-7f, 1.488967e-8f), new Vector3(1.8199999f, 1.6899998f, 1.8199999f), EMeshForHat.Low),
                [ECharacter.Amog] = new(new Vector3(-3.446522e-10f, 0.38277254f, -0.10807219f), new Vector3(350.11008f, -4.863067e-7f, 3.4266483e-7f), new Vector3(2.190006f, 2.0335767f, 2.190006f), EMeshForHat.Default),
                [ECharacter.Spaceman] = new(new Vector3(-0.00102185f, 0.5639335f, 0.00058719236f), new Vector3(353.31238f, 1.752898f, 359.1541f), new Vector3(2.6347122f, 2.286466f, 2.462348f), EMeshForHat.Default),
                [ECharacter.Bandit] = new(new Vector3(0.004f, 0.50569725f, 0.055647038f), new Vector3(358.48334f, -0.0000017097433f, 8.067773e-8f), new Vector3(2.03f, 1.885f, 2.03f), EMeshForHat.Default),
                [ECharacter.Ninja] = new(new Vector3(-1.1969573e-9f, 0.4772523f, -0.023186773f), new Vector3(357.97818f, 3.7745348e-8f, -0.0000010692141f), new Vector3(1.783992f, 1.751485f, 1.783992f), EMeshForHat.Default),
                [ECharacter.Vlad] = new(new Vector3(0f, 0.4538945f, 0.0031907912f), new Vector3(356f, 0f, 0f), new Vector3(2.3680265f, 2.1988816f, 2.3680265f), EMeshForHat.Low),
                [ECharacter.SirChadwell] = new(new Vector3(-3.1851244e-10f, 0.5810739f, 0.03081337f), new Vector3(0.088622995f, 2.1396968e-7f, 2.6664853e-7f), new Vector3(1.8841475f, 1.8612708f, 1.8841475f), EMeshForHat.Default),
                [ECharacter.Roberto] = new(new Vector3(0f, 0.57529855f, -0.04219697f), new Vector3(354.3115f, 0f, 0f), new Vector3(1.9954079f, 1.6457715f, 1.8939592f), EMeshForHat.Default),
            }
        };

        [HarmonyPatch(typeof(PlayerRenderer), nameof(PlayerRenderer.SetHat))]
        internal static class LomsterOgreCrest
        {
            private static Mesh _original;
            private static Mesh _flattened;

            private static void Postfix(PlayerRenderer __instance, HatData __0)
            {
                var renderer = __instance.renderer;
                if (renderer == null)
                    return;

                var mesh = renderer.sharedMesh;
                var flatten = ModHats.IsHat(__0, LomsterHat.SaveKey) && __instance.characterData?.eCharacter == ECharacter.Ogre;
                if (!flatten)
                {
                    if (_flattened != null && mesh == _flattened)
                        renderer.sharedMesh = _original;
                    return;
                }

                if (mesh == null || mesh == _flattened || mesh.name != "Orc" || mesh.vertexCount != 2456 || !mesh.isReadable)
                    return;

                if (mesh != _original || _flattened == null)
                {
                    var copy = UnityEngine.Object.Instantiate(mesh);
                    copy.name = "Orc with Lomster";
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    var vertices = copy.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var vertex = vertices[i];
                        if (vertex.z <= 4.74f || Mathf.Abs(vertex.x) > 0.16f)
                            continue;

                        vertex.z = 4.74f + (vertex.z - 4.74f) * 0.30f;
                        vertices[i] = vertex;
                    }

                    copy.vertices = vertices;
                    _original = mesh;
                    _flattened = copy;
                }

                renderer.sharedMesh = _flattened;
            }
        }
    }
}
