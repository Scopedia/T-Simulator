using TSim.Runtime.Train;
using TSim.Runtime.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TSim.Editor
{
    /// <summary>
    /// Üst menüde "T-Sim > Boot Sahnesini Kur": ana menü sahnesini (Boot) kodla kurar, Build Settings'e
    /// Boot'u ilk sahne yapar, Station sahnesini kurar, sonra World'ü açıp oyun menüsünü (kalkış + Esc) ekler.
    /// </summary>
    public static class BootSetupMenu
    {
        private const string BootPath = "Assets/_Project/Scenes/Boot.unity";
        private const string WorldPath = "Assets/_Project/Scenes/World.unity";
        private const string StationPath = "Assets/_Project/Scenes/Station.unity";

        [MenuItem("T-Sim/Boot Sahnesini Kur")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);

            var boot = new GameObject("Acilis").AddComponent<BootLoader>();
            var so = new SerializedObject(boot);
            so.FindProperty("startLocomotive").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>("Assets/_Project/Data/Locomotives/Buharli.asset");
            var shop = so.FindProperty("shop");
            string[] locos = { "Buharli", "Dizel", "Elektrikli" };
            shop.arraySize = locos.Length;
            for (int i = 0; i < locos.Length; i++)
                shop.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>("Assets/_Project/Data/Locomotives/" + locos[i] + ".asset");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, BootPath);

            // Station: istasyonda durunca World'ün üstüne açılan sahne. Kamera / ışık yok, onlar World'de.
            var station = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Station Screen").AddComponent<StationScreen>();
            EditorSceneManager.SaveScene(station, StationPath);

            // Build Settings: önce Boot (ana menü), sonra World ve Station.
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootPath, true),
                new EditorBuildSettingsScene(WorldPath, true),
                new EditorBuildSettingsScene(StationPath, true),
            };

            // World'e oyun menüsünü ekle (Treni Sahneye Koy bunu da kurar) ve kaydet.
            var world = EditorSceneManager.OpenScene(WorldPath, OpenSceneMode.Single);
            TrainSetupMenu.Setup();
            EditorSceneManager.SaveScene(world);
            EditorSceneManager.OpenScene(BootPath, OpenSceneMode.Single);
            Debug.Log("T-Sim: Boot sahnesi kuruldu. Oyunu Boot sahnesinden Play ile başlat.");
        }
    }
}
