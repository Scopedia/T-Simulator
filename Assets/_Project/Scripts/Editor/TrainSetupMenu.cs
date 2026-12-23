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

            // Buharlının tenderi (modeli ayrı FBX): lokomotif tanımına bağla.
            var steam = AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>("Assets/_Project/Data/Locomotives/Buharli.asset");
            if (steam != null)
            {
                var sso = new SerializedObject(steam);
                sso.FindProperty("tenderPrefab").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Lok_Buharli_Tender.fbx");
                sso.ApplyModifiedProperties();
                EditorUtility.SetDirty(steam);
            }

            // Vagon dizisi: trene bagli, vagon tanimlari (SO) ile.
            var consist = train.GetComponent<TrainConsist>();
            if (consist == null) consist = Undo.AddComponent<TrainConsist>(train.gameObject);
            var wagons = ProjectSetupMenu.Wagons();
            var cso = new SerializedObject(consist);
            cso.FindProperty("couplerGap").floatValue = 0.4f;          // tampon arası (modellerin basamakları zaten boşluk bırakıyor)
            var types = cso.FindProperty("wagonTypes");
            types.arraySize = wagons.Length;
            for (int i = 0; i < wagons.Length; i++) types.GetArrayElementAtIndex(i).objectReferenceValue = wagons[i];
            cso.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();

            // İş panosu: trene bağlı, yük tanımları (SO) ile.
            var market = train.GetComponent<MarketController>();
            if (market == null) market = Undo.AddComponent<MarketController>(train.gameObject);
            var cargos = ProjectSetupMenu.Cargos();
            var kso = new SerializedObject(market);
            var list = kso.FindProperty("cargos");
            list.arraySize = cargos.Length;
            for (int i = 0; i < cargos.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = cargos[i];
            var ups = ProjectSetupMenu.Upgrades();                          // Upgrades sekmesi
            var ulist = kso.FindProperty("upgrades");
            ulist.arraySize = ups.Length;
            for (int i = 0; i < ups.Length; i++) ulist.GetArrayElementAtIndex(i).objectReferenceValue = ups[i];
            string[] locoNames = { "Buharli", "Dizel", "Elektrikli" };     // Locomotives sekmesi (menüsüz Play için)
            var llist = kso.FindProperty("locomotives");
            llist.arraySize = locoNames.Length;
            for (int i = 0; i < locoNames.Length; i++)
                llist.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<LocomotiveDefinition>("Assets/_Project/Data/Locomotives/" + locoNames[i] + ".asset");
            kso.ApplyModifiedProperties();

            // Sesler: Audio klasöründeki dosyalar (steam, diesel, electric, whistle, horn, brake, clack)
            var audio = train.GetComponent<TrainAudio>();
            if (audio == null) audio = Undo.AddComponent<TrainAudio>(train.gameObject);
            var aso = new SerializedObject(audio);
            aso.FindProperty("steamClip").objectReferenceValue = Clip("steam");
            aso.FindProperty("dieselClip").objectReferenceValue = Clip("diesel");
            aso.FindProperty("electricClip").objectReferenceValue = Clip("electric");
            aso.FindProperty("whistleClip").objectReferenceValue = Clip("whistle");
            aso.FindProperty("hornClip").objectReferenceValue = Clip("horn");
            aso.FindProperty("brakeClip").objectReferenceValue = Clip("brake");
            aso.FindProperty("clackClip").objectReferenceValue = Clip("clack");
            aso.FindProperty("rollingClip").objectReferenceValue = Clip("rolling");
            aso.ApplyModifiedProperties();

            // Demiryolu olayları (raydan çıkma, hattaki engel): olay tanımları SO'dan
            var rail = train.GetComponent<RailEvents>();
            if (rail == null) rail = Undo.AddComponent<RailEvents>(train.gameObject);
            var defs = ProjectSetupMenu.RailEventDefs();
            var rso = new SerializedObject(rail);
            var elist = rso.FindProperty("events");
            elist.arraySize = defs.Length;
            for (int i = 0; i < defs.Length; i++) elist.GetArrayElementAtIndex(i).objectReferenceValue = defs[i];
            rso.ApplyModifiedProperties();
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

            // Kalkış ve duraklatma menüsü (Esc): aynı nesnede, trene bağlı.
            var gameMenu = hud.GetComponent<GameMenu>();
            if (gameMenu == null) gameMenu = Undo.AddComponent<GameMenu>(hud.gameObject);
            var gso = new SerializedObject(gameMenu);
            gso.FindProperty("train").objectReferenceValue = train;
            var wso = new SerializedObject(world);                       // ağaç modelleri WorldBuilder'dan
            wso.FindProperty("terrainMaterial").objectReferenceValue = ProjectSetupMenu.TerrainMaterial();
            wso.ApplyModifiedProperties();
            var trees = gso.FindProperty("backdropTrees");
            trees.arraySize = 2;
            trees.GetArrayElementAtIndex(0).objectReferenceValue = wso.FindProperty("agacCam").objectReferenceValue;
            trees.GetArrayElementAtIndex(1).objectReferenceValue = wso.FindProperty("agacYaprakli").objectReferenceValue;
            gso.ApplyModifiedProperties();

            // İş panosu ekranı (J): aynı nesnede.
            var marketView = hud.GetComponent<MarketView>();
            if (marketView == null) marketView = Undo.AddComponent<MarketView>(hud.gameObject);
            var vso = new SerializedObject(marketView);
            vso.FindProperty("market").objectReferenceValue = market;
            vso.ApplyModifiedProperties();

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
            Debug.Log("T-Sim: Tren hazir. Play'e bas; W ileri, S fren/geri, A/D makas, H duduk, G hedef, E is panosu, M harita, R geri sar, V vagonlari ters cevir (doner platform), Esc menu.");
        }

        // Audio klasöründe adı tam olarak 'name' olan ses dosyası (uzantı fark etmez); yoksa null.
        private static AudioClip Clip(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return null;
        }
    }
}
