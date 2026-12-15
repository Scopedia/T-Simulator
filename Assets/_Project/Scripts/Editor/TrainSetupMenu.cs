using TSim.Runtime.Train;
using TSim.Runtime.UI;
using TSim.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TSim.Editor
{
    /// <summary>Ust menude "T-Sim > Treni Sahneye Koy": lokomotifi ve takip kamerasini kurar.</summary>
    public static class TrainSetupMenu
    {
        [MenuItem("T-Sim/Treni Sahneye Koy")]
        public static void Setup()
        {
            var world = Object.FindAnyObjectByType<WorldBuilder>();
            if (world == null)
            {
                Debug.LogError("T-Sim: once 'Haritayi Sahneye Kur' calistir.");
                return;
            }

            var train = Object.FindAnyObjectByType<TrainController>();
            if (train == null)
            {
                var go = new GameObject("Tren");
                Undo.RegisterCreatedObjectUndo(go, "Tren olustur");
                train = go.AddComponent<TrainController>();
            }
            var so = new SerializedObject(train);
            so.FindProperty("world").objectReferenceValue = world;
            const string dizelPath = "Assets/_Project/Data/Locomotives/Dizel.asset";
            if (AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>(dizelPath) == null) ProjectSetupMenu.Setup();
            so.FindProperty("locomotive").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>(dizelPath);
            so.ApplyModifiedProperties();

            // Vagon dizisi: trene bagli, vagon tanimlari (SO) ile.
            var consist = train.GetComponent<TrainConsist>();
            if (consist == null) consist = Undo.AddComponent<TrainConsist>(train.gameObject);
            var wagons = ProjectSetupMenu.Wagons();
            var cso = new SerializedObject(consist);
            var types = cso.FindProperty("wagonTypes");
            types.arraySize = wagons.Length;
            for (int i = 0; i < wagons.Length; i++) types.GetArrayElementAtIndex(i).objectReferenceValue = wagons[i];
            cso.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();

            // Gosterge (HUD): trene ve gunes saatine bagla.
            var hud = Object.FindAnyObjectByType<HudView>();
            if (hud == null)
            {
                var hudGo = new GameObject("Gosterge");
                Undo.RegisterCreatedObjectUndo(hudGo, "Gosterge olustur");
                hud = hudGo.AddComponent<HudView>();
            }
            var hso = new SerializedObject(hud);
            hso.FindProperty("train").objectReferenceValue = train;
            hso.FindProperty("clock").objectReferenceValue = Object.FindAnyObjectByType<DayNightCycle>();
            hso.ApplyModifiedProperties();

            // Mini harita ve buyuk harita (M): ayni nesnede, trene bagli.
            var mapView = hud.GetComponent<MapView>();
            if (mapView == null) mapView = Undo.AddComponent<MapView>(hud.gameObject);
            var mso = new SerializedObject(mapView);
            mso.FindProperty("train").objectReferenceValue = train;
            mso.ApplyModifiedProperties();

            var cam = Camera.main;
            if (cam != null)
            {
                var follow = cam.GetComponent<FollowCamera>();
                if (follow == null) follow = Undo.AddComponent<FollowCamera>(cam.gameObject);
                var fso = new SerializedObject(follow);
                fso.FindProperty("target").objectReferenceValue = train.transform;
                fso.ApplyModifiedProperties();
            }

            EditorSceneManager.MarkSceneDirty(train.gameObject.scene);
            Selection.activeGameObject = train.gameObject;
            Debug.Log("T-Sim: Tren hazir. Play'e bas; W ileri, S fren/geri, A/D makas, G hedef, M harita, E vagon bagla, Q birak, R ters cevir (doner platform), sag tik + fare kamera.");
        }
    }
}
