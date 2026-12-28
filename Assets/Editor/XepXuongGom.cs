using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Menu "Xưởng Gốm > Xếp mô hình vào scene": đặt các mô hình trong Assets/Models vào scene Xuonggom.
/// Đồng thời cắt cỏ mọc dưới nhà và lò, bật va chạm cho sân, cho phép dịch chuyển trên sàn và sân,
/// gắn ảnh cho mô hình mới, lắp phần quay và ổ giữ đất vào bàn xoay tay, treo bảng điểm lên tường.
/// Bấm lại nhiều lần không tạo bản trùng, chỉ đưa mô hình về đúng chỗ. Ctrl+Z để hoàn tác.
/// Khi có mô hình mới, Unity tự hỏi rồi chỉ thêm phần còn thiếu, không dời món khác.
/// </summary>
public static class XepXuongGom
{
    const string ScenePath = "Assets/Scenes/Xuonggom.unity";
    const string ModelFolder = "Assets/Models/";
    const string HouseFile = "XuongGom_Moi.fbx";
    const string GroundFile = "NenDat.fbx";
    const string CutGrassPath = "Assets/Models/CoDai_DaCat.asset";
    const string WheelFile = "08_BanXoayTay.fbx";
    const string TextureFolder = "Assets/Textures/";
    const string FenceFile = "17_TuongTreCau.fbx";
    const string RackFile = "28_GianPhoiNgoaiTroi.fbx";
    static readonly string[] NormalMaps = { TextureFolder + "T_DatDuong_Normal.jpg", TextureFolder + "T_DatNhao_Normal.jpg", TextureFolder + "T_DatNhao_Normal 1.jpg" };
    const string AskedKey = "XuongGom.DaHoiMoHinhMoi";

    const string WheelScript = "Assets/Scripts/WheelSpin.cs";
    const string TemplateLighting = "Assets/Scenes/SampleScene/LightingData.asset";
    const string BoardMaterial = "Assets/Materials/go.mat";

    // Bảng điểm treo trên tường sau, phía trên kệ gỗ. Mặt tường ở Z = 3,14.
    static readonly Vector3 BoardCenter = new Vector3(0f, 2.2f, 3.12f);
    static readonly Vector3 BoardSize = new Vector3(1.5f, 0.5f, 0.04f);
    const float BoardTextScale = 2.2f;

    // Vùng không được có cỏ (X, Z tính theo mét trong scene): nền nhà kể cả bậc thềm, và chân lò.
    static readonly Rect[] NoGrass =
    {
        Rect.MinMaxRect(-5.2f, -4.3f, 5.2f, 3.8f),
        Rect.MinMaxRect(6.1f, -1.1f, 9.9f, 3.2f),
    };

    struct Item
    {
        public string file;
        public Vector3 position;
        public bool solid;      // bật va chạm trong file mô hình
        public float yaw;       // góc quay quanh trục đứng
        public Item(string file, float x, float y, float z, bool solid = false, float yaw = 180f)
        {
            this.file = file;
            this.solid = solid;
            this.yaw = yaw;
            position = new Vector3(x, y, z);
        }
    }

    // Gốc tọa độ nằm giữa nền xưởng. Người chơi nhìn theo +Z; mặt trước xưởng để trống ở phía -Z.
    static readonly Item[] Items =
    {
        new Item(HouseFile,              0f,     0f,     0f),
        new Item(GroundFile,             2f,    -0.12f,  0f),     // lệch phải 2 m để ôm trọn cả lò
        new Item("03_BanVeMen.fbx",     -3f,     0f,     1f),     // bên trái bàn xoay, cạnh cửa sổ
        new Item("06_KeGoCu.fbx",        0f,     0f,     2.9f),   // sát tường sau
        new Item("01_LoBau.fbx",         8f,    -0.15f,  1f),     // ngoài sân, cạnh cửa hông
        new Item("02_CanDongHo_mau.fbx", 8.7f,   1.2f,  -0.3f),   // gắn trên mặt trước lò
        new Item("04_CayCo.fbx",        -3.24f,  0.92f,  1.1f),   // cắm trong cốc nước
        new Item(WheelFile,              0f,     0.011f, 1f, true),     // chân đứng trên sàn, trước mặt người học
        new Item("10_XoNuoc.fbx",        0.5f,   0f,     0.8f, true),   // trên sàn, bên tay phải để nhúng tay
        new Item("09_GheGo.fbx",         0f,     0.002f, 0.42f),        // chỗ người học ngồi, sát trước bàn xoay
        new Item("11_BatDongDat (1).fbx", -0.9f, 0f,     0.3f, false, 0f),    // sát bên trái ghế

        // sáu bình trên kệ gỗ, mỗi bình một ô vừa cỡ; ô chính giữa để dành cho sản phẩm của người học
        new Item("12_Binh1_TyBa.fbx",    0f,     1.447f, 2.9f, false, 0f),
        new Item("12_Binh2_Toi.fbx",    -0.235f, 1.156f, 2.9f, false, 0f),
        new Item("12_Binh3_ChoeNap.fbx", 0.47f,  1.447f, 2.9f, false, 0f),
        new Item("12_Binh4_MenRan.fbx",  0.235f, 1.138f, 2.9f, false, 0f),
        new Item("12_Binh5_HoaNau.fbx",  0.47f,  0.893f, 2.9f, false, 0f),
        new Item("12_Binh6_MenNgoc.fbx", -0.47f, 0.893f, 2.9f, false, 0f),

        // các mô hình dưới đây dựng sẵn theo tọa độ ngôi nhà, nên chỉ dời chút ít
        new Item("13_GianPhoi.fbx",     -0.33f,  0f,     0f, true),     // bên phải, lùi ra trước để không chui vào cột
        new Item("15_TranhCacBuoc.fbx",  0f,     0f,     0f),           // tường trái
        new Item("16_CuiBaoNung.fbx",    0f,     0f,     0f, true),     // ngoài sân, cạnh lò
        new Item(FenceFile,             -1f,     0f,     0f),           // lùi trái 1 m để tường rào nằm trên đất
        new Item("18_DoNho.fbx",         0f,     0f,     0f),
        new Item("19_TuongCong.fbx",     0f,     0f,     0f, true),     // tường và cổng làng khép kín mặt trước sân, thẳng hàng với bậc thềm
        new Item("19_BeLocDat.fbx",      0f,     0f,     0f, true),     // bốn bể lọc đất ở sân trước, từ xưởng nhìn ra là bên phải cổng
        new Item("26_Buoc1_BoSung.fbx",  0f,     0f,     0f),           // đồ của bước 1, nằm trong và quanh bể
        new Item(RackFile,               13f,    0f,   -10f, true, 310f),     // giàn phơi ở góc sân trước, đặt chéo, để thoáng lối vào
    };

    /// <summary>Một phần bên trong mô hình cần dời so với chỗ dựng sẵn, tính theo mét trong scene.</summary>
    struct Part
    {
        public string file, name;
        public Vector3 offset;
        public Vector3 turn;    // góc xoay thêm quanh trục của scene
        public bool hidden;     // tắt đi, để dành cho lúc làm phần tương tác
        public Part(string file, string name, float x, float y, float z, float turnY = 0f, float turnZ = 0f, bool hidden = false)
        {
            this.file = file;
            this.name = name;
            this.hidden = hidden;
            offset = new Vector3(x, y, z);
            turn = new Vector3(0f, turnY, turnZ);
        }
    }

    static readonly Part[] Parts =
    {
        // sáu tranh chia ba cặp, mỗi cặp nằm lọt giữa hai cột
        new Part("15_TranhCacBuoc.fbx", "SM_Tranh_1", 0f, 0f, -0.32f),
        new Part("15_TranhCacBuoc.fbx", "SM_Tranh_2", 0f, 0f, -0.46f),
        new Part("15_TranhCacBuoc.fbx", "SM_Tranh_5", 0f, 0f, 0.46f),
        new Part("15_TranhCacBuoc.fbx", "SM_Tranh_6", 0f, 0f, 0.32f),

        // hai đèn treo dưới thanh xà nghiêng, phía tường sau
        new Part("18_DoNho.fbx", "SM_DenTreo_1", 0f, 0.01f, 1.88f),
        new Part("18_DoNho.fbx", "SM_KinhDen_1", 0f, 0.01f, 1.88f),
        new Part("18_DoNho.fbx", "SM_NgonLua_1", 0f, 0.01f, 1.88f),
        new Part("18_DoNho.fbx", "SM_DenTreo_2", 0f, 0.01f, 1.88f),
        new Part("18_DoNho.fbx", "SM_KinhDen_2", 0f, 0.01f, 1.88f),
        new Part("18_DoNho.fbx", "SM_NgonLua_2", 0f, 0.01f, 1.88f),

        // khay dụng cụ đặt bên phải ghế, trước chậu nước, vừa tầm tay
        new Part("18_DoNho.fbx", "SM_KhayDungCu", 3f, 0f, 0.95f),
        new Part("18_DoNho.fbx", "SM_BotBien", 3f, 0f, 0.95f),
        new Part("18_DoNho.fbx", "SM_DaoGot", 3f, 0f, 0.95f),
        new Part("18_DoNho.fbx", "SM_QueTre", 3f, 0f, 0.95f),

        new Part("18_DoNho.fbx", "SM_NonLa_2", -0.33f, -0.145f, 0f),     // nón úp lên mấy bình trên nóc giàn phơi

        new Part("19_BeLocDat.fbx", "SM_Xeng", 0f, 0.6f, 0f),                       // kéo xẻng lên, chỉ cắm lưỡi xuống đất
        new Part("26_Buoc1_BoSung.fbx", "SM_DatTrenXeng", 0f, -0.045f, 0f),         // đất dưới chân xẻng
        new Part("26_Buoc1_BoSung.fbx", "SM_RoTapChat", 0f, 0.048f, 0f),            // rổ nằm trên mặt đất, không lún đáy
        new Part("26_Buoc1_BoSung.fbx", "SM_Mat_BePhoi_Nut", 0f, 0.01f, 0f),        // mặt đất nứt nằm trên mặt đất trơn
        new Part("26_Buoc1_BoSung.fbx", "SM_GaoMucHo", -0.028f, -0.144f, 0f, 0f, -13.3f),   // cán gác lên thành bể, gáo chạm nước

        // đất nhào dựng sẵn cho một cái bàn cao 0,8 m chưa có, nên tạm để trên bạt cạnh ghế, mặt cắt quay về phía người học
        new Part("26_Buoc1_BoSung.fbx", "SM_DatCat_CoBotKhi", 3.1f, -0.79f, 2.78f, -90f),
        new Part("26_Buoc1_BoSung.fbx", "SM_DatCat_DaMin", 3.1f, -0.79f, 2.81f, -90f),
        new Part("26_Buoc1_BoSung.fbx", "SM_Nhoi_3_DaNhoi", 3.28f, -0.788f, 3.37f),
        // hai trạng thái trước của cùng cục đất đó, nằm trùng chỗ nên chỉ hiện một cái
        new Part("26_Buoc1_BoSung.fbx", "SM_Nhoi_1_ChuaNhoi", 3.28f, -0.788f, 3.37f, hidden: true),
        new Part("26_Buoc1_BoSung.fbx", "SM_Nhoi_2_DangNhoi", 3.28f, -0.788f, 3.37f, hidden: true),
    };

    /// <summary>Khi scene Xuonggom đang mở còn thiếu gì thì hỏi một lần mỗi khi mở Unity.</summary>
    [InitializeOnLoadMethod]
    static void AskOnLoad()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += Ask;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) Ask();
        };
    }

    static void Ask()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath) return;

        string names = string.Join("\n", FindWork(scene));
        if (names == "" || SessionState.GetString(AskedKey, "") == names) return;
        SessionState.SetString(AskedKey, names);

        int answer = EditorUtility.DisplayDialogComplex("Xưởng Gốm",
            "Cần làm trong scene Xuonggom:\n" + names + "\n\nNhững món khác giữ nguyên chỗ.",
            "Làm và lưu", "Để sau", "Làm, chưa lưu");
        if (answer == 1) return;
        ThemPhanConThieu();
        if (answer == 0) EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Liệt kê những phần scene còn thiếu.</summary>
    static List<string> FindWork(Scene scene)
    {
        var work = new List<string>();
        foreach (Item item in Items)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + item.file);
            if (model == null) continue;
            GameObject go = FindInstance(scene, model);
            string name = Path.GetFileNameWithoutExtension(item.file);
            if (go == null) work.Add("- Thêm " + name);
            else if (item.file == WheelFile && go.GetComponent<WheelSpin>() == null) work.Add("- Lắp phần quay cho " + name);
        }
        if (AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset) == TemplateLighting) work.Add("- Bỏ ánh sáng xanh của scene mẫu");
        return work;
    }

    /// <summary>Chỉ thêm phần còn thiếu, không dời những món đã có trong scene.</summary>
    public static void ThemPhanConThieu()
    {
        Scene scene = SceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Thêm phần còn thiếu của xưởng gốm");
        int undoGroup = Undo.GetCurrentGroup();
        var log = new StringBuilder("[XuongGom] Thêm phần còn thiếu:\n");

        foreach (Item item in Items)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + item.file);
            if (model == null) continue;
            GameObject go = FindInstance(scene, model);
            if (go == null) go = Place(item, model, scene, log);
            if (item.file == WheelFile && go.GetComponent<WheelSpin>() == null) SetUpWheel(scene, go, log);
        }
        FixNormalMaps(log);
        FixLighting(scene, log);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(log.ToString());
    }

    [MenuItem("Xưởng Gốm/Xếp mô hình vào scene")]
    public static void XepMoHinh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Xưởng Gốm", "Hãy tắt Play trước rồi bấm lại.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Xếp mô hình xưởng gốm");
        int undoGroup = Undo.GetCurrentGroup();

        var log = new StringBuilder("[XuongGom] Kết quả xếp mô hình:\n");
        GameObject house = null, yard = null, wheel = null;
        int placed = 0;

        foreach (Item item in Items)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + item.file);
            if (model == null)
            {
                log.AppendLine("  THIẾU " + ModelFolder + item.file);
                continue;
            }

            GameObject go = Place(item, model, scene, log);
            if (item.file == HouseFile) house = go;
            if (item.file == GroundFile) yard = go;
            if (item.file == WheelFile) wheel = go;
            placed++;
        }

        if (yard != null)
        {
            SetUpYardCollider(yard, log);
            CutGrass(yard, log);
            AllowTeleport(yard.transform.Find("SM_NenDat"), log);
        }
        if (house != null) AllowTeleport(house.transform.Find("SM_Nen"), log);

        if (wheel != null) SetUpWheel(scene, wheel, log);
        HangScoreBoard(scene, log);
        FixNormalMaps(log);
        FixLighting(scene, log);

        // Nền phẳng cũ hạ xuống dưới sân đất, chỉ còn là phần đất phía xa ngoài sân.
        GameObject plane = FindRoot(scene, "Plane");
        if (plane != null)
        {
            Undo.RecordObject(plane.transform, "Hạ nền phẳng");
            plane.transform.position = new Vector3(0f, -0.2f, 0f);
            plane.transform.localScale = new Vector3(4f, 1f, 4f);
            log.AppendLine("  nền Plane cũ: hạ xuống -0.2 và rộng 40 x 40 m");
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        if (house != null)
        {
            Selection.activeGameObject = house;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        }

        log.Append("  Xong " + placed + "/" + Items.Length + " mô hình.");
        Debug.Log(log.ToString());

        if (!Application.isBatchMode && EditorUtility.DisplayDialog("Xưởng Gốm",
                "Đã xếp " + placed + "/" + Items.Length + " mô hình.\nLưu scene Xuonggom luôn không?",
                "Lưu", "Chưa lưu"))
            EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Đặt một mô hình vào đúng chỗ trong bảng Items, chưa có trong scene thì thêm mới.</summary>
    static GameObject Place(Item item, GameObject model, Scene scene, StringBuilder log)
    {
        PrepareModel(ModelFolder + item.file, item.solid, log);

        GameObject go = FindInstance(scene, model);
        bool isNew = go == null;
        if (isNew)
        {
            go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            Undo.RegisterCreatedObjectUndo(go, "Thêm " + item.file);
        }
        else
        {
            Undo.SetTransformParent(go.transform, null, "Đưa ra gốc");
            Undo.RecordObject(go.transform, "Di chuyển " + item.file);
        }

        // Giữ góc xoay gốc của file FBX (có file là X = -90), rồi quay theo góc trong bảng.
        go.transform.SetPositionAndRotation(
            item.position, Quaternion.Euler(0f, item.yaw, 0f) * model.transform.rotation);
        go.transform.localScale = model.transform.localScale;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);

        foreach (Part part in Parts)
        {
            if (part.file != item.file) continue;
            Transform child = go.transform.Find(part.name), source = model.transform.Find(part.name);
            if (child == null || source == null)
            {
                log.AppendLine("  KHÔNG thấy " + part.name + " trong " + item.file);
                continue;
            }
            Undo.RecordObject(child, "Dời " + part.name);
            child.position = go.transform.TransformPoint(source.localPosition) + part.offset;
            if (part.turn != Vector3.zero) child.rotation = Quaternion.Euler(part.turn) * go.transform.rotation * source.localRotation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(child);
            if (part.hidden && isNew)
            {
                Undo.RecordObject(child.gameObject, "Tắt " + part.name);
                child.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            }
        }

        // Tường rào chặn người học đi khỏi mép sân. Tre và cau thì không cần va chạm.
        Transform fence = item.file == FenceFile ? go.transform.Find("SM_TuongRao") : null;
        if (fence != null && fence.GetComponent<Collider>() == null)
            Undo.AddComponent<MeshCollider>(fence.gameObject).sharedMesh = fence.GetComponent<MeshFilter>().sharedMesh;
        if (item.file == FenceFile || item.file == RackFile) ShowBothSidesOfLeaves(go);

        log.AppendLine("  " + (isNew ? "thêm mới " : "chỉnh lại ") + go.name + " tại " + item.position.ToString("F2"));
        return go;
    }

    /// <summary>Lá tre, lá cau, mái lá chỉ có một mặt nên nhìn từ phía kia sẽ biến mất. Dùng vật liệu vẽ cả hai mặt.</summary>
    static void ShowBothSidesOfLeaves(GameObject trees)
    {
        foreach (Renderer renderer in trees.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || (materials[i].name != "M_LaTre" && materials[i].name != "M_LaCau" && materials[i].name != "M_MaiLa")) continue;
                string path = "Assets/Materials/" + materials[i].name + "_HaiMat.mat";
                var leaf = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (leaf == null)
                {
                    leaf = new Material(materials[i]) { doubleSidedGI = true };
                    leaf.SetFloat("_Cull", (float)CullMode.Off);
                    AssetDatabase.CreateAsset(leaf, path);
                }
                materials[i] = leaf;
                changed = true;
            }
            if (!changed) continue;
            Undo.RecordObject(renderer, "Lá hai mặt");
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }

    /// <summary>Bật va chạm và gắn các ảnh nằm sẵn trong file FBX. Ảnh đã có trong Assets/Textures thì dùng lại.</summary>
    static void PrepareModel(string path, bool solid, StringBuilder log)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return;

        bool changed = false;
        if (solid && !importer.addCollider)
        {
            importer.addCollider = true;
            changed = true;
        }

        bool hasTextures = false;
        foreach (AssetImporter.SourceAssetIdentifier id in importer.GetExternalObjectMap().Keys)
            if (id.type == typeof(Texture2D)) hasTextures = true;

        if (!hasTextures)
        {
            string temp = "Temp/XuongGom_" + Path.GetFileNameWithoutExtension(path);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            if (importer.ExtractTextures(temp))
            {
                foreach (string file in Directory.GetFiles(temp))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    string target = TextureFolder + Path.GetFileName(file);
                    if (!File.Exists(target))
                    {
                        File.Copy(file, target);
                        AssetDatabase.ImportAsset(target);
                    }
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(target);
                    if (texture == null) continue;
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Texture2D), name), texture);
                    log.AppendLine("  " + Path.GetFileName(path) + ": gắn ảnh " + Path.GetFileName(target));
                    changed = true;
                }
            }
            Directory.Delete(temp, true);
        }

        if (changed) importer.SaveAndReimport();
    }

    /// <summary>Lắp script quay, điểm gắn đất và ổ giữ đất vào bàn xoay tay, rồi nối hai tay và khối đất vào bàn.</summary>
    static void SetUpWheel(Scene scene, GameObject wheel, StringBuilder log)
    {
        Transform platter = wheel.transform.Find("SM_MatXoay");
        if (platter == null)
        {
            log.AppendLine("  KHÔNG thấy SM_MatXoay trong " + WheelFile);
            return;
        }

        // Điểm gắn đất nằm giữa mặt xoay và là con của mặt xoay, nên đất quay cùng bàn.
        Transform anchor = platter.Find("ClayAttach");
        if (anchor == null)
        {
            var created = new GameObject("ClayAttach");
            Undo.RegisterCreatedObjectUndo(created, "Tạo điểm gắn đất");
            anchor = created.transform;
            Undo.SetTransformParent(anchor, platter, "Gắn vào mặt xoay");
        }
        float top = TopOf(platter);
        Undo.RecordObject(anchor, "Đặt điểm gắn đất");
        anchor.SetPositionAndRotation(new Vector3(platter.position.x, top, platter.position.z), Quaternion.identity);

        var spin = wheel.GetComponent<WheelSpin>();
        if (spin == null)
        {
            spin = Undo.AddComponent<WheelSpin>(wheel);
            spin.startOn = true;
        }
        Undo.RecordObject(spin, "Nối bàn xoay");
        spin.platter = platter;
        spin.clayAnchor = anchor;

        var zone = wheel.GetComponent<SphereCollider>();
        if (zone == null) zone = Undo.AddComponent<SphereCollider>(wheel);
        Undo.RecordObject(zone, "Vùng bắt đất");
        zone.isTrigger = true;
        zone.radius = 0.2f;
        zone.center = wheel.transform.InverseTransformPoint(anchor.position);

        var socket = wheel.GetComponent<XRSocketInteractor>();
        if (socket == null) socket = Undo.AddComponent<XRSocketInteractor>(wheel);
        Undo.RecordObject(socket, "Ổ giữ đất");
        socket.attachTransform = anchor;

        GameObject clay = FindRoot(scene, "Clay");
        if (clay != null)
        {
            Undo.RecordObject(clay.transform, "Đặt đất lên bàn");
            clay.transform.SetPositionAndRotation(anchor.position, Quaternion.identity);
            socket.startingSelectedInteractable = clay.GetComponent<XRGrabInteractable>();
        }

        int hands = 0;
        foreach (ClayHandSculptor hand in Object.FindObjectsByType<ClayHandSculptor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(hand, "Nối tay với bàn xoay");
            hand.wheel = spin;
            EditorUtility.SetDirty(hand);
            hands++;
        }
        log.AppendLine("  bàn xoay: đã lắp phần quay và ổ giữ đất, nối " + hands + " tay, mặt bàn cao " + top.ToString("F2") + " m");
    }

    /// <summary>Độ cao đỉnh mô hình, tính từ mesh vì Renderer.bounds có thể còn giữ vị trí cũ ngay sau khi dời.</summary>
    static float TopOf(Transform t)
    {
        Bounds b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
        float top = float.NegativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            top = Mathf.Max(top, t.TransformPoint(corner).y);
        }
        return top;
    }

    /// <summary>Treo bảng điểm lên tường bằng một tấm gỗ, thay vì để chữ lơ lửng trong không khí.</summary>
    static void HangScoreBoard(Scene scene, StringBuilder log)
    {
        GameObject text = FindRoot(scene, "bangdogiong");
        if (text == null) return;

        GameObject board = FindRoot(scene, "TamGoBangDiem");
        if (board == null)
        {
            board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "TamGoBangDiem";
            SceneManager.MoveGameObjectToScene(board, scene);
            Undo.RegisterCreatedObjectUndo(board, "Tạo tấm gỗ bảng điểm");
            var material = AssetDatabase.LoadAssetAtPath<Material>(BoardMaterial);
            if (material != null) board.GetComponent<Renderer>().sharedMaterial = material;
        }
        Undo.RecordObject(board.transform, "Treo tấm gỗ");
        board.transform.SetPositionAndRotation(BoardCenter, Quaternion.identity);
        board.transform.localScale = BoardSize;

        Undo.RecordObject(text.transform, "Treo bảng điểm");
        Vector3 front = BoardCenter + Vector3.back * (BoardSize.z / 2f + 0.005f);
        text.transform.rotation = Quaternion.identity;
        // Chữ TextMeshPro dùng RectTransform: X, Y được lưu ở anchoredPosition chứ không ở position.
        if (text.transform is RectTransform rect) rect.anchoredPosition3D = front;
        else text.transform.position = front;
        text.transform.localScale = Vector3.one * BoardTextScale;
        log.AppendLine("  bảng điểm: treo trên tường sau, phía trên kệ gỗ");
    }

    /// <summary>
    /// Bỏ ánh sáng còn sót của scene mẫu VR (trời và phản chiếu xanh, sương xám), thay bằng nắng ấm.
    /// Chỉ làm khi scene còn dùng dữ liệu ánh sáng mẫu, nên không ghi đè nếu sau này bạn tự chỉnh.
    /// </summary>
    static void FixLighting(Scene scene, StringBuilder log)
    {
        if (AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset) != TemplateLighting) return;
        Lightmapping.lightingDataAsset = null;

        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.92f, 0.91f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.88f, 0.86f, 0.82f);
        RenderSettings.ambientGroundColor = new Color(0.70f, 0.65f, 0.59f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;    // không hắt màu trời xanh lên đồ vật

        GameObject lighting = FindRoot(scene, "Lighting");
        if (lighting != null)
        {
            Transform probe = lighting.transform.Find("Reflection Probe");
            if (probe != null)
            {
                Undo.RecordObject(probe.gameObject, "Tắt phản chiếu xanh");
                probe.gameObject.SetActive(false);
            }

            Transform sun = lighting.transform.Find("Directional Light");
            Light light = sun != null ? sun.GetComponent<Light>() : null;
            if (light != null)
            {
                Undo.RecordObject(sun, "Đổi hướng nắng");
                Undo.RecordObject(light, "Chỉnh nắng");
                sun.rotation = Quaternion.Euler(42f, 325f, 0f);     // nắng chếch vào mặt trước để trống của xưởng
                light.color = new Color(1f, 0.93f, 0.82f);
                light.intensity = 0.8f;
                RenderSettings.sun = light;
            }
        }
        // Bóng đổ phải phủ hết chiều dài xưởng, nếu không nắng sẽ lọt xuyên mái vào trong nhà.
        SetShadowDistance("Performance URP Config", 16f);   // bản chạy trên kính
        SetShadowDistance("Quality URP Config", 25f);       // bản chạy trên máy tính

        log.AppendLine("  ánh sáng: bỏ ánh sáng xanh của scene mẫu, thay bằng nắng ấm");
    }

    static void SetShadowDistance(string assetName, float distance)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Project Configuration/" + assetName + ".asset");
        if (asset == null) return;
        var settings = new SerializedObject(asset);
        SerializedProperty property = settings.FindProperty("m_ShadowDistance");
        if (property == null || property.floatValue >= distance) return;
        property.floatValue = distance;
        settings.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    static void SetUpYardCollider(GameObject yard, StringBuilder log)
    {
        Transform soil = yard.transform.Find("SM_NenDat");
        if (soil == null || soil.GetComponent<Collider>() != null) return;
        Undo.AddComponent<MeshCollider>(soil.gameObject).sharedMesh = soil.GetComponent<MeshFilter>().sharedMesh;
        log.AppendLine("  sân đất: đã bật va chạm");
    }

    /// <summary>
    /// Tạo bản cỏ mới bỏ phần nằm dưới nhà và lò, để cỏ không đâm xuyên nền gạch. File FBX gốc giữ nguyên.
    /// Mỗi lá cỏ được thêm mặt sau, vì Unity chỉ vẽ một mặt nên nhìn từ phía kia lá sẽ biến mất.
    /// </summary>
    static void CutGrass(GameObject yard, StringBuilder log)
    {
        Transform grass = yard.transform.Find("SM_CoDai");
        MeshFilter filter = grass != null ? grass.GetComponent<MeshFilter>() : null;
        MeshFilter original = filter != null ? PrefabUtility.GetCorrespondingObjectFromSource(filter) : null;
        if (original == null || original.sharedMesh == null) return;

        Mesh cut = Object.Instantiate(original.sharedMesh);
        cut.name = "CoDai_DaCat";
        Vector3[] vertices = cut.vertices;
        int[] triangles = cut.triangles;
        var kept = new List<int>(triangles.Length * 2);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            if (InNoGrass(grass, vertices[a]) || InNoGrass(grass, vertices[b]) || InNoGrass(grass, vertices[c])) continue;
            kept.Add(a); kept.Add(b); kept.Add(c);
            kept.Add(a); kept.Add(c); kept.Add(b);
        }
        cut.triangles = kept.ToArray();
        cut.RecalculateBounds();

        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(CutGrassPath);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(cut, CutGrassPath);
            saved = cut;
        }
        else
        {
            EditorUtility.CopySerialized(cut, saved);
            Object.DestroyImmediate(cut);
        }
        AssetDatabase.SaveAssetIfDirty(saved);

        Undo.RecordObject(filter, "Cắt cỏ");
        filter.sharedMesh = saved;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        log.AppendLine("  cỏ: đã cắt " + (triangles.Length / 3 - kept.Count / 6) + "/" + triangles.Length / 3 + " mặt nằm dưới nhà và lò");
    }

    static bool InNoGrass(Transform grass, Vector3 localPoint)
    {
        Vector3 p = grass.TransformPoint(localPoint);
        foreach (Rect area in NoGrass)
            if (area.Contains(new Vector2(p.x, p.z))) return true;
        return false;
    }

    static void FixNormalMaps(StringBuilder log)
    {
        foreach (string path in NormalMaps)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null || importer.textureType == TextureImporterType.NormalMap) continue;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
            log.AppendLine("  " + Path.GetFileName(path) + ": đã đổi sang Normal map");
        }
    }

    static void AllowTeleport(Transform floor, StringBuilder log)
    {
        if (floor == null) return;
        int mask = InteractionLayerMask.GetMask("Teleport");
        if (mask == 0)
        {
            log.AppendLine("  KHÔNG thấy lớp tương tác Teleport, bỏ qua dịch chuyển trên " + floor.name);
            return;
        }
        var area = floor.GetComponent<TeleportationArea>();
        if (area == null) area = Undo.AddComponent<TeleportationArea>(floor.gameObject);
        area.interactionLayers = mask;
        log.AppendLine("  " + floor.name + ": cho phép dịch chuyển");
    }

    static GameObject FindInstance(Scene scene, GameObject model)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == model)
                    return t.gameObject;
        return null;
    }

    static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
