using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using TMPro;

/// <summary>
/// Gắn lên cùng object với ClayLathe (Clay).
/// Vẽ đường viền dáng mẫu quanh khối đất bằng các vòng tròn mỏng.
/// Mỗi vòng đổi màu theo độ khớp của tầng đó: xanh = khớp, đỏ = còn lệch, trắng = vòng đang chọn.
/// Đặt đất lên bàn xoay thì hiện 3 phiếu (ảnh hiện vật thật) để người chơi tự chọn mẫu.
/// Đồng thời tính "độ giống" (%) và hiện lên bảng chữ.
/// </summary>
[RequireComponent(typeof(ClayLathe))]
public class ClayShapeGuide : MonoBehaviour
{
    // 3 phiếu theo 3 hiện vật thật (ảnh phạm vi công cộng). Dáng đo từ ảnh hiện vật.
    public enum Order { ChumMauDon, BinhSongNuoc, ThapHoaNau, NgauNhien }

    // 24 bán kính (đáy -> miệng) chia cho bán kính lớn nhất, và tỉ lệ cao / rộng của hiện vật
    static readonly float[] DangChum = { 0.46f, 0.50f, 0.54f, 0.59f, 0.66f, 0.71f, 0.77f, 0.82f, 0.86f, 0.92f, 0.95f, 0.97f, 0.98f, 1.00f, 0.99f, 0.99f, 0.97f, 0.94f, 0.90f, 0.83f, 0.75f, 0.64f, 0.53f, 0.50f };
    static readonly float[] DangBinh = { 0.50f, 0.53f, 0.58f, 0.73f, 0.88f, 0.96f, 1.00f, 0.99f, 0.92f, 0.82f, 0.72f, 0.61f, 0.49f, 0.38f, 0.30f, 0.25f, 0.20f, 0.18f, 0.17f, 0.17f, 0.20f, 0.26f, 0.38f, 0.46f };
    static readonly float[] DangThap = { 0.84f, 0.85f, 0.85f, 0.84f, 0.86f, 0.89f, 0.92f, 0.94f, 0.95f, 0.97f, 0.98f, 0.99f, 1.00f, 1.00f, 0.99f, 0.98f, 0.99f, 0.99f, 0.99f, 0.98f, 0.97f, 0.92f, 0.86f, 0.84f };
    static readonly float[] CaoTrenRong = { 1.15f, 2.10f, 1.18f };   // chiều cao / đường kính lớn nhất
    static readonly string[] TenPhieu = { "Chum mẫu đơn", "Bình sóng nước", "Thạp hoa nâu" };
    static readonly string[] HienVat = {
        "Chum vẽ mẫu đơn, cánh sen · thế kỷ 14 · Bảo tàng Cleveland",
        "Bình ngọc hồ xuân vẽ sóng nước · thế kỷ 14 · The Met",
        "Thạp hoa nâu, chim và lá · khoảng thế kỷ 13 · The Met" };

    [Header("Phiếu đặt hàng")]
    public Order order = Order.NgauNhien;

    [Header("Sai số (mét)")]
    [Tooltip("Lệch không quá mức này thì tầng được tính là khớp (0,005 m = 0,5 cm)")]
    public float matchTolerance = 0.005f;
    [Tooltip("Lệch không quá mức này thì tầng là gần khớp (màu vàng)")]
    public float nearTolerance = 0.015f;

    [Header("Hiển thị")]
    [Tooltip("Vẽ 1 vòng cho mỗi bao nhiêu tầng (2 = vẽ 12 vòng cho 24 tầng)")]
    [Range(1, 4)] public int showEvery = 2;
    public float lineWidth = 0.0025f;
    [Tooltip("Vẽ 1 vòng mẫu cho mỗi bao nhiêu tầng (3 = 8 vòng: thưa, dễ nhìn)")]
    [Range(1, 6)] public int buocVong = 3;
    [Tooltip("Độ dày vòng mẫu (mét)")]
    public float doDayVong = 0.0035f;
    [Tooltip("Màu vòng mẫu chưa khớp (đỏ)")]
    public Color mauVong = new Color(0.95f, 0.25f, 0.2f, 1f);
    [Tooltip("Màu vòng mẫu đã khớp (xanh lá)")]
    public Color mauKhop = new Color(0.3f, 0.85f, 0.35f, 1f);
    [Tooltip("Màu vòng đang chọn để vuốt (trắng)")]
    public Color mauChon = Color.white;
    [Tooltip("Vẽ vòng mẫu đè lên khối đất: vòng nằm bên trong đất (đất to hơn mẫu) vẫn nhìn thấy")]
    public bool vongNoiTren = true;
    /// <summary>Tầng đang chọn để vuốt (ClayKeySculpt đặt), -1 = không chọn.</summary>
    [System.NonSerialized] public int VongDangChon = -1;
    [Tooltip("Vật liệu cho các vòng. Để trống thì tự tạo vật liệu Unlit")]
    public Material lineMaterial;
    [Tooltip("Chữ 3D (TextMeshPro) đặt cạnh bàn để hiện độ giống")]
    public TMP_Text scoreText;
    [Tooltip("Mức độ giống để coi là đạt")]
    [Range(0f, 100f)] public float passPercent = 60f;

    public float[] target;              // 24 bán kính mẫu (mét)
    public float Percent { get; private set; }
    public int MatchedRings { get; private set; }
    /// <summary>Gợi ý vùng cần sửa (đáy / thân / miệng, bóp vào hay kéo ra).</summary>
    public string Hint { get; private set; } = "";
    public string OrderName => TenPhieu[Mathf.Clamp((int)order, 0, 2)];
    /// <summary>Tên đầy đủ, niên đại và nơi lưu giữ của hiện vật gốc.</summary>
    public string OrderSource => HienVat[Mathf.Clamp((int)order, 0, 2)];

    static readonly Color Green = new Color(0.39f, 0.6f, 0.13f);
    static readonly Color Yellow = new Color(0.94f, 0.62f, 0.15f);
    static readonly Color Red = new Color(0.89f, 0.29f, 0.29f);

    ClayLathe clay;
    [Tooltip("Hiện các vòng mẫu màu quanh đất. NoiLuong tắt đi khi đất chưa nằm trên bàn xoay.")]
    public bool hienVong = true;

    [Header("Chữ hướng dẫn khi ngồi vuốt")]
    [Tooltip("Đưa bảng điểm về ngay sau khối đất, ngang tầm mắt người ngồi: vừa nhìn đất vừa đọc được chữ")]
    public bool chuGanBan = true;
    [Tooltip("Chữ đặt sau tâm khối đất bao nhiêu mét (phía bên kia so với người chơi)")]
    public float chuCachTam = 0.28f;
    [Tooltip("Chữ cao hơn miệng khối đất bao nhiêu mét")]
    public float chuTrenMieng = 0.08f;
    [Tooltip("Cỡ chữ (TextMeshPro trong không gian)")]
    public float coChuBang = 0.22f;
    [Tooltip("Đứng xa khối đất quá bao nhiêu mét thì ẩn bảng hướng dẫn vuốt (đỡ rối khi làm việc khác)")]
    public float anBangKhiXa = 2.2f;
    [Tooltip("Bảng chữ cách mắt bao nhiêu mét. Bảng luôn nổi phía trên khối đất trong tầm nhìn")]
    public float chuCachMat = 0.7f;
    [Tooltip("Bảng chữ cao hơn hướng nhìn vào khối đất bao nhiêu độ")]
    public float bangCaoHonDo = 26f;
    [Tooltip("Ẩn các chữ chú thích nút trên tay cầm (Move, Grab, UI Press...) cho đỡ rối")]
    public bool anChuTayCam = true;
    Transform nenChu;
    TextMeshPro[] soVong;
    bool daCatBang, daGhiChoKhoa;
    Vector3 viTriKhoa;
    public enum CheDoPhim { TuDong, LuonHienPhim, LuonHienNutTayCam }
    [Tooltip("Tự động: đeo kính thì ghi nút tay cầm, thử trên máy tính thì ghi phím. Chọn tay nếu máy nhận sai")]
    public CheDoPhim cheDoPhim = CheDoPhim.TuDong;
    [HideInInspector] public bool hienPhim = true;      // tự tính mỗi khung hình theo Che Do Phim
    bool dichChu;
    WheelSpin banXoay;

    [Tooltip("Phần đất dư so với dáng mẫu (0,2 = dư 20%). Người chơi phải cắt bớt đất thừa ra tấm bạt. Đặt 0 để tắt.")]
    [Range(0f, 0.5f)] public float phanDatThua = 0f;
    /// <summary>Lượng đất mà dáng mẫu cần.</summary>
    public float TheTichMau { get; private set; }
    /// <summary>Đất trên bàn còn dư (quá 5%) so với dáng mẫu.</summary>
    public bool DatThua => clay != null && TheTichMau > 0f && clay.TheTich > TheTichMau * 1.05f;

    LineRenderer[] lines;
    Material[] mats;
    const int CirclePoints = 48;

    void Awake()
    {
        // báo sớm cho ChuDeDoc biết bảng điểm do script này tự đặt chỗ; cất đi tới khi đất lên bàn
        if (chuGanBan && scoreText != null && scoreText is TextMeshPro)
        {
            ChuDeDoc.chiLamDep.Add(scoreText);
            scoreText.gameObject.SetActive(false);
        }
    }

    [Header("Chọn phiếu")]
    [Tooltip("Order = Ngau Nhien thì cho người chơi tự chọn 1 trong 3 phiếu (có ảnh hiện vật) khi đặt đất lên bàn xoay")]
    public bool nguoiChoiChon = true;
    [Tooltip("Phiếu cách mắt bao nhiêu mét")]
    public float pheuCachMat = 0.65f;
    [Tooltip("Phiếu đi theo người chơi: luôn ở trước mặt, theo hướng nhìn và độ cao đầu (đứng hay ngồi, đi bằng phím hay đi thật)")]
    public bool phieuTheoNguoi = true;
    [Tooltip("Phiếu thấp hơn tầm mắt bao nhiêu mét")]
    public float phieuDuoiMat = 0.12f;
    [Tooltip("Cỡ bộ phiếu khi đi theo người")]
    public float coPhieuTheoNguoi = 0.6f;
    [Tooltip("(Chỉ dùng khi tắt Phieu Theo Nguoi) Phiếu đi theo tay trái")]
    public bool phieuTheoTay = false;
    [Tooltip("Phiếu nổi cao hơn tay bao nhiêu mét")]
    public float phieuTrenTay = 0.14f;
    [Tooltip("Cỡ bộ phiếu khi đi theo tay")]
    public float coPhieuTheoTay = 0.6f;
    Transform boPhieu, tayTrai;
    /// <summary>Đã có mẫu để vuốt chưa.</summary>
    public bool DaChonPhieu { get; private set; }
    static readonly string[] AnhPhieu = { "PhieuMau/chum", "PhieuMau/binh", "PhieuMau/thap" };
    static readonly string[] NienDai = { "Thế kỷ 14 · Bảo tàng Cleveland", "Thế kỷ 14 · Bảo tàng The Met", "Khoảng thế kỷ 13 · The Met" };
    GameObject[] thePhieu;

    void Start()
    {
        clay = GetComponent<ClayLathe>();
        if (!(nguoiChoiChon && order == Order.NgauNhien))
        {
            if (order == Order.NgauNhien) order = (Order)Random.Range(0, 3);
            BuildTarget();
            BuildLines();
            DaChonPhieu = true;
        }
        banXoay = FindAnyObjectByType<WheelSpin>();
        DatChuGanBan();
    }

    /// <summary>Tách bảng điểm khỏi tấm bảng trên tường, đổi cỡ cho hợp đọc gần (khoảng 0,6 m).</summary>
    void DatChuGanBan()
    {
        if (anChuTayCam) AnChuTayCam();
        if (!chuGanBan || scoreText == null || !(scoreText is TextMeshPro)) return;
        scoreText.transform.SetParent(null, true);
        scoreText.transform.localScale = Vector3.one;
        scoreText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        scoreText.rectTransform.sizeDelta = new Vector2(0.6f, 0.4f);
        scoreText.fontSize = coChuBang;
        scoreText.alignment = TextAlignmentOptions.Center;
        scoreText.textWrappingMode = TextWrappingModes.Normal;
        scoreText.lineSpacing = 8f;                        // các dòng cách nhau rõ ràng, không chồng lên nhau
        scoreText.isOverlay = true;                        // vẽ đè: khối đất, tay cầm ở gần không che mất chữ
        ChuDeDoc.chiLamDep.Add(scoreText);
        ChuDeDoc.LamDep(scoreText);
        TaoNenChu();
        dichChu = true;
    }

    /// <summary>Tấm nền tối mờ phía sau chữ: chữ nổi rõ trên mọi nền (gạch, tường, tay cầm).</summary>
    void TaoNenChu()
    {
        var sh = Shader.Find("UI/Default");                // cho phép vẽ đè lên mọi vật
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) return;
        var nen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        nen.name = "NenChuVuotGom";
        Destroy(nen.GetComponent<Collider>());
        var m = new Material(sh);
        m.SetFloat("_Surface", 1f);                        // trong suốt
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
        m.renderQueue = 3990;                              // vẽ trước chữ, sau mọi vật
        Color mau = new Color(0.06f, 0.05f, 0.04f, 0.75f);
        m.SetColor("_BaseColor", mau);
        m.color = mau;
        var ve = nen.GetComponent<Renderer>();
        ve.sharedMaterial = m;
        ve.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        nenChu = nen.transform;
        nenChu.SetParent(scoreText.transform, false);
    }

    /// <summary>Tắt các chữ chú thích nút trên tay cầm của mẫu XR (Move, Grab, UI Press...).</summary>
    static void AnChuTayCam()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t != null && t.name.Contains("Callout")) t.gameObject.SetActive(false);
    }

    /// <summary>
    /// Bảng chữ luôn cách mắt một khoảng cố định, nổi phía trên khối đất trong tầm nhìn,
    /// đi theo đầu một cách mượt (không giật). Đứng hay ngồi, gần hay xa cũng đọc được.
    /// </summary>
    void LateUpdate()
    {
        if (!dichChu || scoreText == null || clay == null) return;
        Camera mat = Camera.main;
        if (mat == null) return;
        bool gan = Vector3.Distance(mat.transform.position, clay.transform.position) < anBangKhiXa;
        // xong vuốt: bảng chỉ còn hiện khi bình vẫn nằm trên bàn xoay; nhấc bình đi là cất hẳn
        if (clay.locked)
        {
            if (!daGhiChoKhoa) { viTriKhoa = clay.transform.position; daGhiChoKhoa = true; }
            if ((clay.transform.position - viTriKhoa).sqrMagnitude > 0.04f || !gan) daCatBang = true;
        }
        bool hien = (hienVong && gan) || (clay.locked && gan && !daCatBang);
        if (scoreText.gameObject.activeSelf != hien) scoreText.gameObject.SetActive(hien);
        if (!hien) return;

        Vector3 viTriMat = mat.transform.position;
        Vector3 dinhDat = clay.transform.position + Vector3.up * clay.height;
        Vector3 huong = (dinhDat - viTriMat).normalized;
        Vector3 phai = Vector3.Cross(Vector3.up, huong);
        if (phai.sqrMagnitude < 0.0001f) phai = mat.transform.right;
        huong = Quaternion.AngleAxis(-bangCaoHonDo, phai.normalized) * huong;   // ngẩng lên một chút: bảng nằm trên khối đất
        Vector3 den = viTriMat + huong * chuCachMat;

        Transform t = scoreText.transform;
        float muot = 1f - Mathf.Exp(-6f * Time.deltaTime);
        t.position = (t.position - den).sqrMagnitude > 1f ? den : Vector3.Lerp(t.position, den, muot);
        t.rotation = Quaternion.LookRotation(t.position - viTriMat);

        if (nenChu != null)
        {
            scoreText.ForceMeshUpdate();
            Bounds b = scoreText.textBounds;
            nenChu.localPosition = new Vector3(b.center.x, b.center.y, 0.005f);
            nenChu.localScale = new Vector3(b.size.x + 0.06f, b.size.y + 0.05f, 1f);
        }
    }

    /// <summary>
    /// Tạo 24 bán kính mẫu theo dáng hiện vật. Kích thước được chọn sao cho thể tích đất hiện có
    /// vừa đủ để vuốt ra đúng tỉ lệ cao / rộng của hiện vật (đất giữ thể tích khi vuốt).
    /// </summary>
    void BuildTarget()
    {
        int n = clay.rings;
        int k = Mathf.Clamp((int)order, 0, 2);
        float[] dang = k == 0 ? DangChum : k == 1 ? DangBinh : DangThap;

        // thể tích hiện có (cùng cách tính với ClayLathe: chiều cao x trung bình r²)
        float r2 = 0f; foreach (float r in clay.radii) r2 += r * r; r2 /= clay.radii.Length;
        float theTich = clay.height * r2 / (1f + phanDatThua);   // dáng mẫu cần ít đất hơn lượng đang có
        TheTichMau = theTich;
        float p2 = 0f; foreach (float d in dang) p2 += d * d; p2 /= dang.Length;
        float tiLeCao = 2f * CaoTrenRong[k];                       // chiều cao / bán kính lớn nhất
        float s = Mathf.Pow(theTich / (tiLeCao * p2), 1f / 3f);   // bán kính lớn nhất của dáng mẫu (mét)

        CaoMau = tiLeCao * s;                                       // chiều cao bình mẫu (mét), đúng tỉ lệ hiện vật
        // nới giới hạn của khối đất để dáng mẫu luôn vuốt tới được (không bị chặn chiều cao / bề ngang)
        clay.maxHeight = Mathf.Max(clay.maxHeight, CaoMau * 1.15f);
        float lonNhatMau = 0f; foreach (float d in dang) lonNhatMau = Mathf.Max(lonNhatMau, d);
        clay.maxRadius = Mathf.Max(clay.maxRadius, s * lonNhatMau * 1.1f);

        target = new float[n];
        float nhoNhat = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1) * (dang.Length - 1);
            int a = Mathf.FloorToInt(t), b = Mathf.Min(a + 1, dang.Length - 1);
            float f = Mathf.Lerp(dang[a], dang[b], t - a);
            target[i] = s * f;
            nhoNhat = Mathf.Min(nhoNhat, target[i]);
        }
        // chiều cao mẫu tính đúng như cách khối đất tự tính (thể tích / trung bình r²):
        // vuốt khớp hết các vòng thì chiều cao cũng tự khớp
        float t2 = 0f; foreach (float r in target) t2 += r * r; t2 /= n;
        if (t2 > 0f) CaoMau = theTich / t2;
        if (caoGocMin < 0f) { caoGocMin = clay.minHeight; caoGocMax = clay.maxHeight; }
        clay.maxHeight = Mathf.Max(clay.maxHeight, CaoMau * 1.15f);
        if (daKhoaCao) KhoaCao();
        // cổ bình sóng nước rất thon: cho đất được bóp nhỏ hơn mức mặc định
        clay.minRadius = Mathf.Min(clay.minRadius, nhoNhat * 0.8f);
    }

    void LamLaiMau()
    {
        BuildTarget();
        if (lines == null) return;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] == null) continue;
            for (int k = 0; k < CirclePoints; k++)
            {
                float a = k / (float)CirclePoints * Mathf.PI * 2f;
                lines[i].SetPosition(k, new Vector3(Mathf.Cos(a) * target[i], 0f, Mathf.Sin(a) * target[i]));
            }
        }
    }

    void BuildLines()
    {
        int n = clay.rings;
        lines = new LineRenderer[n];
        mats = new Material[n];
        soVong = new TextMeshPro[n];
        // vẽ đè lên đất: dùng shader UI/Default (có sẵn, cho phép tắt kiểm tra chiều sâu); không có thì dùng Unlit của URP
        Shader shVong = vongNoiTren ? Shader.Find("UI/Default") : null;
        if (shVong == null) shVong = Shader.Find("Universal Render Pipeline/Unlit");
        var baseMat = lineMaterial != null ? lineMaterial : new Material(shVong);
        for (int i = 0; i < n; i += Mathf.Max(1, buocVong))
        {
            var go = new GameObject("GuideRing_" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = CirclePoints;
            lr.widthMultiplier = doDayVong;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            mats[i] = new Material(baseMat);
            if (vongNoiTren)
            {
                // không bị khối đất che: vòng nằm bên trong đất vẫn nhìn thấy
                mats[i].SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
                mats[i].SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                mats[i].renderQueue = 3100;
            }
            lr.sharedMaterial = mats[i];
            go.transform.localPosition = new Vector3(0f, (float)i / (n - 1) * clay.height, 0f);
            for (int k = 0; k < CirclePoints; k++)
            {
                float a = k / (float)CirclePoints * Mathf.PI * 2f;
                lr.SetPosition(k, new Vector3(Mathf.Cos(a) * target[i], 0f, Mathf.Sin(a) * target[i]));
            }
            lines[i] = lr;

            // số thứ tự vòng (1 = dưới cùng), để hướng dẫn nói đúng "vòng 3", "vòng 5"...
            var so = new GameObject("SoVong_" + i).AddComponent<TextMeshPro>();
            so.transform.SetParent(transform, false);
            so.rectTransform.sizeDelta = new Vector2(0.08f, 0.05f);
            so.fontSize = 0.14f;
            so.alignment = TextAlignmentOptions.Center;
            so.text = (i / Mathf.Max(1, buocVong) + 1).ToString();
            ChuDeDoc.chiLamDep.Add(so);
            ChuDeDoc.LamDep(so);
            soVong[i] = so;
        }
    }

    /// <summary>Số thứ tự hiển thị của vòng mẫu ở tầng i (1 = vòng dưới cùng).</summary>
    int SoCuaVong(int i) => i / Mathf.Max(1, buocVong) + 1;

    // ---------- Chọn phiếu ----------

    void ChoChonPhieu()
    {
        if (!hienVong || clay.locked) { HienPhieu(false); return; }   // đất chưa lên bàn: chưa chọn
        if (thePhieu == null) TaoPhieu(); else HienPhieu(true);
        DatPhieu();

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[Key.Digit1].wasPressedThisFrame) { ChonPhieu(0); return; }
            if (kb[Key.Digit2].wasPressedThisFrame) { ChonPhieu(1); return; }
            if (kb[Key.Digit3].wasPressedThisFrame) { ChonPhieu(2); return; }
        }
        if (scoreText != null)
        {
            scoreText.color = Color.white;
            scoreText.text = "<b>Chọn một phiếu mẫu</b>\n<color=#FFD966>Trỏ tia vào phiếu rồi bấm nút cầm</color>"
                           + (hienPhim ? "\n<size=60%><color=#BBBBBB>hoặc phím 1 · 2 · 3</color></size>" : "");
        }
    }

    /// <summary>Tìm tay cầm trái (tia / tay ảo bên trái) để phiếu đi theo.</summary>
    static Transform TimTayTrai()
    {
        foreach (var it in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsSortMode.None))
            if (it.handedness == UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left) return it.transform;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.Contains("Left") && (t.name.Contains("Controller") || t.name.Contains("Hand"))) return t;
        return null;
    }

    /// <summary>Mỗi khung hình: bộ phiếu nổi phía trên tay trái (hoặc trước mặt), quay về phía mắt, đi theo mượt.</summary>
    void DatPhieu()
    {
        if (boPhieu == null) return;
        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 viTriMat = mat.transform.position;
        Vector3 den;
        float co;
        if (phieuTheoNguoi)
        {
            // trước mặt theo hướng nhìn ngang (cúi xuống nhìn đất thì phiếu không chui xuống sàn), ngay dưới tầm mắt
            Vector3 truoc = mat.transform.forward; truoc.y = 0f;
            if (truoc.sqrMagnitude < 0.0001f) truoc = mat.transform.up; truoc.y = 0f;
            den = viTriMat + truoc.normalized * pheuCachMat + Vector3.up * -phieuDuoiMat;
            co = coPhieuTheoNguoi;
        }
        else if (phieuTheoTay && tayTrai != null)
        {
            den = tayTrai.position + Vector3.up * phieuTrenTay;
            co = coPhieuTheoTay;
        }
        else
        {
            Vector3 truoc = mat.transform.forward; truoc.y = 0f;
            if (truoc.sqrMagnitude < 0.0001f) truoc = Vector3.forward;
            den = viTriMat + truoc.normalized * pheuCachMat + Vector3.up * -0.1f;
            co = 1f;
        }
        float muot = 1f - Mathf.Exp(-12f * Time.deltaTime);
        boPhieu.position = (boPhieu.position - den).sqrMagnitude > 4f ? den : Vector3.Lerp(boPhieu.position, den, muot);
        boPhieu.rotation = Quaternion.LookRotation(boPhieu.position - viTriMat);
        boPhieu.localScale = Vector3.one * co;
    }

    void HienPhieu(bool hien)
    {
        if (thePhieu == null) return;
        foreach (var t in thePhieu) if (t != null && t.activeSelf != hien) t.SetActive(hien);
    }

    public void ChonPhieu(int i)
    {
        if (DaChonPhieu) return;
        order = (Order)Mathf.Clamp(i, 0, 2);
        BuildTarget();
        BuildLines();
        DaChonPhieu = true;
        // tắt ngay rồi xoá sau 1 giây: để tay cầm buông phiếu xong xuôi, khỏi báo lỗi "object has been destroyed"
        if (thePhieu != null) foreach (var t in thePhieu) if (t != null) { t.SetActive(false); Destroy(t, 1f); }
        thePhieu = null;
        Debug.Log("[Vuốt gốm] Người chơi chọn phiếu: " + OrderName);
    }

    /// <summary>3 tấm phiếu xếp vòng cung trước mặt, phía trên khối đất: ảnh hiện vật thật + tên + niên đại, bảo tàng.</summary>
    void TaoPhieu()
    {
        if (Camera.main == null) return;
        thePhieu = new GameObject[4];
        boPhieu = new GameObject("BoPhieuMau").transform;              // 3 phiếu xếp hàng ngang trong một bộ, bộ này đi theo tay
        thePhieu[3] = boPhieu.gameObject;
        if (!phieuTheoNguoi && phieuTheoTay) tayTrai = TimTayTrai();
        for (int i = 0; i < 3; i++)
        {
            var goc = new GameObject("PhieuMau_" + (i + 1));
            goc.transform.SetParent(boPhieu, false);
            goc.transform.localPosition = new Vector3((i - 1) * 0.33f, 0f, 0f);
            thePhieu[i] = goc;

            TaoTam(goc.transform, "Nen", new Vector3(0f, 0f, 0.004f), new Vector2(0.3f, 0.44f), null, new Color(0.08f, 0.06f, 0.05f));
            Texture anh = Resources.Load<Texture2D>(AnhPhieu[i]);
            if (anh == null) anh = VeDang(i);                                // chưa có ảnh: tự vẽ dáng bình
            TaoTam(goc.transform, "Anh", new Vector3(0f, 0.06f, 0f), new Vector2(0.256f, 0.32f), anh, Color.white);

            var chu = new GameObject("Chu").AddComponent<TextMeshPro>();
            chu.transform.SetParent(goc.transform, false);
            chu.transform.localPosition = new Vector3(0f, -0.155f, -0.002f);
            chu.rectTransform.sizeDelta = new Vector2(0.29f, 0.11f);
            chu.fontSize = 0.26f;
            chu.alignment = TextAlignmentOptions.Center;
            chu.textWrappingMode = TextWrappingModes.Normal;
            chu.text = $"<b>{i + 1}. {TenPhieu[i]}</b>\n<size=70%><color=#EEEEEE>{NienDai[i]}</color></size>";
            ChuDeDoc.chiLamDep.Add(chu);
            ChuDeDoc.LamDep(chu);

            // trỏ tia + bấm nút cầm để chọn
            var vo = goc.AddComponent<BoxCollider>();
            vo.size = new Vector3(0.3f, 0.44f, 0.02f);
            var bam = goc.AddComponent<XRSimpleInteractable>();
            int so = i;
            bam.selectEntered.AddListener(_ => ChonPhieu(so));
            bam.hoverEntered.AddListener(_ => { if (goc != null) goc.transform.localScale = Vector3.one * 1.12f; });
            bam.hoverExited.AddListener(_ => { if (goc != null) goc.transform.localScale = Vector3.one; });   // phiếu đã bị xoá thì thôi
        }
    }

    static void TaoTam(Transform cha, string ten, Vector3 viTri, Vector2 co, Texture anh, Color mau)
    {
        var tam = GameObject.CreatePrimitive(PrimitiveType.Quad);
        tam.name = ten;
        Destroy(tam.GetComponent<Collider>());
        tam.transform.SetParent(cha, false);
        tam.transform.localPosition = viTri;
        tam.transform.localScale = new Vector3(co.x, co.y, 1f);
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(sh != null ? sh : Shader.Find("Unlit/Texture"));
        if (anh != null) { m.SetTexture("_BaseMap", anh); m.mainTexture = anh; }
        m.SetColor("_BaseColor", mau);
        m.color = mau;
        var ve = tam.GetComponent<Renderer>();
        ve.sharedMaterial = m;
        ve.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Không có ảnh hiện vật thì vẽ bóng dáng bình (theo đúng dáng mẫu) lên nền tối.</summary>
    static Texture2D VeDang(int k)
    {
        float[] dang = k == 0 ? DangChum : k == 1 ? DangBinh : DangThap;
        const int W = 160, H = 200;
        var tex = new Texture2D(W, H);
        float cao = H * 0.86f, rong = cao / CaoTrenRong[k] * 0.5f;   // bán kính lớn nhất (điểm ảnh)
        if (rong > W * 0.45f) { rong = W * 0.45f; cao = rong * 2f * CaoTrenRong[k]; }
        float day = (H - cao) * 0.5f;
        for (int y = 0; y < H; y++)
        {
            float t = (y - day) / cao;
            float r = -1f;
            if (t >= 0f && t <= 1f)
            {
                float f = t * (dang.Length - 1); int a = Mathf.FloorToInt(f), b = Mathf.Min(a + 1, dang.Length - 1);
                r = Mathf.Lerp(dang[a], dang[b], f - a) * rong;
            }
            for (int x = 0; x < W; x++)
                tex.SetPixel(x, y, Mathf.Abs(x - W * 0.5f) <= r ? new Color(0.85f, 0.78f, 0.66f) : new Color(0.15f, 0.13f, 0.12f));
        }
        tex.Apply();
        return tex;
    }

    void Update()
    {
        hienPhim = cheDoPhim == CheDoPhim.LuonHienPhim || (cheDoPhim == CheDoPhim.TuDong && ThietBi.HienPhim);
        if (clay == null) return;
        if (!DaChonPhieu) { ChoChonPhieu(); return; }
        if (target == null) return;
        // đất bị hụt (ấn mạnh văng bớt, cắt K...): tính lại dáng mẫu theo lượng đất còn lại,
        // để vẫn vuốt được đúng CẢ bề ngang lẫn chiều cao
        if (!clay.locked && TheTichMau > 0f && clay.TheTich < TheTichMau * 0.97f) LamLaiMau();
        // đạt chiều cao lần đầu: từ đó giữ chiều cao luôn đạt, chỉ còn chỉnh bề ngang từng vòng
        if (!clay.locked && !daKhoaCao && CaoMau > 0f && CaoKhop) KhoaCao();
        int n = clay.rings, matched = 0, soVongVe = 0;
        Camera matNhin = Camera.main;
        Vector3 phaiCuc = matNhin != null ? transform.InverseTransformDirection(matNhin.transform.right) : Vector3.right;
        phaiCuc.y = 0f; phaiCuc = phaiCuc.sqrMagnitude > 0.0001f ? phaiCuc.normalized : Vector3.right;
        for (int i = 0; i < n; i++)
        {
            float diff = Mathf.Abs(clay.radii[i] - target[i]);    // độ lệch của tầng i
            if (lines[i] != null)
            {
                soVongVe++;
                if (diff <= matchTolerance) matched++;              // độ giống tính theo đúng các vòng người chơi nhìn thấy
                if (soVong[i] != null)
                {
                    bool hienSo = hienVong && !clay.locked;
                    if (soVong[i].gameObject.activeSelf != hienSo) soVong[i].gameObject.SetActive(hienSo);
                    float y = (float)i / (n - 1) * clay.height;
                    float rr = Mathf.Max(target[i], clay.radii[i]) + 0.03f;   // bên phải khối đất (nhìn từ người chơi)
                    soVong[i].transform.localPosition = phaiCuc * rr + Vector3.up * y;
                    if (matNhin != null) soVong[i].transform.rotation = Quaternion.LookRotation(soVong[i].transform.position - matNhin.transform.position);
                    bool chonSo = i == VongDangChon;
                    soVong[i].color = chonSo ? mauChon : (diff <= matchTolerance ? mauKhop : mauVong);
                    soVong[i].fontSize = chonSo ? 0.2f : 0.14f;
                }
                bool chon = i == VongDangChon;
                mats[i].color = chon ? mauChon : (diff <= matchTolerance ? mauKhop : mauVong);   // trắng = đang chọn, xanh = khớp, đỏ = chưa
                lines[i].widthMultiplier = chon ? doDayVong * 1.8f : doDayVong;
                lines[i].enabled = hienVong && !clay.locked;                  // khoá dáng thì ẩn viền mẫu
                // đất cao lên hoặc thấp xuống khi vuốt, nên vòng mẫu đi theo đúng tầng của nó
                lines[i].transform.localPosition = new Vector3(0f, (float)i / (n - 1) * clay.height, 0f);
            }
        }
        MatchedRings = matched;
        Percent = matched * 100f / Mathf.Max(1, soVongVe);
        Hint = BuildHint();

        if (scoreText != null)
        {
            if (clay.locked)
            {
                scoreText.text = $"<b>{OrderName}</b>\n<color=#7CF08A>Hoàn thành: {Mathf.RoundToInt(Percent)}%</color>";
                scoreText.color = Color.white;
            }
            else
            {
                bool dat = Percent >= passPercent;
                string mauPhan = dat ? "#7CF08A" : "#FFFFFF";
                scoreText.text = $"<b>{OrderName}</b>\n"
                               + $"<color={mauPhan}>Giống mẫu: <b>{Mathf.RoundToInt(Percent)}%</b>{(dat ? "  ĐẠT" : $"  (cần {Mathf.RoundToInt(passPercent)}%)")}</color>"
                               + $"\n<color={(CaoKhop ? "#7CF08A" : "#FF8080")}>Chiều cao: {Cm(clay.height)} / {Cm(CaoMau)} cm{(CaoKhop ? "  ĐẠT" : "")}</color>"
                               + (Hint.Length > 0 ? "\n<color=#FFD966>" + Hint + "</color>" : "")
                               + (hienPhim ? "\n<size=60%><color=#BBBBBB>, bóp   . kéo   / mở lòng   - = chọn tầng</color></size>" : "");
                scoreText.color = Color.white;
            }
        }
    }

    [Tooltip("Phải mở lòng (khoét rỗng) tới mức này mới hoàn thành được. 0,9 = mở 90%")]
    [Range(0f, 1f)] public float canMoLong = 0.9f;
    /// <summary>Đã mở lòng đủ chưa (bình phải rỗng thì mới đựng được).</summary>
    public bool DaMoLong => clay != null && clay.opening >= canMoLong;

    public bool Passed => Percent >= passPercent && !DatThua && DaMoLong && CaoKhop;

    /// <summary>Chiều cao bình mẫu (mét).</summary>
    public float CaoMau { get; private set; }
    [Tooltip("Chiều cao được lệch tối đa bao nhiêu so với mẫu. 0,08 = 8%")]
    [Range(0.02f, 0.3f)] public float lechCaoChoPhep = 0.08f;
    /// <summary>Đất cao hơn (dương) / thấp hơn (âm) mẫu bao nhiêu mét.</summary>
    public float LechCao => clay != null ? clay.height - CaoMau : 0f;
    [Tooltip("Đạt chiều cao rồi thì giữ chiều cao trong khoảng này quanh mẫu (0,04 = ±4%), bóp / kéo vòng nào cũng không làm hỏng chiều cao")]
    [Range(0f, 0.1f)] public float giuCaoTrong = 0.04f;
    bool daKhoaCao;
    float caoGocMin = -1f, caoGocMax = -1f;

    /// <summary>Giữ chiều cao đất quanh chiều cao mẫu (gọi khi đã đạt chiều cao lần đầu).</summary>
    void KhoaCao()
    {
        daKhoaCao = true;
        clay.minHeight = CaoMau * (1f - giuCaoTrong);
        clay.maxHeight = CaoMau * (1f + giuCaoTrong);
        clay.height = Mathf.Clamp(clay.height, clay.minHeight, clay.maxHeight);
    }

    /// <summary>Bấm Làm lại: bỏ giữ chiều cao, trả giới hạn cũ cho khối đất.</summary>
    public void MoKhoaCao()
    {
        daKhoaCao = false;
        if (caoGocMin >= 0f && clay != null)
        {
            clay.minHeight = caoGocMin;
            clay.maxHeight = Mathf.Max(caoGocMax, CaoMau * 1.15f);
        }
    }

    public bool CaoKhop => CaoMau <= 0f || Mathf.Abs(LechCao) <= Mathf.Max(0.008f, CaoMau * lechCaoChoPhep);

    /// <summary>
    /// Chia bình làm 3 vùng (đáy, thân, miệng). Cộng độ lệch của các tầng chưa khớp trong từng vùng,
    /// vùng lệch nhiều nhất được gợi ý: đất to hơn mẫu thì bóp vào, nhỏ hơn mẫu thì kéo ra.
    /// </summary>
    string BuildHint()
    {
        if (banXoay != null && !banXoay.IsSpinning && !clay.locked)
            return "Bật bàn xoay";
        if (Time.time - clay.LucVangCuoi < 1f)
            return "Ấn mạnh quá, đất văng! Nhẹ tay thôi";
        if (DatThua && clay.Meo <= 0.25f)
            return "Đất thừa: bấm K để cắt bớt";
        string bop = hienPhim ? "giữ phím ,  để BÓP VÀO" : "bóp cò để BÓP VÀO";
        string keo = hienPhim ? "giữ phím .  để KÉO RA" : "bấm nút A (tay trái: X) để KÉO RA";
        if (clay.Meo > 0.25f)
            return $"Bước 1/3 · Định tâm: đất còn méo {Mathf.RoundToInt(clay.Meo * 100f)}%\n{(hienPhim ? "giữ phím , hoặc ." : "bóp cò")} ở vòng nào cũng được cho đất tròn lại";
        if (!DaMoLong)
            return $"Bước 2/3 · Mở lòng: {Mathf.RoundToInt(clay.opening / Mathf.Max(0.01f, canMoLong) * 100f)}%\n"
                 + (hienPhim ? "giữ phím /  để khoét rỗng lòng bình" : "chỉ tia vào đất, giữ nút B (tay trái: Y) để khoét rỗng lòng bình")
                 + "\n<size=80%>(bình phải rỗng mới đựng được)</size>";

        int n = clay.rings, buoc = Mathf.Max(1, buocVong);
        // 1. Vòng đang chọn (trắng) còn lệch: nói rõ làm gì với chính vòng đó
        int chon = VongDangChon;
        if (chon >= 0 && chon < n && lines != null && lines[chon] != null)
        {
            float d = clay.radii[chon] - target[chon];            // dương = đất to hơn mẫu
            if (Mathf.Abs(d) > matchTolerance)
                return $"Bước 3/3 · Vòng {SoCuaVong(chon)} (trắng): đất {(d > 0f ? "TO hơn" : "NHỎ hơn")} mẫu {Cm(d)} cm\n→ {(d > 0f ? bop : keo)}";
        }
        // 2. Vòng đang chọn đã khớp (hoặc chưa chọn): chỉ sang vòng đỏ lệch nhiều nhất
        int xau = -1; float xauNhat = 0f;
        for (int i = 0; i < n; i += buoc)
        {
            float d = Mathf.Abs(clay.radii[i] - target[i]);
            if (d > matchTolerance && d > xauNhat) { xauNhat = d; xau = i; }
        }
        if (xau < 0)
        {
            // mọi vòng đã khớp (trong mức cho phép) nhưng chiều cao vẫn lệch:
            // chỉ đúng vòng còn hơi to (đất thấp) / hơi nhỏ (đất cao) để chỉnh nốt
            if (!CaoKhop)
            {
                int vc = -1; float lech = 0f;
                for (int i = 0; i < n; i += buoc)
                {
                    float d = clay.radii[i] - target[i];
                    if (LechCao < 0f ? d > lech : d < lech) { lech = d; vc = i; }
                }
                string lam = LechCao < 0f ? "BÓP VÀO thêm một chút (đất dâng cao lên)" : "KÉO RA thêm một chút (đất thấp xuống)";
                return $"Bước 3/3 · Các vòng gần khớp, còn CHIỀU CAO: đất {Cm(clay.height)} cm / mẫu {Cm(CaoMau)} cm\n"
                     + (vc >= 0 ? $"→ vòng {SoCuaVong(vc)}: {lam}" : $"→ {(LechCao < 0f ? bop : keo)} nhẹ ở các vòng");
            }
            return "Khớp hết các vòng và chiều cao rồi! Bấm Hoàn thành";
        }
        float dx = clay.radii[xau] - target[xau];
        string chuyen = chon < 0 ? (hienPhim ? "chọn vòng đó (phím - =)" : "chỉ tia vào vòng đó")
                      : (xau > chon ? (hienPhim ? "bấm = để lên" : "chỉ tia lên") : (hienPhim ? "bấm - để xuống" : "chỉ tia xuống"));
        string truoc = chon >= 0 && lines[chon] != null ? $"Vòng {SoCuaVong(chon)} khớp rồi! " : "";
        return $"Bước 3/3 · {truoc}Sang vòng {SoCuaVong(xau)} (đỏ): {chuyen}\nđất {(dx > 0f ? "TO hơn" : "NHỎ hơn")} mẫu {Cm(dx)} cm → {(dx > 0f ? "bóp vào" : "kéo ra")}";
    }

    static string Cm(float met) => (Mathf.Abs(met) * 100f).ToString("0.0").Replace('.', ',');
}
