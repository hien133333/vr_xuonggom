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
    public Vector2 radiusRange = new Vector2(0.035f, 0.05f);
    [Tooltip("Khoảng chiều cao ban đầu (mét): nhỏ nhất, lớn nhất")]
    public Vector2 heightRange = new Vector2(0.12f, 0.18f);
    [Range(0f, 0.2f), Tooltip("Độ méo, lồi lõm tự nhiên của cục đất (0 = trụ tròn đều)")]
    public float lumpiness = 0.06f;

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
        FillStartShape();
        FitCollider();

        mesh = new Mesh { name = "ClayMesh" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;

        int ringVerts = segments + 1;               // +1 để nối đường may UV
        int sideCount = rings * ringVerts;
        verts = new Vector3[sideCount + 2];         // +2 tâm nắp trên / dưới
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * segments * 6 + segments * 6];

        // UV: u chạy quanh thân, v chạy từ đáy lên miệng (dùng cho vẽ men sau này)
        for (int i = 0; i < rings; i++)
            for (int s = 0; s <= segments; s++)
                uvs[i * ringVerts + s] = new Vector2((float)s / segments, (float)i / (rings - 1));
        int topC = sideCount, botC = sideCount + 1;
        uvs[topC] = new Vector2(0.5f, 1f);
        uvs[botC] = new Vector2(0.5f, 0f);

        int t = 0;
        // Thân: mỗi ô vuông giữa 2 tầng = 2 tam giác (thứ tự đỉnh cho mặt hướng ra ngoài)
        for (int i = 0; i < rings - 1; i++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = i * ringVerts + s;
                int b = a + ringVerts;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
        }
        // Nắp trên và đáy
        int topRing = (rings - 1) * ringVerts;
        for (int s = 0; s < segments; s++)
        {
            tris[t++] = topC; tris[t++] = topRing + s + 1; tris[t++] = topRing + s;
            tris[t++] = botC; tris[t++] = s; tris[t++] = s + 1;
        }

        UpdateVertices();
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        dirty = false;
    }

    void UpdateVertices()
    {
        int ringVerts = segments + 1;
        for (int i = 0; i < rings; i++)
        {
            float y = (float)i / (rings - 1) * height;
            float r = radii[i];
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                verts[i * ringVerts + s] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
        }
        verts[rings * ringVerts] = new Vector3(0f, height, 0f);   // tâm nắp trên
        verts[rings * ringVerts + 1] = Vector3.zero;              // tâm đáy
    }

    void LateUpdate()
    {
        if (!dirty) return;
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

    [ContextMenu("Đặt lại khối đất")]
    public void ResetShape()
    {
        locked = false;
        FillStartShape();
        dirty = true;
    }

    /// <summary>Khối đất ban đầu: trụ tròn hơi méo, lồi lõm ngẫu nhiên như đất nặn tay.</summary>
    void FillStartShape()
    {
        for (int i = 0; i < rings; i++)
            radii[i] = startRadius * (1f + Random.Range(-lumpiness, lumpiness));
        // làm mượt 3 lần để chỗ lồi lõm mềm mại, không bị gai
        for (int pass = 0; pass < 3; pass++)
        {
            System.Array.Copy(radii, tmp, rings);
            for (int j = 1; j < rings - 1; j++)
                radii[j] = (tmp[j - 1] + tmp[j] * 2f + tmp[j + 1]) / 4f;
        }
        // đáy và miệng hơi thu vào cho giống cục đất thật
        radii[0] *= 0.92f;
        radii[rings - 1] *= 0.9f;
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
