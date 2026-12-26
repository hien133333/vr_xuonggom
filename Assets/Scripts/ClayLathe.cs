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
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                verts[outerStart + i * rv + s] = new Vector3(c * r, y, sn * r);
                if (i >= 1) verts[innerStart + (i - 1) * rv + s] = new Vector3(c * ri, y, sn * ri);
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
    public void ResetShape()
    {
        locked = false;
        opening = 0f;
        height = height0;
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
