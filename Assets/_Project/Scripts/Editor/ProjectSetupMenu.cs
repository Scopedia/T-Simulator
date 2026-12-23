using System.IO;
using TSim.Runtime.Train;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TSim.Editor
{
    /// <summary>
    /// "T-Sim > Proje Duzenini Kur": sunumdaki (sayfa 10) klasor yapisini kurar.
    /// Sahneyi _Project/Scenes/World'e tasir, lokomotif ve vagon prefab'larini (vagonlar
    /// Wagon_Base'in Prefab Variant'lari) ve lokomotif tanimlarini (ScriptableObject) olusturur.
    /// Tekrar calistirmak zararsiz: var olanlari bozmaz.
    /// </summary>
    public static class ProjectSetupMenu
    {
        private const string Root = "Assets/_Project/";
        private const string Models = Root + "Art/Models/";

        [MenuItem("T-Sim/Proje Duzenini Kur")]
        public static void Setup()
        {
            Folder(Root + "Audio");
            Folder(Root + "Scenes");
            Folder(Root + "Prefabs");
            Folder(Root + "Prefabs/Locomotives");
            Folder(Root + "Prefabs/Wagons");
            Folder(Root + "Data/Locomotives");

            MoveScene();

            // Lokomotifler: her model icin bir prefab ve bir tanim (SO).
            var dizel = Locomotive("Lok_Dizel", "Dizel", 120f, 0.6f, 1.5f, 0.08f, 0);
            Locomotive("Lok_Buharli", "Buharli", 80f, 0.4f, 1.2f, 0.10f, 0);
            Locomotive("Lok_Elektrikli", "Elektrikli", 160f, 0.9f, 1.8f, 0.06f, 250000);

            // Vagonlar: ortak Wagon_Base ve ondan turetilen varyantlar (elle kopya yok).
            var basePrefab = WagonBase();
            foreach (var name in new[] { "Vagon_Komur", "Vagon_Konteyner", "Vagon_Tanker", "Vagon_Yolcu" })
                WagonVariant(basePrefab, name);
            Wagons();
            Cargos();

            // Sahnedeki trene dizel lokomotifi ver.
            var train = Object.FindAnyObjectByType<TrainController>();
            if (train != null && dizel != null)
            {
                var so = new SerializedObject(train);
                so.FindProperty("locomotive").objectReferenceValue = dizel;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(train.gameObject.scene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("T-Sim: proje duzeni kuruldu.");
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // Assets/Scenes/SampleScene -> Assets/_Project/Scenes/World (GUID ayni kalir).
        private static void MoveScene()
        {
            const string from = "Assets/Scenes/SampleScene.unity";
            const string to = Root + "Scenes/World.unity";
            if (!File.Exists(from)) return;
            EditorSceneManager.SaveOpenScenes();
            string err = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(err)) { Debug.LogError("Sahne tasinamadi: " + err); return; }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(to, true) };
            if (AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Length == 0)
                AssetDatabase.DeleteAsset("Assets/Scenes");
        }

        private static LocomotiveDefinition Locomotive(string model, string display, float kmh,
                                                       float accel, float brake, float drag, int price)
        {
            string prefabPath = Root + "Prefabs/Locomotives/" + model + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
                if (fbx == null) return null;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                Object.DestroyImmediate(inst);
            }

            string defPath = Root + "Data/Locomotives/" + display + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>(defPath);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<LocomotiveDefinition>();
            AssetDatabase.CreateAsset(def, defPath);
            var so = new SerializedObject(def);
            so.FindProperty("displayName").stringValue = display;
            so.FindProperty("maxSpeedKmh").floatValue = kmh;
            so.FindProperty("acceleration").floatValue = accel;
            so.FindProperty("braking").floatValue = brake;
            so.FindProperty("drag").floatValue = drag;
            so.FindProperty("price").intValue = price;
            so.FindProperty("prefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        /// <summary>
        /// Vagon tanimlari (SO): hangi vagon hangi istasyon turunde yuklenir. Var olanlara dokunmaz.
        /// </summary>
        public static WagonDefinition[] Wagons()
        {
            Folder(Root + "Data/Wagons");
            return new[]
            {
                Wagon("Vagon_Yolcu", "Yolcu", 30, "sehir", "istasyon"),
                Wagon("Vagon_Komur", "Komur", 45, "maden"),
                Wagon("Vagon_Konteyner", "Konteyner", 55, "liman"),
                Wagon("Vagon_Tanker", "Tanker", 60, "depo", "doner"),
            };
        }

        /// <summary>
        /// Yük tanımları (SO): hangi vagonla taşındığı, nerede yüklenip nereye teslim edildiği.
        /// Var olanlara dokunmaz.
        /// </summary>
        public static CargoDefinition[] Cargos()
        {
            Folder(Root + "Data/Cargo");
            var w = Wagons();   // 0 Yolcu, 1 Komur, 2 Konteyner, 3 Tanker
            var all = new[]
            {
                Cargo("Passengers", w[0], 40f, 3f, new[] { "sehir", "istasyon" }, new[] { "sehir", "istasyon", "liman" }),
                Cargo("Coal", w[1], 60f, 4f, new[] { "maden" }, new[] { "liman", "depo", "sehir" }),
                Cargo("Containers", w[2], 30f, 6f, new[] { "liman" }, new[] { "sehir", "depo" }),
                Cargo("Fuel", w[3], 50f, 5f, new[] { "depo", "doner" }, new[] { "sehir", "maden", "istasyon" }),
            };
            // Ruhsat: yolcu ve kömür baştan açık, konteyner ve yakıt satın alınır (eski asset'lerde de ayarlanır).
            int[] license = { 0, 0, 800, 1200 };
            for (int i = 0; i < all.Length; i++)
            {
                var so = new SerializedObject(all[i]);
                so.FindProperty("licensePrice").intValue = license[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return all;
        }

        /// <summary>
        /// Arazi malzemesi (URP Terrain/Lit) asset olarak: kodla Shader.Find yapılınca build bu shader'ı
        /// paketlemiyor ve arazi pembe çıkıyordu. Asset'e bağlı olunca build onu da alır.
        /// </summary>
        public static Material TerrainMaterial()
        {
            Folder(Root + "Data/Materials");
            string path = Root + "Data/Materials/Terrain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        /// <summary>Demiryolu olayları: Data/Events altında olay tanımları (yoksa oluşturur).</summary>
        public static RailEventDefinition[] RailEventDefs()
        {
            Folder(Root + "Data/Events");
            string path = Root + "Data/Events/RockSlide.asset";
            var def = AssetDatabase.LoadAssetAtPath<RailEventDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<RailEventDefinition>();   // varsayılan değerler sınıfta
                AssetDatabase.CreateAsset(def, path);
            }
            return new[] { def };
        }

        /// <summary>Tren geliştirmeleri: Data/Upgrades altında 4 asset (yoksa oluşturur).</summary>
        public static UpgradeDefinition[] Upgrades()
        {
            Folder(Root + "Data/Upgrades");
            return new[]
            {
                Upgrade("Engine", UpgradeKind.Engine, 0.2f, 400, 800, 1500),
                Upgrade("Brakes", UpgradeKind.Brakes, 0.25f, 300, 600, 1200),
                Upgrade("Capacity", UpgradeKind.Capacity, 2f, 500, 1000, 2000),
                Upgrade("Top speed", UpgradeKind.TopSpeed, 10f, 600, 1200, 2400),
            };
        }

        private static UpgradeDefinition Upgrade(string name, UpgradeKind kind, float perLevel, params int[] prices)
        {
            string path = Root + "Data/Upgrades/" + name.Replace(" ", "") + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(path);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<UpgradeDefinition>();
            AssetDatabase.CreateAsset(def, path);
            var so = new SerializedObject(def);
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("perLevel").floatValue = perLevel;
            var arr = so.FindProperty("prices");
            arr.arraySize = prices.Length;
            for (int i = 0; i < prices.Length; i++) arr.GetArrayElementAtIndex(i).intValue = prices[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        private static CargoDefinition Cargo(string name, WagonDefinition wagon, float tons, float payPerKm,
                                              string[] producedAt, string[] acceptedAt)
        {
            string path = Root + "Data/Cargo/" + name + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<CargoDefinition>(path);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<CargoDefinition>();
            AssetDatabase.CreateAsset(def, path);
            var so = new SerializedObject(def);
            so.FindProperty("displayName").stringValue = name;
            so.FindProperty("wagon").objectReferenceValue = wagon;
            so.FindProperty("tonsPerWagon").floatValue = tons;
            so.FindProperty("payPerKm").floatValue = payPerKm;
            SetStrings(so.FindProperty("producedAt"), producedAt);
            SetStrings(so.FindProperty("acceptedAt"), acceptedAt);
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        private static void SetStrings(SerializedProperty arr, string[] values)
        {
            arr.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) arr.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private static WagonDefinition Wagon(string model, string display, int payPerKm, params string[] loadsAt)
        {
            string defPath = Root + "Data/Wagons/" + display + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<WagonDefinition>(defPath);
            if (def != null) return def;
            def = ScriptableObject.CreateInstance<WagonDefinition>();
            AssetDatabase.CreateAsset(def, defPath);
            var so = new SerializedObject(def);
            so.FindProperty("displayName").stringValue = display;
            so.FindProperty("prefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Wagons/" + model + ".prefab");
            so.FindProperty("payPerKm").intValue = payPerKm;
            var arr = so.FindProperty("loadsAt");
            arr.arraySize = loadsAt.Length;
            for (int i = 0; i < loadsAt.Length; i++) arr.GetArrayElementAtIndex(i).stringValue = loadsAt[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        private static GameObject WagonBase()
        {
            string path = Root + "Prefabs/Wagons/Wagon_Base.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var go = new GameObject("Wagon_Base");      // ortak kok: vagon bileseni ileride buraya eklenir
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static void WagonVariant(GameObject basePrefab, string model)
        {
            string path = Root + "Prefabs/Wagons/" + model + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            if (fbx == null) return;
            var root = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);   // kok = Wagon_Base ornegi
            root.name = model;
            var body = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            body.name = "Govde";
            PrefabUtility.SaveAsPrefabAsset(root, path);                         // varyant olarak kaydedilir
            Object.DestroyImmediate(root);
        }
    }
}
