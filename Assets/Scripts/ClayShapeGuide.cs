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
    public enum Order { BinhHoa, Bat, Chum, NgauNhien }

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
    public string OrderName => order == Order.BinhHoa ? "Bình hoa" : order == Order.Bat ? "Bát" : "Chum";

    static readonly Color Green = new Color(0.39f, 0.6f, 0.13f);
    static readonly Color Yellow = new Color(0.94f, 0.62f, 0.15f);
    static readonly Color Red = new Color(0.89f, 0.29f, 0.29f);

    ClayLathe clay;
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

    /// <summary>Tạo 24 bán kính mẫu theo phiếu, tỉ lệ theo kích thước cục đất hiện tại.</summary>
    void BuildTarget()
    {
        int n = clay.rings;
        float b = clay.startRadius;        // bán kính gốc của cục đất
        target = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / (n - 1);  // 0 = đáy, 1 = miệng
            float f;
            switch (order)
            {
                case Order.BinhHoa: // thân phình thấp, eo thon, miệng loe
                    f = 0.75f + 0.55f * Mathf.Exp(-Mathf.Pow(t - 0.3f, 2) / 0.03f)
                              + 0.35f * Mathf.Exp(-Mathf.Pow(t - 0.97f, 2) / 0.008f)
                              - 0.25f * Mathf.Exp(-Mathf.Pow(t - 0.72f, 2) / 0.02f);
                    break;
                case Order.Bat:     // đáy nhỏ, loe dần lên miệng
                    f = 0.6f + 1.1f * t * t;
                    break;
                default:            // Chum: thân phình tròn, miệng thu nhỏ
                    f = 0.7f + 0.75f * Mathf.Sin(Mathf.PI * (0.12f + 0.72f * t));
                    break;
            }
            target[i] = Mathf.Clamp(b * f, clay.minRadius * 1.5f, clay.maxRadius * 0.95f);
        }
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
                lines[i].enabled = !clay.locked;                  // khoá dáng thì ẩn viền mẫu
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
                scoreText.text = $"Phiếu: {OrderName}\nĐộ giống: {Mathf.RoundToInt(Percent)}%  ({matched}/{n} tầng){dat}"
                               + (Hint.Length > 0 ? "\n<size=70%>" + Hint + "</size>" : "");
                scoreText.color = Percent >= passPercent ? Green : Color.white;
            }
        }
    }

    public bool Passed => Percent >= passPercent;

    /// <summary>
    /// Chia bình làm 3 vùng (đáy, thân, miệng). Cộng độ lệch của các tầng chưa khớp trong từng vùng,
    /// vùng lệch nhiều nhất được gợi ý: đất to hơn mẫu thì bóp vào, nhỏ hơn mẫu thì kéo ra.
    /// </summary>
    string BuildHint()
    {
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
