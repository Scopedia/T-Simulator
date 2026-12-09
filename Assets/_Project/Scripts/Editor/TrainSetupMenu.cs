using TSim.Runtime.Train;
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
            so.FindProperty("locomotiveModel").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Lok_Dizel.fbx");
            so.ApplyModifiedProperties();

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
            Debug.Log("T-Sim: Tren hazir. Play'e bas; W gaz, S fren, sag tik + fare kamerayi dondurur.");
        }
    }
}
