using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Bonkipelago
{
    [BepInPlugin("fun.tuchan.bonkipelago", "Bonkipelago", ModVersion.Value)]
    public class Plugin : BasePlugin
    {
        public override void Load()
        {
            var metadata = (BepInPlugin)Attribute.GetCustomAttribute(typeof(Plugin), typeof(BepInPlugin));
            var modDirectory = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);

            var runner = AddComponent<Runner>();

            Bonkipelago.Log.Initialize(
                message => Log.LogInfo(message),
                warning => Log.LogWarning(warning),
                error => Log.LogError(error));

            Loader.Configure(
                modDirectory,
                Paths.GameRootPath,
                metadata.Version.ToString(),
                "Bonkipelago-BepInEx.zip",
                runner.StartManaged,
                runner.StopManaged,
                updatesViaModManager: File.Exists(Path.Combine(modDirectory, "Bonkipelago.Thunderstore")));

            Mod.Initialize();

            var harmony = new Harmony(metadata.GUID);
            harmony.PatchAll(typeof(Plugin).Assembly);

            SceneManager.add_sceneLoaded((UnityAction<Scene, LoadSceneMode>)((scene, mode) =>
            {
                Mod.SceneLoaded(scene.buildIndex, scene.name);
                runner.StartManaged(runner.InitializeScene(scene));
            }));
        }
    }

    public class Runner : MonoBehaviour
    {
        public Runner(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            Mod.Update();
        }

        private void LateUpdate()
        {
            Mod.LateUpdate();
        }

        [HideFromIl2Cpp]
        public IEnumerator InitializeScene(Scene scene)
        {
            // sceneLoaded runs before start so menu setup needs the initialized scene
            yield return null;
            if (scene.IsValid() && scene.isLoaded)
                Mod.SceneInitialized(scene.buildIndex, scene.name);
        }

        [HideFromIl2Cpp]
        public object StartManaged(IEnumerator routine)
        {
            return StartCoroutine(routine.WrapToIl2Cpp());
        }

        [HideFromIl2Cpp]
        public void StopManaged(object routine)
        {
            StopCoroutine((Coroutine)routine);
        }
    }
}
