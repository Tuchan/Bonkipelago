#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Hats;
#else
using Assets.Scripts._Data.Hats;
#endif
using UnityEngine;

namespace Bonkipelago
{
    internal static class RhythmMonkeyHat
    {
        internal static readonly HatDefinition Definition = new(int.MaxValue - 1, "rhythm_monkey", "Rhythm Monkey")
        {
            CharacterFits = new Dictionary<ECharacter, CharacterHatFit>
            {
                [ECharacter.Fox] = new(new Vector3(0f, 0.70000005f, 0f), new Vector3(355f, 0f, 0f), new Vector3(1.7988f, 1.7988f, 1.7988f), EMeshForHat.Low),
                [ECharacter.Calcium] = new(new Vector3(-0.0018843537f, 0.785f, -0.16170672f), new Vector3(348.17114f, 355.72858f, 0.88856894f), new Vector3(1.7523239f, 1.6271579f, 1.7523239f), EMeshForHat.Default),
                [ECharacter.SirOofie] = new(new Vector3(0f, 0.78f, 0.0085f), new Vector3(356.9198f, 0f, 0f), new Vector3(1.7125f, 1.7125f, 1.7125f), EMeshForHat.Default),
                [ECharacter.Megachad] = new(new Vector3(0.0001f, 0.5643999f, 0.0448f), new Vector3(355.983f, 359.8523f, 359.8975f), new Vector3(1.7395f, 1.7395f, 1.7395f), EMeshForHat.Default),
                // [ECharacter.Megachad] = new(new Vector3(-0.435f, -0.054999992f, -0.099999994f), new Vector3(355.983f, 359.8523f, 21f), new Vector3(1.7395f, 1.7395f, 1.7395f), EMeshForHat.Default),
                // this one is also cool but not really a hat :(
                [ECharacter.Ogre] = new(new Vector3(0f, 0.6266999f, 0.027699992f), new Vector3(-350f, 0f, 0f), new Vector3(2.1588f, 2.1588f, 2.1588f), EMeshForHat.Default),
                [ECharacter.Cl4nk] = new(new Vector3(0f, 0.695f, 0f), new Vector3(352.8565f, 0f, 0f), new Vector3(1.96f, 1.96f, 1.96f), EMeshForHat.Default),
                [ECharacter.Athena] = new(new Vector3(-0.002f, 0.5199999f, 0.0274f), new Vector3(360f, 0f, 0f), new Vector3(1.7074f, 1.7074f, 1.7074f), EMeshForHat.Default),
                [ECharacter.Robinette] = new(new Vector3(-0.0004f, 0.49999994f, -0.050000016f), new Vector3(360f, 360f, 0.2054f), new Vector3(1.8041f, 1.8041f, 1.8041f), EMeshForHat.Low),
                [ECharacter.Monke] = new(new Vector3(-0.0002f, 0.8508999f, 0.020300005f), new Vector3(352f, 0.279f, 360f), new Vector3(3.3557f, 3.3557f, 3.3557f), EMeshForHat.Default),
                [ECharacter.TonyMcZoom] = new(new Vector3(0.0003f, 0.625f, -0.13499999f), new Vector3(360f, 359.8879f, 0.2011f), new Vector3(1.6186f, 1.6186f, 1.6186f), EMeshForHat.Default),
                [ECharacter.Bush] = new(new Vector3(-0.004f, -0.1909f, -0.0385f), new Vector3(360f, 0f, 0f), new Vector3(2.9962f, 2.9962f, 2.9962f), EMeshForHat.Default),
                [ECharacter.Birdo] = new(new Vector3(-0.0001f, 0.50500005f, 0.05999999f), new Vector3(6f, 360f, 0.0924f), new Vector3(1.9344f, 1.9344f, 1.9344f), EMeshForHat.Lowest),
                [ECharacter.Bandit] = new(new Vector3(0.004f, 0.7350001f, 0.055647038f), new Vector3(360f, 0f, 0f), new Vector3(2.03f, 1.885f, 2.03f), EMeshForHat.Default),
                [ECharacter.Noelle] = new(new Vector3(-0.001f, 0.58000004f, -0.0065f), new Vector3(2.353f, 0f, 0f), new Vector3(1.82f, 1.82f, 1.82f), EMeshForHat.Low),
                [ECharacter.Amog] = new(new Vector3(0f, 0.5807999f, -0.08309998f), new Vector3(360f, 0f, 0f), new Vector3(2.19f, 2.19f, 2.19f), EMeshForHat.Default),
                [ECharacter.Spaceman] = new(new Vector3(-0.001f, 0.7797999f, -0.145f), new Vector3(353.3124f, 1.7529f, 359.1541f), new Vector3(2.4623f, 2.4623f, 2.4623f), EMeshForHat.Default),
                [ECharacter.Ninja] = new(new Vector3(0f, 0.6214999f, -0.0232f), new Vector3(357.9782f, 0f, 0f), new Vector3(1.784f, 1.784f, 1.784f), EMeshForHat.Default),
                [ECharacter.Vlad] = new(new Vector3(0f, 0.6820998f, 0.0032f), new Vector3(360f, 0f, 0f), new Vector3(2.368f, 2.368f, 2.368f), EMeshForHat.Low),
                [ECharacter.SirChadwell] = new(new Vector3(0f, 0.78499997f, 0.0308f), new Vector3(3f, 0f, 0f), new Vector3(1.8841f, 1.8841f, 1.8841f), EMeshForHat.Default),
                [ECharacter.Dicehead] = new(new Vector3(-0.006f, 0.66319996f, -0.0007f), new Vector3(358.175f, 0f, 0f), new Vector3(2.1976f, 2.1976f, 2.1976f), EMeshForHat.Default),
                [ECharacter.Roberto] = new(new Vector3(0f, 0.74f, 0f), new Vector3(354.3115f, 0f, 0f), new Vector3(1.894f, 1.894f, 1.894f), EMeshForHat.Default),
            }
        };
    }
}
