using UnityEngine;
using TMPro;

/// <summary>
/// Gắn lên cùng object với ClayLathe (Clay).
/// Vẽ đường viền dáng mẫu quanh khối đất bằng các vòng tròn mỏng.
/// Mỗi vòng đổi màu theo độ khớp của tầng đó: xanh = khớp, vàng = gần khớp, đỏ = còn lệch.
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
    static readonly float[] DangThap = { 0.62f, 0.68f, 0.80f, 0.84f, 0.86f, 0.89f, 0.92f, 0.94f, 0.95f, 0.97f, 0.98f, 0.99f, 1.00f, 1.00f, 0.99f, 0.98f, 0.99f, 0.99f, 0.99f, 0.98f, 0.97f, 0.90f, 0.82f, 0.80f };
    static readonly float[] CaoTrenRong = { 1.15f, 2.03f, 1.29f };   // chiều cao / đường kính lớn nhất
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

    [Tooltip("Phần đất dư so với dáng mẫu (0,2 = dư 20%). Người chơi phải cắt bớt đất thừa ra tấm bạt. Đặt 0 để tắt.")]
    [Range(0f, 0.5f)] public float phanDatThua = 0f;
    /// <summary>Lượng đất mà dáng mẫu cần.</summary>
    public float TheTichMau { get; private set; }
    /// <summary>Đất trên bàn còn dư (quá 5%) so với dáng mẫu.</summary>
    public bool DatThua => clay != null && TheTichMau > 0f && clay.TheTich > TheTichMau * 1.05f;

    LineRenderer[] lines;
    Material[] mats;
    const int CirclePoints = 48;

    void Start()
    {
        clay = GetComponent<ClayLathe>();
        if (order == Order.NgauNhien) order = (Order)Random.Range(0, 3);
        BuildTarget();
        BuildLines();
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

        target = new float[n];
        float nhoNhat = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1) * (dang.Length - 1);
            int a = Mathf.FloorToInt(t), b = Mathf.Min(a + 1, dang.Length - 1);
            float f = Mathf.Lerp(dang[a], dang[b], t - a);
            target[i] = Mathf.Min(s * f, clay.maxRadius * 0.95f);
            nhoNhat = Mathf.Min(nhoNhat, target[i]);
        }
        // cổ bình sóng nước rất thon: cho đất được bóp nhỏ hơn mức mặc định
        clay.minRadius = Mathf.Min(clay.minRadius, nhoNhat * 0.8f);
    }

    void BuildLines()
    {
        int n = clay.rings;
        lines = new LineRenderer[n];
        mats = new Material[n];
        var baseMat = lineMaterial != null ? lineMaterial
                    : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        for (int i = 0; i < n; i += showEvery)
        {
            var go = new GameObject("GuideRing_" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = CirclePoints;
            lr.widthMultiplier = lineWidth;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            mats[i] = new Material(baseMat);
            lr.sharedMaterial = mats[i];
            go.transform.localPosition = new Vector3(0f, (float)i / (n - 1) * clay.height, 0f);
            for (int k = 0; k < CirclePoints; k++)
            {
                float a = k / (float)CirclePoints * Mathf.PI * 2f;
                lr.SetPosition(k, new Vector3(Mathf.Cos(a) * target[i], 0f, Mathf.Sin(a) * target[i]));
            }
            lines[i] = lr;
        }
    }

    void Update()
    {
        if (clay == null || target == null) return;
        int n = clay.rings, matched = 0;
        for (int i = 0; i < n; i++)
        {
            float diff = Mathf.Abs(clay.radii[i] - target[i]);    // độ lệch của tầng i
            if (diff <= matchTolerance) matched++;
            if (lines[i] != null)
            {
                Color c = diff <= matchTolerance ? Green : (diff <= nearTolerance ? Yellow : Red);
                mats[i].color = c;
                lines[i].enabled = hienVong && !clay.locked;                  // khoá dáng thì ẩn viền mẫu
                // đất cao lên hoặc thấp xuống khi vuốt, nên vòng mẫu đi theo đúng tầng của nó
                lines[i].transform.localPosition = new Vector3(0f, (float)i / (n - 1) * clay.height, 0f);
            }
        }
        MatchedRings = matched;
        Percent = matched * 100f / n;
        Hint = BuildHint();

        if (scoreText != null)
        {
            if (clay.locked)
            {
                scoreText.text = $"Phiếu: {OrderName}\nĐã hoàn thành: {Mathf.RoundToInt(Percent)}%";
                scoreText.color = Green;
            }
            else
            {
                string dat = Percent >= passPercent ? "  - ĐẠT" : "";
                scoreText.text = $"Phiếu: {OrderName}\n<size=60%>{OrderSource}</size>\nĐộ giống: {Mathf.RoundToInt(Percent)}%  ({matched}/{n} tầng){dat}"
                               + (Hint.Length > 0 ? "\n<size=70%>" + Hint + "</size>" : "");
                scoreText.color = Percent >= passPercent ? Green : Color.white;
            }
        }
    }

    public bool Passed => Percent >= passPercent && !DatThua;

    /// <summary>
    /// Chia bình làm 3 vùng (đáy, thân, miệng). Cộng độ lệch của các tầng chưa khớp trong từng vùng,
    /// vùng lệch nhiều nhất được gợi ý: đất to hơn mẫu thì bóp vào, nhỏ hơn mẫu thì kéo ra.
    /// </summary>
    string BuildHint()
    {
        if (Time.time - clay.LucVangCuoi < 1f)
            return "Ấn mạnh quá, đất văng ra ngoài! Vuốt nhẹ tay thôi";
        if (DatThua && clay.Meo <= 0.25f)
            return "Đất còn thừa: bấm K (hoặc nút Cắt đất thừa) để cắt bớt ra tấm bạt";
        if (clay.Meo > 0.25f) return "Đất còn méo: bật bàn quay, áp tay vuốt nhẹ cho tròn đều (định tâm)";
        int n = clay.rings;
        string[] ten = { "Phần đáy", "Phần thân", "Phần miệng" };
        int best = -1; float bestAbs = 0f, bestSigned = 0f;
        for (int z = 0; z < 3; z++)
        {
            int a = z * n / 3, b = (z + 1) * n / 3;
            float signed = 0f, abs = 0f;
            for (int i = a; i < b; i++)
            {
                float d = clay.radii[i] - target[i];             // dương = đất to hơn mẫu
                if (Mathf.Abs(d) <= matchTolerance) continue;    // tầng đã khớp thì bỏ qua
                signed += d; abs += Mathf.Abs(d);
            }
            if (abs > bestAbs) { bestAbs = abs; bestSigned = signed; best = z; }
        }
        if (best < 0) return "Đã khớp mọi tầng!";
        return ten[best] + (bestSigned > 0f ? " còn to: hãy bóp vào" : " còn nhỏ: hãy kéo ra");
    }
}
