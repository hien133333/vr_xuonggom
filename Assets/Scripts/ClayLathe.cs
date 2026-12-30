using UnityEngine;

/// <summary>
/// Khối đất sét tròn xoay. Toàn bộ hình dáng chỉ là mảng bán kính radii[],
/// mỗi phần tử là bán kính của một "tầng" từ đáy (0) lên miệng (rings-1).
/// Đặt pivot của GameObject ở TÂM ĐÁY, scale = 1.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ClayLathe : MonoBehaviour
{
    [Header("Kích thước khối đất (mét)")]
    [Range(8, 64)] public int rings = 24;       // số tầng theo chiều cao
    [Range(8, 64)] public int segments = 32;    // số điểm trên mỗi vòng tròn
    public float height = 0.22f;
    public float startRadius = 0.06f;
    public float minRadius = 0.012f;
    public float maxRadius = 0.09f;

    [Header("Ngẫu nhiên khi bắt đầu")]
    [Tooltip("Mỗi lần chơi, khối đất có kích thước và độ méo khác nhau")]
    public bool randomize = true;
    [Tooltip("Khoảng bán kính ban đầu (mét): nhỏ nhất, lớn nhất")]
    public Vector2 radiusRange = new Vector2(0.04f, 0.06f);
    [Tooltip("Khoảng chiều cao ban đầu (mét): nhỏ nhất, lớn nhất")]
    public Vector2 heightRange = new Vector2(0.07f, 0.11f);
    [Range(0f, 0.2f), Tooltip("Độ méo, lồi lõm tự nhiên của cục đất (0 = trụ tròn đều)")]
    public float lumpiness = 0.1f;

    [Header("Méo (đất chưa định tâm)")]
    [Tooltip("Độ méo lồi lõm của cục đất lúc mới bốc (0 = tròn đều). 0,18 = lệch khoảng 18%")]
    public float doMeo = 0.18f;
    [Tooltip("Vuốt trên bàn đang quay bao nhiêu giây thì đất hết méo (định tâm xong)")]
    public float giayDinhTam = 2.5f;

    [Header("Đất văng khi ấn quá mạnh")]
    [Tooltip("Tay ấn sâu vào đất quá bao nhiêu mét thì đất bắt đầu văng ra. Vuốt nhẹ tay thì không văng.")]
    public float nguongAnManh = 0.015f;
    [Tooltip("Ấn càng sâu càng văng nhiều. Số này là lượng đất văng mỗi giây khi ấn gấp đôi ngưỡng")]
    public float vangMoiGiay = 4e-6f;
    [Tooltip("Văng tối đa bao nhiêu phần đất ban đầu (0,15 = 15%)")]
    [Range(0f, 0.5f)] public float toiDaVang = 0.15f;
    /// <summary>Đất đã văng ra nhưng chưa tạo thành cục (ClayFinishPanel lấy ra để ném lên tấm bạt).</summary>
    [System.NonSerialized] public float datChoNem;
    /// <summary>Tổng lượng đất đã văng trong lượt này.</summary>
    public float DaVang { get; private set; }
    /// <summary>Lần cuối đất văng (giây), để hiện nhắc "ấn nhẹ tay".</summary>
    public float LucVangCuoi { get; private set; } = -10f;
    float theTichDau;
    /// <summary>1 = méo nhất (mới bốc), 0 = đã định tâm tròn đều.</summary>
    public float Meo { get; private set; } = 1f;
    float[] phaMeo = new float[6];

    [Header("Lòng bình (làm rỗng)")]
    [Tooltip("Độ dày thành bình khi đã mở lòng (mét)")]
    public float wallThickness = 0.008f;
    [Range(0f, 1f), Tooltip("0 = đất đặc, 1 = lòng bình đã mở hẳn")]
    public float opening = 0f;
    [Tooltip("Tốc độ mở lòng khi ấn tay vào giữa đỉnh đất")]
    public float openSpeed = 0.5f;

    [Header("Giữ thể tích (như đất thật)")]
    [Tooltip("Bóp vào thì đất cao lên, kéo ra thì đất thấp xuống")]
    public bool conserveVolume = true;
    public float minHeight = 0.05f;
    public float maxHeight = 0.3f;

    [Header("Vuốt gốm")]
    [Tooltip("Tay cách bề mặt bao nhiêu mét thì tính là đang chạm")]
    public float touchRange = 0.035f;
    [Tooltip("Độ lan của lực vuốt, tính theo số tầng")]
    public float brushWidth = 1.6f;
    [Tooltip("Tốc độ đất bám theo tay")]
    public float sculptSpeed = 6f;
    [Range(0f, 1f), Tooltip("Làm mượt để không bị gờ răng cưa")]
    public float smoothing = 0.15f;

    [Header("Trạng thái")]
    public bool locked;          // true sau khi nung: không vuốt được nữa
    public float[] radii;

    Mesh mesh;
    Vector3[] verts;
    float[] tmp;
    bool dirty = true;
    float volume0;        // "thể tích" ban đầu = chiều cao × trung bình r²
    float height0;        // chiều cao ban đầu, dùng khi đặt lại

    void Awake()
    {
        Init();
    }

    void Init()
    {
        radii = new float[rings];
        tmp = new float[rings];
        if (randomize)
        {
            startRadius = Random.Range(radiusRange.x, radiusRange.y);
            height = Random.Range(heightRange.x, heightRange.y);
        }
        height0 = height;
        TaoMeo();
        FillStartShape();
        FitCollider();

        mesh = new Mesh { name = "ClayMesh" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        // Bố cục đỉnh:
        //  - Mặt ngoài: rings vòng (tầng 0 → rings-1)
        //  - Mặt trong (lòng bình): rings-1 vòng (tầng 1 → rings-1); tầng 1 là mặt đáy trong lòng
        //  - 2 tâm: tâm đáy ngoài, tâm đáy trong lòng
        // Khi chưa mở lòng (opening = 0), mặt trong co về trục nên khối đất trông đặc.
        int rv = segments + 1;                       // +1 để nối đường may UV
        outerStart = 0;
        innerStart = rings * rv;
        botC = innerStart + (rings - 1) * rv;
        floorC = botC + 1;
        verts = new Vector3[floorC + 1];
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * segments * 6      // thân ngoài
                         + (rings - 2) * segments * 6      // thân trong
                         + segments * 6                    // mép miệng
                         + segments * 3 * 2];              // đáy trong + đáy ngoài

        for (int i = 0; i < rings; i++)
            for (int s = 0; s <= segments; s++)
            {
                float u = (float)s / segments, v = (float)i / (rings - 1);
                uvs[outerStart + i * rv + s] = new Vector2(u, v);
                if (i >= 1) uvs[innerStart + (i - 1) * rv + s] = new Vector2(u, v);
            }
        uvs[botC] = new Vector2(0.5f, 0f);
        uvs[floorC] = new Vector2(0.5f, 0f);

        int t = 0;
        // Thân ngoài: mặt hướng ra ngoài
        for (int i = 0; i < rings - 1; i++)
            for (int s = 0; s < segments; s++)
            {
                int a = outerStart + i * rv + s, b = a + rv;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
        // Thân trong (lòng bình): mặt hướng vào trục, nên đảo thứ tự đỉnh
        for (int i = 0; i < rings - 2; i++)
            for (int s = 0; s < segments; s++)
            {
                int a = innerStart + i * rv + s, b = a + rv;
                tris[t++] = a; tris[t++] = a + 1; tris[t++] = b;
                tris[t++] = a + 1; tris[t++] = b + 1; tris[t++] = b;
            }
        // Mép miệng: nối vòng ngoài trên cùng với vòng trong trên cùng (mặt hướng lên)
        int oT = outerStart + (rings - 1) * rv, iT = innerStart + (rings - 2) * rv;
        for (int s = 0; s < segments; s++)
        {
            tris[t++] = iT + s; tris[t++] = oT + s + 1; tris[t++] = oT + s;
            tris[t++] = iT + s; tris[t++] = iT + s + 1; tris[t++] = oT + s + 1;
        }
        // Đáy trong lòng bình (mặt hướng lên) và đáy ngoài (mặt hướng xuống)
        int iF = innerStart;
        for (int s = 0; s < segments; s++)
        {
            tris[t++] = floorC; tris[t++] = iF + s + 1; tris[t++] = iF + s;
            tris[t++] = botC; tris[t++] = outerStart + s; tris[t++] = outerStart + s + 1;
        }

        UpdateVertices();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        dirty = false;
    }

    int outerStart, innerStart, botC, floorC;

    /// <summary>Bán kính lòng bình ở tầng i (0 nếu chưa mở lòng hoặc là tầng đáy).</summary>
    public float InnerRadius(int i)
    {
        if (i < 1) return 0f;
        return opening * Mathf.Max(0f, radii[i] - wallThickness);
    }

    void UpdateVertices()
    {
        int rv = segments + 1;
        for (int i = 0; i < rings; i++)
        {
            float y = (float)i / (rings - 1) * height;
            float r = radii[i];
            float ri = InnerRadius(i);
            float tt = (float)i / (rings - 1);
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                float m = HeSoMeo(a, tt);                                    // méo theo góc và độ cao
                float yy = y + (i == rings - 1 ? (m - 1f) * height * 0.6f : 0f);   // đỉnh nhấp nhô
                verts[outerStart + i * rv + s] = new Vector3(c * r * m, yy, sn * r * m);
                if (i >= 1) verts[innerStart + (i - 1) * rv + s] = new Vector3(c * ri * m, yy, sn * ri * m);
            }
        }
        verts[botC] = Vector3.zero;                                          // tâm đáy ngoài
        verts[floorC] = new Vector3(0f, height / (rings - 1), 0f);           // tâm đáy trong lòng
    }

    void LateUpdate()
    {
        if (!dirty) return;
        FitCollider();          // chiều cao có thể đổi khi vuốt (giữ thể tích)
        UpdateVertices();
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        dirty = false;
    }

    /// <summary>
    /// Gọi mỗi frame khi tay đang vuốt. Trả về true nếu tay đang chạm vào đất.
    /// </summary>
    public bool Sculpt(Vector3 worldPoint, float deltaTime)
    {
        if (locked) return false;

        Vector3 p = transform.InverseTransformPoint(worldPoint);
        float fi = p.y / height * (rings - 1);              // tầng (số thực) mà tay đang ở
        if (fi < -1f || fi > rings) return false;

        float dist = new Vector2(p.x, p.z).magnitude;       // khoảng cách tay tới trục xoay
        int nearest = Mathf.Clamp(Mathf.RoundToInt(fi), 0, rings - 1);
        if (Mathf.Abs(dist - radii[nearest]) > touchRange) return false;

        // Ấn quá sâu: một ít đất bị bóc ra, văng khỏi bàn xoay (người vuốt nhẹ tay sẽ không bị)
        float sau = radii[nearest] - dist;
        if (sau > nguongAnManh && DaVang < toiDaVang * theTichDau)
        {
            float v = Mathf.Clamp01((sau - nguongAnManh) / nguongAnManh) * vangMoiGiay * deltaTime;
            v = Mathf.Min(v, toiDaVang * theTichDau - DaVang);
            if (v > 0f)
            {
                volume0 -= v;
                DaVang += v;
                datChoNem += v;
                LucVangCuoi = Time.time;
            }
        }

        float target = Mathf.Clamp(dist, minRadius, maxRadius);
        float k = sculptSpeed * deltaTime;
        float twoSigma2 = 2f * brushWidth * brushWidth;

        for (int j = 0; j < rings; j++)
        {
            float d = j - fi;
            float w = Mathf.Exp(-(d * d) / twoSigma2);      // tầng càng xa tay càng ít bị ảnh hưởng
            radii[j] = Mathf.Lerp(radii[j], target, Mathf.Clamp01(w * k));
        }

        Smooth(k);
        if (conserveVolume)
            height = Mathf.Clamp(volume0 / MeanR2(), minHeight, maxHeight);   // giữ thể tích
        // vuốt trên bàn quay làm đất tròn dần (định tâm)
        if (Meo > 0f) Meo = Mathf.Max(0f, Meo - deltaTime / Mathf.Max(0.1f, giayDinhTam));
        dirty = true;
        return true;
    }

    /// <summary>
    /// Dùng để kiểm tra lỗi: khoảng cách (mét) từ một điểm tới bề mặt đất ở cùng độ cao.
    /// Trả về -1 nếu điểm nằm cao hơn miệng hoặc thấp hơn đáy khối đất.
    /// </summary>
    public float SurfaceDistance(Vector3 worldPoint)
    {
        Vector3 p = transform.InverseTransformPoint(worldPoint);
        float fi = p.y / height * (rings - 1);
        if (fi < -1f || fi > rings) return -1f;
        int nearest = Mathf.Clamp(Mathf.RoundToInt(fi), 0, rings - 1);
        float dist = new Vector2(p.x, p.z).magnitude;
        return Mathf.Abs(dist - radii[nearest]);
    }

    void Smooth(float k)
    {
        if (smoothing <= 0f) return;
        System.Array.Copy(radii, tmp, rings);
        float f = Mathf.Clamp01(smoothing * k);
        for (int j = 1; j < rings - 1; j++)
            radii[j] = Mathf.Lerp(tmp[j], (tmp[j - 1] + tmp[j + 1]) * 0.5f, f);
    }

    /// <summary>Khóa hình dáng (gọi khi đưa vào lò nung) và cập nhật collider theo dáng mới.</summary>
    [ContextMenu("Khóa hình dáng")]
    public void Lock()
    {
        locked = true;
        var col = GetComponent<MeshCollider>();
        if (col == null) col = gameObject.AddComponent<MeshCollider>();
        col.convex = true;          // bắt buộc nếu vật có Rigidbody để cầm được
        col.sharedMesh = null;
        col.sharedMesh = mesh;
    }

    /// <summary>
    /// Mở lòng bình: ấn ngón cái vào giữa đỉnh đất. Gọi mỗi khung hình khi tay đang ấn.
    /// Đỉnh vồng được làm phẳng dần, lòng rỗng sâu dần; nhờ giữ thể tích, thành bình tự cao lên.
    /// </summary>
    public void Open(float deltaTime)
    {
        if (locked || opening >= 1f) return;
        float step = openSpeed * deltaTime;
        opening = Mathf.Clamp01(opening + step);
        if (Meo > 0f) Meo = Mathf.Max(0f, Meo - deltaTime / Mathf.Max(0.1f, giayDinhTam));
        // làm phẳng phần đỉnh vồng để miệng bình đủ rộng
        float refR = radii[rings / 2];
        for (int i = rings / 2; i < rings; i++)
        {
            float need = Mathf.Max(refR * 0.8f, wallThickness * 2.5f);
            if (radii[i] < need) radii[i] = Mathf.Lerp(radii[i], need, Mathf.Clamp01(step * 3f));
        }
        if (conserveVolume)
            height = Mathf.Clamp(volume0 / MeanR2(), minHeight, maxHeight);
        dirty = true;
    }

    /// <summary>Kiểm tra một điểm (thế giới) có đang ấn vào giữa đỉnh đất không.</summary>
    public bool IsPressingTop(Vector3 worldPoint)
    {
        Vector3 p = transform.InverseTransformPoint(worldPoint);
        float dist = new Vector2(p.x, p.z).magnitude;
        float topR = Mathf.Max(radii[rings - 1], radii[rings - 2]);
        return dist < topR * 0.6f + 0.01f && p.y > height * 0.7f && p.y < height + touchRange;
    }

    [ContextMenu("Đặt lại khối đất")]
    /// <summary>Hệ số méo tại góc a, độ cao t (0 đáy, 1 đỉnh): vài sóng hình sin lệch pha ngẫu nhiên.</summary>
    float HeSoMeo(float a, float t)
    {
        if (Meo <= 0f || doMeo <= 0f) return 1f;
        float w = 0.55f * Mathf.Sin(2f * a + phaMeo[0] + t * phaMeo[3])
                + 0.35f * Mathf.Sin(3f * a + phaMeo[1] - t * phaMeo[4])
                + 0.30f * Mathf.Sin(1f * a + phaMeo[2] + t * phaMeo[5]);
        float day = Mathf.Lerp(0.4f, 1f, t);                     // đáy ép xuống mặt bàn nên ít méo hơn
        return 1f + doMeo * Meo * day * w;
    }

    void TaoMeo()
    {
        Meo = 1f;
        for (int k = 0; k < 3; k++) phaMeo[k] = Random.Range(0f, Mathf.PI * 2f);
        for (int k = 3; k < 6; k++) phaMeo[k] = Random.Range(-3f, 3f);
        dirty = true;
    }

    public void ResetShape()
    {
        locked = false;
        opening = 0f;
        height = height0;
        TaoMeo();
        var mc = GetComponent<MeshCollider>();   // bỏ collider của dáng cũ (tạo lúc khoá)
        if (mc != null) Destroy(mc);
        FillStartShape();
        dirty = true;
    }

    /// <summary>
    /// Khối đất ban đầu: một núm đất tròn trịa, đáy rộng, đỉnh vồng tròn,
    /// lồi lõm ngẫu nhiên như đất vừa đặt lên bàn.
    /// </summary>
    void FillStartShape()
    {
        for (int i = 0; i < rings; i++)
        {
            float t = (float)i / (rings - 1);                       // 0 = đáy, 1 = đỉnh
            float dome = Mathf.Sqrt(Mathf.Max(0.04f, 1f - Mathf.Pow(t, 2.2f)));   // đỉnh vồng tròn
            float taper = 1f - 0.12f * t;                            // đáy rộng hơn đỉnh một chút
            float lump = 1f + Random.Range(-lumpiness, lumpiness);   // lồi lõm ngẫu nhiên
            radii[i] = Mathf.Max(minRadius, startRadius * dome * taper * lump);
        }
        // làm mượt 3 lần để chỗ lồi lõm mềm mại, không bị gai
        for (int pass = 0; pass < 3; pass++)
        {
            System.Array.Copy(radii, tmp, rings);
            for (int j = 1; j < rings - 1; j++)
                radii[j] = (tmp[j - 1] + tmp[j] * 2f + tmp[j + 1]) / 4f;
        }
        radii[0] *= 0.94f;                                           // mép đáy hơi thu vào
        volume0 = height * MeanR2();
        theTichDau = volume0;
        DaVang = 0f;
        datChoNem = 0f;
    }

    /// <summary>Lượng đất hiện có (chiều cao x trung bình r², giữ nguyên khi vuốt).</summary>
    public float TheTich => volume0;

    /// <summary>
    /// Tia (từ tay cầm) chạm vào đúng mặt khối đất ở tầng nào. Dò theo hình dạng thật của đất
    /// (không dùng collider hình viên thuốc), nên chọn tầng chính xác cả khi bình đã có eo, có cổ.
    /// </summary>
    public bool TiaTrungTang(Ray tia, float xaNhat, out int tang) => TiaTrungTang(tia, xaNhat, 0f, out tang);

    /// <summary>Như trên, nhưng nới rộng mặt đất thêm "noi" mét: trỏ vào vòng mẫu nằm ngoài đất một chút cũng trúng.</summary>
    public bool TiaTrungTang(Ray tia, float xaNhat, float noi, out int tang)
    {
        tang = -1;
        if (radii == null) return false;
        Vector3 o = transform.InverseTransformPoint(tia.origin);
        Vector3 d = transform.InverseTransformDirection(tia.direction).normalized;
        const float buoc = 0.004f;                                   // dò từng 4 mm
        for (float t = 0f; t < xaNhat; t += buoc)
        {
            Vector3 p = o + d * t;
            if (p.y < 0f || p.y > height) continue;
            float fi = p.y / height * (rings - 1);
            int a = Mathf.Clamp(Mathf.FloorToInt(fi), 0, rings - 1), b = Mathf.Min(a + 1, rings - 1);
            float r = Mathf.Lerp(radii[a], radii[b], fi - a);
            if (new Vector2(p.x, p.z).magnitude <= r + noi) { tang = Mathf.Clamp(Mathf.RoundToInt(fi), 0, rings - 1); return true; }
        }
        return false;
    }

    /// <summary>
    /// Đất rơi xuống bị bẹp thật (không trở lại): thấp đi còn "conLai" phần chiều cao, phình ra hai bên,
    /// lượng đất giữ nguyên. Rơi làm đất lệch tâm nên méo lại một chút. Bình đã khoá (đã xong) thì không bẹp.
    /// </summary>
    public void LamBep(float conLai)
    {
        if (locked || radii == null) return;
        conLai = Mathf.Clamp(conLai, 0.3f, 1f);
        float phinh = 1f / Mathf.Sqrt(conLai);
        height = Mathf.Clamp(height * conLai, minHeight, maxHeight);
        for (int i = 0; i < rings; i++) radii[i] = Mathf.Clamp(radii[i] * phinh, minRadius, maxRadius);
        volume0 = height * MeanR2();
        Meo = Mathf.Min(1f, Meo + (1f - conLai));           // rơi mạnh thì đất lệch, phải định tâm lại
        float lonNhat = 0f; foreach (float r in radii) lonNhat = Mathf.Max(lonNhat, r);
        var cap = GetComponent<CapsuleCollider>();
        if (cap != null)
        {
            cap.radius = lonNhat;
            cap.height = Mathf.Max(height, lonNhat * 2f);
            cap.center = new Vector3(0f, height * 0.5f, 0f);
        }
        dirty = true;
    }

    /// <summary>Cắt bớt đất thừa: còn lại lượng đất "giuLai", dáng giữ nguyên, bình thấp xuống.</summary>
    public void CatBot(float giuLai)
    {
        if (locked) return;
        volume0 = Mathf.Min(volume0, giuLai);
        height = Mathf.Clamp(volume0 / MeanR2(), minHeight, maxHeight);
        dirty = true;
    }

    /// <summary>Trung bình bình phương bán kính các tầng (tỉ lệ với thể tích trên 1 đơn vị chiều cao).</summary>
    float MeanR2()
    {
        float sum = 0f;
        for (int i = 0; i < rings; i++)
        {
            float ri = InnerRadius(i);
            sum += radii[i] * radii[i] - ri * ri;      // mặt cắt chỉ tính phần đất, trừ phần rỗng
        }
        return Mathf.Max(1e-6f, sum / rings);
    }

    /// <summary>Bán kính đất ở độ cao y (mét, tính từ đáy, toạ độ riêng của khối đất).</summary>
    public float RadiusAtLocalY(float y)
    {
        int i = Mathf.Clamp(Mathf.RoundToInt(y / height * (rings - 1)), 0, rings - 1);
        return radii[i];
    }

    /// <summary>Chỉnh Capsule Collider cho vừa với kích thước đất vừa chọn ngẫu nhiên.</summary>
    void FitCollider()
    {
        var cap = GetComponent<CapsuleCollider>();
        if (cap == null) return;
        cap.direction = 1;                                  // trục Y
        cap.radius = startRadius;
        cap.height = Mathf.Max(height, startRadius * 2f);
        cap.center = new Vector3(0f, height * 0.5f, 0f);
    }
}
