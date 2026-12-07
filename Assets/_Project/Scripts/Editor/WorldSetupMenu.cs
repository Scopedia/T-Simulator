using TSim.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TSim.Editor
{
    /// <summary>Ust menude "T-Sim > Haritayi Sahneye Kur": dunyayi kurar, model baglantilarini otomatik yapar.</summary>
    public static class WorldSetupMenu
    {
        private const string Models = "Assets/_Project/Art/Models/";
        private const string MapPath = "Assets/_Project/Data/Map/harita.json";

        [MenuItem("T-Sim/Haritayi Sahneye Kur")]
        public static void Setup()
        {
            var builder = Object.FindAnyObjectByType<WorldBuilder>();
            if (builder == null)
            {
                var go = new GameObject("Dunya");
                Undo.RegisterCreatedObjectUndo(go, "Dunya olustur");
                builder = go.AddComponent<WorldBuilder>();
            }

            // Ray modeli birlestirilecegi icin oyunda okunabilir olmali.
            foreach (var readable in new[] { "Ray_10m", "Makas_Sag", "Makas_Sol" })
                if (AssetImporter.GetAtPath(Models + readable + ".fbx") is ModelImporter imp && !imp.isReadable)
                {
                    imp.isReadable = true;
                    imp.SaveAndReimport();
                }

            var so = new SerializedObject(builder);
            so.FindProperty("mapJson").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(MapPath);
            Set(so, "rail", "Ray_10m");
            Set(so, "katener", "Katener_Diregi");
            Set(so, "sinyal", "Sinyal");
            Set(so, "makasSag", "Makas_Sag");
            Set(so, "makasSol", "Makas_Sol");
            Set(so, "kavsak", "Kavsak_Dortyol");
            Set(so, "istasyonKucuk", "Istasyon_Kucuk");
            Set(so, "garBuyuk", "Gar_Buyuk");
            Set(so, "peron", "Peron");
            Set(so, "limanVinci", "Liman_Vinci");
            Set(so, "madenKulesi", "Maden_Kulesi");
            Set(so, "donerCukur", "Doner_Platform_Cukur");
            Set(so, "donerKopru", "Doner_Platform_Kopru");
            Set(so, "viyadukTabliye", "Viyaduk_Tabliye");
            Set(so, "viyadukAyak", "Viyaduk_Ayak");
            Set(so, "agacCam", "Agac_Cam");
            Set(so, "agacYaprakli", "Agac_Yaprakli");
            Set(so, "kaya", "Kaya");
            Set(so, "binaApartman", "Bina_Apartman");
            Set(so, "binaOfis", "Bina_Ofis");
            Set(so, "binaDukkan", "Bina_Dukkan");
            Set(so, "ev", "Ev");
            so.ApplyModifiedProperties();

            builder.Rebuild();

            // Kamera: Merkez istasyonuna bakan genis bir aci; uzak mesafe icin clip ve sis.
            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam.transform, "Kamera");
                Undo.RecordObject(cam, "Kamera");
                cam.transform.position = new Vector3(-650f, 260f, -420f);
                cam.transform.LookAt(new Vector3(-150f, 0f, 100f));
                cam.farClipPlane = 15000f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.80f, 0.86f);
            RenderSettings.fogStartDistance = 1500f;
            RenderSettings.fogEndDistance = 9000f;

            EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
            Selection.activeGameObject = builder.gameObject;
            Debug.Log("T-Sim: Harita kuruldu. Sahneyi kaydetmeyi unutma (Ctrl+S).");
        }

        [MenuItem("T-Sim/Haritayi Yeniden Kur")]
        public static void Rebuild()
        {
            var builder = Object.FindAnyObjectByType<WorldBuilder>();
            if (builder != null) builder.Rebuild();
            else Setup();
        }

        private static void Set(SerializedObject so, string field, string model)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            if (asset == null) Debug.LogWarning("T-Sim: model bulunamadi: " + model);
            so.FindProperty(field).objectReferenceValue = asset;
        }
    }
}
