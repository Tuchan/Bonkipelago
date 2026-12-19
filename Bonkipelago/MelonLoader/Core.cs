using System.IO;
using MelonLoader;

[assembly: MelonInfo(typeof(Bonkipelago.Core), "Bonkipelago", Bonkipelago.ModVersion.Value, "Tuchan", "https://github.com/Tuchan/Bonkipelago")]
[assembly: MelonGame("Ved", "Megabonk")]
[assembly: MelonPriority(100)] //fixes issues with unity explorer?
[assembly: HarmonyDontPatchAll]

namespace Bonkipelago
{
    public class Core : MelonMod
    {
        public override void OnInitializeMelon()
        {
            var info = (MelonInfoAttribute)typeof(Core).Assembly.GetCustomAttributes(typeof(MelonInfoAttribute), false)[0];

            Log.Initialize(
                message => LoggerInstance.Msg(message),
                warning => LoggerInstance.Warning(warning),
                error => LoggerInstance.Error(error));

            Loader.Configure(
                Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "Bonkipelago"),
                Path.GetDirectoryName(MelonLoader.Utils.MelonEnvironment.ModsDirectory),
                info.Version,
                "Bonkipelago.zip",
                MelonCoroutines.Start,
                MelonCoroutines.Stop);

            Mod.Initialize();
            HarmonyInstance.PatchAll(typeof(Core).Assembly);
        }

        public override void OnUpdate()
        {
            Mod.Update();
        }

        public override void OnLateUpdate()
        {
            Mod.LateUpdate();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Mod.SceneLoaded(buildIndex, sceneName);
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            Mod.SceneInitialized(buildIndex, sceneName);
        }
    }
}