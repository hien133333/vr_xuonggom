using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bước VẼ HOA TIẾT (vẽ dưới men), nằm giữa bước phơi bình và bước tráng men, đúng trình tự Bát Tràng:
/// bình mộc phơi khô → vẽ hoa văn bằng bút lông (màu lam cô-ban hoặc màu nâu sắt) → nhúng men → nung.
///
/// Người chơi: bê bình khô đặt lên giá xoay ở bàn vẽ → cầm bút, chấm màu ở đĩa → tô lên bình theo nét mờ.
/// Nét mờ là hoa văn THẬT trích từ ảnh hiện vật bảo tàng của phiếu đã chọn (chum mẫu đơn, bình sóng nước, thạp hoa nâu).
/// Tô đủ thì xong; sang bước tráng men, lớp men phủ lên và hoa văn vẫn hiện qua men.
///
/// Không cần gắn tay: NoiLuong tự thêm script này. Bước tráng men (TrangMen) sẽ chờ bước này xong mới bắt đầu.
/// Ảnh hoa văn để ở Assets/Resources/HoaTiet/ (chum.bytes, binh.bytes, thap.bytes).
/// </summary>
public class VeHoaTiet : MonoBehaviour
{
    [Header("Các món liên quan (để trống thì tự tìm)")]
    public PhoiBinh phoiBinh;
    public ClayShapeGuide phieu;
    [Tooltip("Giá xoay trên bàn vẽ: SM_GiaXoay")]
    public Transform giaXoay;
    [Tooltip("Đĩa màu: SM_DiaMau")]
    public Transform diaMau;

    [Header("Luật chơi")]
    [Range(0.3f, 1f), Tooltip("Tô được bao nhiêu phần hoa văn thì xong")]
    public float phanPhaiTo = 0.7f;
    [Tooltip("Bán kính đầu bút (mét)")]
    public float coBut = 0.02f;
    [Tooltip("Đầu bút cách mặt bình bao nhiêu mét thì tính là chạm")]
    public float tamCham = 0.03f;
    [Tooltip("Chấm màu một lần thì vẽ được mấy giây")]
    public float giayMoiLanCham = 8f;
    [Tooltip("Giá xoay quay bao nhiêu độ mỗi giây khi đang vẽ")]
    public float tocDoXoay = 25f;
    [Tooltip("Thả bình cách giá xoay bao nhiêu mét thì bình vào giá")]
    public float tamTha = 0.6f;
    [Tooltip("Giữ phím này để tự tô (khi thử trên máy tính)")]
    public Key phimTuTo = Key.P;

    public bool DaXong { get; private set; }
    /// <summary>Phần hoa văn đã tô (0..1).</summary>
    public float DaTo { get; private set; }

    static readonly string[] TepHoaTiet = { "HoaTiet/chum", "HoaTiet/binh", "HoaTiet/thap" };
    static readonly string[] TenHoaTiet = { "mẫu đơn, cánh sen (màu lam)", "sóng nước (màu lam)", "chim và lá (màu nâu)" };
    static readonly Color[] MauMuc = { new Color(0.12f, 0.24f, 0.55f), new Color(0.12f, 0.24f, 0.55f), new Color(0.36f, 0.18f, 0.06f) };

    const int W = 512, H = 256;
    Color32[] mau;          // hoa văn gốc
    Color32[] lop;          // lớp đang hiện trên bình
    bool[] daVe;
    int tongNet, netDaVe;
    Texture2D texLop;
    bool texDoi;

    ClayLathe dang;
    Transform binh;
    XRGrabInteractable camBinh, camBut;
    Transform but, dauBut;
    Vector3 choBut; Quaternion gocBut;
    float mucConLai;
    bool daLenGia, dangVe, daVaMen, dangCham;
    int loai;
    BangChu bang;

    void Start()
    {
        if (phoiBinh == null) phoiBinh = FindAnyObjectByType<PhoiBinh>();
        if (phoiBinh == null) { enabled = false; return; }
        StartCoroutine(KichBan());
    }

    IEnumerator KichBan()
    {
        while (!phoiBinh.DaXong) yield return null;                     // chờ phơi khô
        dang = phoiBinh.bangVuotGom.clay;
        binh = dang.transform;
        if (phieu == null) phieu = dang.GetComponent<ClayShapeGuide>();
        if (giaXoay == null) giaXoay = Tim("SM_GiaXoay");
        if (diaMau == null) diaMau = Tim("SM_DiaMau");
        if (giaXoay == null) { Debug.LogWarning("[Vẽ hoa tiết] Không thấy SM_GiaXoay, bỏ qua bước vẽ"); DaXong = true; yield break; }

        loai = phieu != null ? Mathf.Clamp((int)phieu.order, 0, 2) : 0;
        if (!NapHoaTiet()) { DaXong = true; yield break; }
        TaoBut();
        if (diaMau != null)
        {
            var ve = diaMau.GetComponent<Renderer>();
            if (ve != null) ve.material.color = MauMuc[loai];         // đĩa màu: lam cô-ban hoặc nâu sắt
        }

        // 1. Bê bình vào bàn vẽ
        TatBanXoay();
        phoiBinh.enabled = false;
        camBinh = binh.GetComponent<XRGrabInteractable>();
        camBinh.selectExited.AddListener(KhiThaBinh);
        camBinh.enabled = true;
        bang = BangChu.Tao("ChuBanVe", TamGia() + Vector3.up * 0.8f);
        bang.Viet("Bình khô rồi. Đem vào bàn vẽ, đặt lên giá xoay");
        DauCho dau = DauCho.Tao("DauChoBanVe", TamGia() + Vector3.up * 0.45f);
        if (phoiBinh.Bang != null) phoiBinh.Bang.Viet("Bình khô rồi, đem vào bàn vẽ hoa văn");
        while (!daLenGia) yield return null;
        Destroy(dau.gameObject);
        if (phoiBinh.Bang != null) phoiBinh.Bang.Viet("");

        // 2. Bình đã lên giá: lúc này mới hiện NÉT MỜ của hoa văn để người chơi định hình cách vẽ
        TaoLopHoaTiet();
        dangVe = true;
        bang.Viet("");                                                   // từ đây hướng dẫn nằm trên bảng nổi ngay trên bình
        var bangVe = BangNoi.Tao(binh, "BangVeHoaTiet");
        bangVe.Viet($"Bình này vẽ hoa văn {TenHoaTiet[loai]}.\nNét mờ trên bình là hoa văn của hiện vật thật,\nbạn sẽ tô đè lên nét mờ đó.");
        yield return new WaitForSeconds(4f);

        // Bước 1: cầm bút
        dau = DauCho.Tao("DauChoBut", but.position + Vector3.up * 0.15f);
        while (!camBut.isSelected)
        {
            bangVe.Viet("Bước 1/3: Cầm cây bút lông\n(viên vàng chỉ chỗ bút, trỏ tia rồi bấm nút cầm)");
            yield return null;
        }
        Destroy(dau.gameObject);

        // Bước 2 + 3: chấm màu, tô; lặp lại tới khi đủ
        DauCho dauDia = null;
        while (DaTo < phanPhaiTo)
        {
            int phan = Mathf.RoundToInt(DaTo / phanPhaiTo * 100f);
            bool canCham = mucConLai <= 0f;
            if (canCham && dauDia == null && diaMau != null) dauDia = DauCho.Tao("DauChoDiaMau", diaMau.position + Vector3.up * 0.15f);
            if (!canCham && dauDia != null) { Destroy(dauDia.gameObject); dauDia = null; }

            string viec;
            if (!camBut.isSelected) viec = "Cầm lại cây bút lông";
            else if (canCham) viec = DaTo <= 0f ? "Bước 2/3: Chấm ngòi bút vào đĩa màu\n(đưa đầu bút chạm vào đĩa, viên vàng chỉ chỗ)"
                                               : "Bút hết màu! Chấm lại vào đĩa màu";
            else if (dangCham) viec = "Đúng rồi! Giữ ngòi bút trên nét mờ,\nbàn xoay sẽ đưa hoa văn qua dưới ngòi";
            else viec = "Bước 3/3: Chạm ngòi bút vào nét mờ trên bình\n(sát mặt bình, chỗ nào còn nét mờ thì tô chỗ đó)";
            string mucBut = canCham ? "" : $"\n<size=75%>Màu trên bút: {new string('|', Mathf.CeilToInt(mucConLai / giayMoiLanCham * 10f))}</size>";
            bangVe.Viet($"{viec}\n<color=#FFD966>Đã tô: {phan}%</color>{mucBut}");
            yield return null;
        }
        if (dauDia != null) Destroy(dauDia.gameObject);
        dangVe = false;
        for (int i = 0; i < lop.Length; i++)                            // tô nốt chỗ còn sót cho bình đẹp
            if (!daVe[i] && mau[i].a > 0) lop[i] = mau[i];
        texDoi = true;

        // 3. Xong: trả bình cho bước tráng men
        camBinh.selectExited.RemoveListener(KhiThaBinh);
        DatLaiBut();
        camBut.enabled = false;
        DaXong = true;
        bangVe.Viet("Vẽ xong! Hoa văn được vẽ DƯỚI men:\nnhúng men xong, màu vẽ vẫn hiện qua lớp men.\nCầm bình đem đi tráng men");
        Debug.Log("[Vẽ hoa tiết] Xong: " + TenHoaTiet[loai]);
        bang.Viet("Vẽ xong! Cầm bình đem đi tráng men");
        yield return new WaitForSeconds(6f);
        Destroy(bangVe.gameObject);
    }

    void Update()
    {
        if (texLop == null) return;

        if (dangVe)
        {
            // giá xoay quay chậm để vẽ được vòng quanh bình
            binh.RotateAround(binh.position, Vector3.up, tocDoXoay * Time.deltaTime);

            if (dauBut != null && diaMau != null && Vector3.Distance(dauBut.position, diaMau.position) < 0.1f)
                mucConLai = giayMoiLanCham;                             // chấm màu
            dangCham = camBut != null && camBut.isSelected && mucConLai > 0f && ToTaiDauBut();
            if (dangCham) mucConLai -= Time.deltaTime;

            var kb = Keyboard.current;
            if (kb != null && kb[phimTuTo].isPressed) TuTo();
        }

        if (texDoi)
        {
            texLop.SetPixels32(lop);
            texLop.Apply();
            texDoi = false;
        }

        // Sang bước tráng men: cho lớp men mang hoa văn (vẽ dưới men: men phủ lên, hoa văn vẫn hiện qua)
        if (DaXong && !daVaMen) VaoMen();
    }

    // ---------- Hoa văn ----------

    bool NapHoaTiet()
    {
        var tep = Resources.Load<TextAsset>(TepHoaTiet[loai]);
        if (tep == null)
        {
            Debug.LogWarning("[Vẽ hoa tiết] Chưa có ảnh hoa văn trong Assets/Resources/" + TepHoaTiet[loai] + ".bytes, bỏ qua bước vẽ");
            return false;
        }
        var goc = new Texture2D(2, 2);
        goc.LoadImage(tep.bytes);
        // thu về W x H để tô nhanh
        mau = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                mau[y * W + x] = goc.GetPixelBilinear((x + 0.5f) / W, (y + 0.5f) / H);
        Destroy(goc);
        lop = new Color32[W * H];
        daVe = new bool[W * H];
        tongNet = 0;
        for (int i = 0; i < mau.Length; i++)
        {
            if (mau[i].a > 60) tongNet++;
            var c = mau[i];
            lop[i] = new Color32(c.r, c.g, c.b, (byte)(c.a * 0.18f));  // nét mờ để tô theo
        }
        texLop = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
        texDoi = true;
        return tongNet > 0;
    }

    /// <summary>Lớp mỏng bọc mặt ngoài bình, mang hoa văn (trong suốt chỗ chưa vẽ).</summary>
    void TaoLopHoaTiet()
    {
        Mesh goc = binh.GetComponent<MeshFilter>().sharedMesh;
        int moiVong = dang.segments + 1, soNgoai = dang.rings * moiVong;   // ClayLathe xếp mặt ngoài trước
        Vector3[] dinh = goc.vertices, huong = goc.normals;
        Vector2[] uv = goc.uv;
        var dinhMoi = new Vector3[dinh.Length];
        for (int v = 0; v < dinh.Length; v++) dinhMoi[v] = dinh[v] + huong[v] * 0.0005f;
        var tam = new System.Collections.Generic.List<int>();
        int[] tg = goc.triangles;
        for (int t = 0; t < tg.Length; t += 3)
            if (tg[t] < soNgoai && tg[t + 1] < soNgoai && tg[t + 2] < soNgoai) { tam.Add(tg[t]); tam.Add(tg[t + 1]); tam.Add(tg[t + 2]); }
        var luoi = new Mesh { name = "LopHoaTiet" };
        luoi.vertices = dinhMoi; luoi.normals = huong; luoi.uv = uv;
        luoi.SetTriangles(tam, 0);

        var ao = new GameObject("LopHoaTiet");
        ao.transform.SetParent(binh, false);
        ao.AddComponent<MeshFilter>().sharedMesh = luoi;
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = new Material(sh);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.SetTexture("_BaseMap", texLop);
        m.mainTexture = texLop;
        m.SetColor("_BaseColor", Color.white);
        var ve = ao.AddComponent<MeshRenderer>();
        ve.sharedMaterial = m;
        ve.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Đầu bút đang chạm mặt bình thì tô hoa văn quanh chỗ đó. Trả về true nếu có chạm.</summary>
    bool ToTaiDauBut()
    {
        Vector3 p = binh.InverseTransformPoint(dauBut.position);
        if (p.y < 0f || p.y > dang.height) return false;
        float r = dang.RadiusAtLocalY(p.y);
        float d = new Vector2(p.x, p.z).magnitude;
        if (d - r > tamCham || r - d > 0.06f) return false;               // sát mặt ngoài, hoặc chạm vào trong một chút cũng tính
        float u = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f), 1f);
        To(u, p.y / dang.height, r);
        return true;
    }

    /// <summary>Thử trên máy tính: tự tô một dải trước mặt, quét lên xuống.</summary>
    void TuTo()
    {
        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 p = binh.InverseTransformPoint(mat.transform.position);
        float u = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f), 1f);
        float v = 0.5f + 0.48f * Mathf.Sin(Time.time * 2.2f);
        To(u, v, dang.RadiusAtLocalY(v * dang.height));
    }

    void To(float u, float v, float r)
    {
        int cx = Mathf.RoundToInt(u * W), cy = Mathf.RoundToInt(v * H);
        int rx = Mathf.Max(2, Mathf.RoundToInt(coBut / (2f * Mathf.PI * Mathf.Max(r, 0.01f)) * W));
        int ry = Mathf.Max(2, Mathf.RoundToInt(coBut / Mathf.Max(dang.height, 0.01f) * H));
        for (int dy = -ry; dy <= ry; dy++)
        {
            int y = cy + dy;
            if (y < 0 || y >= H) continue;
            for (int dx = -rx; dx <= rx; dx++)
            {
                float k = (dx * dx) / (float)(rx * rx) + (dy * dy) / (float)(ry * ry);
                if (k > 1f) continue;
                int x = ((cx + dx) % W + W) % W;                          // vòng quanh bình
                int i = y * W + x;
                if (daVe[i]) continue;
                daVe[i] = true;
                lop[i] = mau[i];
                if (mau[i].a > 60) netDaVe++;
            }
        }
        DaTo = (float)netDaVe / tongNet;
        texDoi = true;
    }

    /// <summary>Bước tráng men đã bọc lớp men: cho lớp men mang hoa văn, nền trắng để màu men ánh lên.</summary>
    void VaoMen()
    {
        var aoMen = binh.Find("LopMen");
        var tm = FindAnyObjectByType<TrangMen>();
        if (aoMen == null || tm == null || tm.Men == null) return;
        var luoiMen = aoMen.GetComponent<MeshFilter>().sharedMesh;
        luoiMen.uv = binh.GetComponent<MeshFilter>().sharedMesh.uv;
        var texMen = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int i = 0; i < px.Length; i++)
        {
            float a = lop[i].a / 255f;
            px[i] = Color32.Lerp(new Color32(255, 255, 255, 255), new Color32(lop[i].r, lop[i].g, lop[i].b, 255), a);
        }
        texMen.SetPixels32(px);
        texMen.Apply();
        tm.Men.SetTexture("_BaseMap", texMen);
        tm.Men.mainTexture = texMen;
        daVaMen = true;
    }

    // ---------- Bình, giá xoay, bút ----------

    void KhiThaBinh(SelectExitEventArgs e)
    {
        if (daLenGia || e.isCanceled || e.interactorObject is XRSocketInteractor) return;
        Vector3 cach = binh.position - TamGia(); cach.y = 0f;
        if (cach.magnitude < tamTha) StartCoroutine(Dat(TamGia(), true));
        else StartCoroutine(Dat(DuoiDat(binh.position), false));
    }

    IEnumerator Dat(Vector3 den, bool lenGia)
    {
        camBinh.enabled = false;
        var than = binh.GetComponent<Rigidbody>();
        if (than != null) than.isKinematic = true;
        Vector3 tu = binh.position;
        Quaternion goc = binh.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            binh.SetPositionAndRotation(Vector3.Lerp(tu, den, t * t), Quaternion.Slerp(goc, Quaternion.identity, t));
            yield return null;
        }
        binh.SetPositionAndRotation(den, Quaternion.identity);
        if (lenGia) daLenGia = true; else camBinh.enabled = true;
    }

    Vector3 DuoiDat(Vector3 tu)
    {
        foreach (var c in Physics.RaycastAll(tu + Vector3.up * 0.1f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.collider.transform.IsChildOf(binh) && !(c.collider is CharacterController)) return c.point;
        return tu;
    }

    Vector3 TamGia()
    {
        var ve = giaXoay.GetComponent<Renderer>();
        if (ve == null) return giaXoay.position;
        Bounds b = ve.bounds;
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    void TatBanXoay()
    {
        var wheel = FindAnyObjectByType<WheelSpin>();
        if (wheel == null) return;
        foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
            if (Vector3.Distance(s.transform.position, wheel.transform.position) < 0.6f) s.socketActive = false;
    }

    /// <summary>Bút lông đơn giản: cán tre + ngòi lông, nằm cạnh đĩa màu.</summary>
    void TaoBut()
    {
        Vector3 cho = diaMau != null ? diaMau.position + Vector3.up * 0.03f + (TamGia() - diaMau.position).normalized * -0.12f
                                     : TamGia() + new Vector3(0.25f, 0.03f, 0f);
        cho.y = (diaMau != null ? diaMau.position.y : TamGia().y) + 0.02f;
        var goc = new GameObject("ButLong");
        goc.transform.SetPositionAndRotation(cho, Quaternion.Euler(0f, 0f, 80f));
        var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        can.name = "Can";
        Destroy(can.GetComponent<Collider>());
        can.transform.SetParent(goc.transform, false);
        can.transform.localScale = new Vector3(0.012f, 0.09f, 0.012f);
        can.GetComponent<Renderer>().material.color = new Color(0.55f, 0.42f, 0.22f);
        var ngoi = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ngoi.name = "Ngoi";
        Destroy(ngoi.GetComponent<Collider>());
        ngoi.transform.SetParent(goc.transform, false);
        ngoi.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        ngoi.transform.localScale = new Vector3(0.014f, 0.03f, 0.014f);
        ngoi.GetComponent<Renderer>().material.color = new Color(0.12f, 0.1f, 0.08f);
        dauBut = new GameObject("DauBut").transform;
        dauBut.SetParent(goc.transform, false);
        dauBut.localPosition = new Vector3(0f, -0.115f, 0f);

        var vo = goc.AddComponent<CapsuleCollider>();
        vo.radius = 0.012f; vo.height = 0.24f; vo.center = new Vector3(0f, -0.02f, 0f); vo.direction = 1;
        var than = goc.AddComponent<Rigidbody>();
        than.isKinematic = true; than.useGravity = false;
        camBut = goc.AddComponent<XRGrabInteractable>();
        camBut.throwOnDetach = false;
        var cam = new GameObject("ChoCam").transform;                   // cầm ở cán, ngòi chĩa ra trước
        cam.SetParent(goc.transform, false);
        cam.localPosition = new Vector3(0f, 0.05f, 0f);
        cam.localRotation = Quaternion.Euler(90f, 0f, 0f);
        camBut.attachTransform = cam;
        camBut.selectExited.AddListener(_ => DatLaiBut());
        but = goc.transform;
        choBut = but.position; gocBut = but.rotation;
        Application.onBeforeRender += ChanBut;                          // chạy sau khi tay cầm đã đặt bút: đẩy ngòi ra mặt bình
    }

    void LateUpdate() => ChanBut();
    void OnDestroy() => Application.onBeforeRender -= ChanBut;

    /// <summary>Ngòi bút không xuyên vào trong bình: ngòi chui vào thì đẩy cả cây bút ra, ngòi nằm đúng trên mặt bình.</summary>
    void ChanBut()
    {
        if (!dangVe || but == null || dauBut == null || camBut == null || !camBut.isSelected || binh == null) return;
        Vector3 p = binh.InverseTransformPoint(dauBut.position);
        if (p.y < 0f || p.y > dang.height) return;
        Vector2 ngang = new Vector2(p.x, p.z);
        float d = ngang.magnitude, r = dang.RadiusAtLocalY(p.y);
        if (d >= r || d < 0.0001f) return;
        Vector2 ra = ngang / d * (r - d + 0.002f);
        but.position += binh.TransformVector(new Vector3(ra.x, 0f, ra.y));
    }

    void DatLaiBut()
    {
        if (but == null) return;
        but.SetPositionAndRotation(choBut, gocBut);                    // thả tay thì bút về chỗ cũ cạnh đĩa
    }

    static Transform Tim(string ten)
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == ten) return t;
        return null;
    }
}
