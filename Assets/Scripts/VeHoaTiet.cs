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
    public float giayMoiLanCham = 15f;   // (không dùng nữa, giữ để khỏi lỗi Inspector cũ)
    [Range(1, 4), Tooltip("Cả bài vẽ hết mực bao nhiêu lần (mỗi lần chấm tô được một phần hoa văn tương ứng)")]
    public int soLanHetMuc = 2;
    [Tooltip("Giá xoay quay bao nhiêu độ mỗi giây khi đang vẽ")]
    public float tocDoXoay = 25f;
    [Tooltip("Thả bình cách giá xoay bao nhiêu mét thì bình vào giá")]
    public float tamTha = 0.6f;
    [Tooltip("Giữ phím này để tự tô (khi thử trên máy tính)")]
    public Key phimTuTo = Key.P;
    [Tooltip("Bấm phím này để chấm mực (khi thử trên máy tính)")]
    public Key phimChamMuc = Key.M;
    public Key phimButLen = Key.U;        // giữ U: đưa bút LÊN (thử bằng bàn phím)
    public Key phimButXuong = Key.I;      // giữ I: đưa bút XUỐNG
    public float tocDoLenXuong = 0.25f;   // mét / giây
    float lechDoc;                        // bút đang cao/thấp hơn tay bao nhiêu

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
    XRGrabInteractable camBinh;
    Transform but, dauBut;
    Vector3 choBut; Quaternion gocBut;
    float mucConLai;
    int mauDangCham = -1;                 // 0 = mực lam, 1 = mực nâu, -1 = chưa chấm
    Transform[] loMuc;                    // 2 lọ mực trên bàn vẽ
    Renderer veNgoi;                      // ngòi bút: đổi màu theo mực đang chấm
    static readonly string[] TenMuc = { "Mực lam (cô-ban)", "Mực nâu (sắt)" };
    static readonly Color[] MauLo = { new Color(0.1f, 0.22f, 0.6f), new Color(0.38f, 0.19f, 0.07f) };
    int MauDung => loai == 2 ? 1 : 0;     // thạp hoa nâu vẽ nâu; chum, bình hoa lam vẽ lam
    bool daLenGia, dangVe, daVaMen, dangCham;
    UnityEngine.InputSystem.InputAction nutCo;               // cò tay cầm (trái hoặc phải)
    readonly System.Collections.Generic.List<Transform> nguonTia = new System.Collections.Generic.List<Transform>();
    float lanTimTia;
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
        TaoLoMuc();
        if (diaMau != null)
        {
            var ve = diaMau.GetComponent<Renderer>();
            // (không tô màu đĩa nữa: dùng 2 lọ mực riêng, lam và nâu, để người chơi tự chọn đúng màu)
        }

        // 1. Bê bình vào bàn vẽ
        TatBanXoay();
        phoiBinh.enabled = false;
        camBinh = binh.GetComponent<XRGrabInteractable>();
        camBinh.selectExited.AddListener(KhiThaBinh);
        camBinh.enabled = true;
        bang = BangChu.Tao("ChuBanVe", TamGia() + Vector3.up * 0.8f);
        bang.Viet("Bình khô rồi. Đem vào bàn vẽ, đặt lên giá xoay");
        DauCho dau = DauCho.Tao("DauChoBanVe", TamGia() + Vector3.up * 0.4f, 0.05f);
        if (phoiBinh.Bang != null) phoiBinh.Bang.Viet("Bình khô rồi, đem vào bàn vẽ hoa văn");
        while (!daLenGia) yield return null;
        Destroy(dau.gameObject);
        if (phoiBinh.Bang != null) phoiBinh.Bang.Viet("");

        // 2. Bình đã lên giá: lúc này mới hiện NÉT MỜ của hoa văn để người chơi định hình cách vẽ
        TaoLopHoaTiet();
        dangVe = true;
        bang.Viet("");                                                   // từ đây hướng dẫn nằm trên bảng nổi ngay trên bình
        var bangVe = BangNoi.Tao(binh, "BangVeHoaTiet");
        bangVe.lechNgang = -42f;                                         // bảng nằm bên TRÁI bình, không che chỗ vẽ
        bangVe.caoHonDo = 4f;
        bangVe.chu.fontSize = 0.16f;                                      // chữ nhỏ gọn, không che tầm nhìn
        bangVe.chu.rectTransform.sizeDelta = new Vector2(0.46f, 0.3f);
        bangVe.Viet($"Bình này vẽ hoa văn {TenHoaTiet[loai]}.\nNét mờ trên bình là hoa văn của hiện vật thật,\nbạn sẽ tô đè lên nét mờ đó.");
        yield return new WaitForSeconds(4f);

        // Cầm bút lông → chấm ngòi vào đĩa mực → chạm ngòi lên nét mờ trên bình để tô (giống vẽ thật).
        // Ngòi bút không xuyên vào trong bình: chạm tới mặt bình là dừng lại ở mặt bình.
        DauCho dauChoBut = null, dauDia = null;
        while (DaTo < phanPhaiTo)
        {
            int phan = Mathf.RoundToInt(DaTo / phanPhaiTo * 100f);
            bool dangCamBut = tayCam != null;
            bool canCham = mucConLai <= 0f;
            bool chiBut = !dangCamBut, chiDia = dangCamBut && canCham;
            if (chiBut && dauChoBut == null) dauChoBut = DauCho.Tao("DauChoBut", choBut + Vector3.up * 0.15f, 0.04f);
            if (!chiBut && dauChoBut != null) { Destroy(dauChoBut.gameObject); dauChoBut = null; }
            if (chiDia && dauDia == null && loMuc != null) dauDia = DauCho.Tao("DauChoLoMuc", loMuc[MauDung].position + Vector3.up * 0.22f, 0.04f);
            if (!chiDia && dauDia != null) { Destroy(dauDia.gameObject); dauDia = null; }

            string viec;
            if (!dangCamBut) viec = DaTo <= 0f ? "Bước 1/3: Cầm cây bút lông\n(khối vàng nhỏ chỉ chỗ bút: trỏ tia hoặc đưa tay tới, bấm nút cầm)"
                                               : "Cầm lại cây bút lông";
            else if (canCham) viec = DaTo <= 0f ? $"Bước 2/3: Nhúng ngòi bút vào lọ {TenMuc[MauDung].ToUpper()}\n({TenHoaTiet[loai]}: phải đúng màu mực của hiện vật)"
                                               : $"Mực trên bút đã HẾT! Nhúng lại vào lọ {TenMuc[MauDung]}";
            else if (mauDangCham != MauDung) viec = $"SAI MÀU MỰC! Đang chấm {TenMuc[mauDangCham]}.\nHiện vật này vẽ bằng {TenMuc[MauDung]}: nhúng lại vào đúng lọ";
            else if (dangCham) viec = "Đúng rồi! Giữ ngòi bút trên nét mờ,\nbàn xoay đưa hoa văn qua dưới ngòi";
            else viec = "Bước 3/3: Chạm ngòi bút vào NÉT MỜ trên bình\n"
                      + (cachBinh > 0f ? $"ngòi bút còn cách bình {(cachBinh * 100f):0} cm: đưa lại gần hơn" : "(đưa đầu bút tới sát mặt bình là tô)");
            string mucBut = canCham ? "" : $"\n<size=80%>Mực trên bút: {Mathf.CeilToInt(mucConLai * 100f)}%  (chỉ hao khi tô lên nét hoa văn; hết thì chấm lại)</size>";
            bool ghiPhim = phieu != null ? phieu.hienPhim : ThietBi.HienPhim;       // đeo kính thì không nhắc phím
            string phimBut = dangCamBut && ghiPhim ? "\n<size=70%>Bàn phím: giữ U = bút lên, I = bút xuống</size>" : "";
            bangVe.Viet($"{viec}\n<color=#FFD966>Đã tô: {phan}%</color>{mucBut}{phimBut}");
            yield return null;
        }
        if (dauChoBut != null) Destroy(dauChoBut.gameObject);
        if (dauDia != null) Destroy(dauDia.gameObject);
        dangVe = false;
        for (int i = 0; i < lop.Length; i++)                            // tô nốt chỗ còn sót cho bình đẹp
            if (!daVe[i] && mau[i].a > 0) lop[i] = mau[i];
        texDoi = true;

        // 3. Xong: trả bình cho bước tráng men
        camBinh.selectExited.RemoveListener(KhiThaBinh);
        DatLaiBut();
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

            var kb = Keyboard.current;
            dangCham = false;
            if (kb != null && tayCam != null)
            {
                if (kb[phimButLen].isPressed) lechDoc += tocDoLenXuong * Time.deltaTime;
                if (kb[phimButXuong].isPressed) lechDoc -= tocDoLenXuong * Time.deltaTime;
                lechDoc = Mathf.Clamp(lechDoc, -0.5f, 0.5f);
            }
            if (kb != null && kb[phimChamMuc].wasPressedThisFrame) ChamMuc(MauDung);   // thử trên máy tính: M = chấm đúng màu mực
            if (tayCam != null && dauBut != null)
            {
                // chấm mực: đầu bút (hoặc tay) ở gần đĩa, hoặc chỉ tia vào đĩa
                int lo = LoMucCham(dauBut.position);
                if (lo >= 0) ChamMuc(lo);
                // tô: đầu bút sát mặt bình (hơi chạm vào trong cũng tính)
                else if (mucConLai > 0f && ToTaiDauBut()) dangCham = true;   // mực hao theo phần hoa văn đã tô (xem To)
                cachBinh = KhoangCachToiBinh(dauBut.position);
            }
            else if (kb != null && kb[phimTuTo].isPressed)
            {
                // thử trên máy tính: giữ P thì tự chấm mực và tự tô dải trước mặt
                if (mucConLai <= 0f || mauDangCham != MauDung) ChamMuc(MauDung);
                TuTo(); dangCham = true;
            }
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

    void CapNhatTia()
    {
        if (Time.time < lanTimTia) return;
        lanTimTia = Time.time + 2f;
        nguonTia.Clear();
        foreach (var it in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>(FindObjectsSortMode.None))
            if (it.handedness != UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.None
                && !(it is XRSocketInteractor) && it.isActiveAndEnabled)
                nguonTia.Add(it.transform);
    }

    /// <summary>Có tia tay nào đang chỉ vào đĩa màu không.</summary>
    bool TiaVaoDia()
    {
        if (diaMau == null) return false;
        var ve = diaMau.GetComponent<Renderer>();
        if (ve == null) return false;
        Bounds b = ve.bounds; b.Expand(0.06f);
        CapNhatTia();
        foreach (var t in nguonTia)
            if (t != null && t.gameObject.activeInHierarchy && b.IntersectRay(new Ray(t.position, t.forward), out float xa) && xa < 4f) return true;
        return false;
    }

    /// <summary>Tia tay nào chạm mặt bình: trả về chỗ chạm (u, v trên hoa văn, bán kính, điểm và hướng pháp tuyến).</summary>
    bool TiaVaoBinh(out float u, out float v, out float r, out Vector3 cham, out Vector3 phap)
    {
        u = v = r = 0f; cham = phap = Vector3.zero;
        CapNhatTia();
        foreach (var t in nguonTia)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Vector3 o = binh.InverseTransformPoint(t.position);
            Vector3 d = binh.InverseTransformDirection(t.forward).normalized;
            for (float k = 0f; k < 4f; k += 0.004f)
            {
                Vector3 p = o + d * k;
                if (p.y < 0f || p.y > dang.height) continue;
                float rr = dang.RadiusAtLocalY(p.y);
                Vector2 ngang = new Vector2(p.x, p.z);
                if (ngang.magnitude > rr + 0.01f) continue;
                Vector2 huong = ngang.sqrMagnitude > 0.000001f ? ngang.normalized : new Vector2(1f, 0f);
                u = Mathf.Repeat(Mathf.Atan2(huong.y, huong.x) / (Mathf.PI * 2f), 1f);
                v = p.y / dang.height;
                r = rr;
                cham = binh.TransformPoint(new Vector3(huong.x * rr, p.y, huong.y * rr));
                phap = binh.TransformDirection(new Vector3(huong.x, 0f, huong.y)).normalized;
                return true;
            }
        }
        return false;
    }

    /// <summary>Cây bút đặt ngòi lên mặt bình tại chỗ tia chạm, cán chĩa ra ngoài về phía người chơi.</summary>
    void DatButVaoBinh(Vector3 cham, Vector3 phap)
    {
        if (but == null) return;
        Vector3 veMat = Camera.main != null ? (Camera.main.transform.position - cham).normalized : phap;
        Vector3 truc = (phap * 0.8f + veMat * 0.4f + Vector3.up * 0.3f).normalized;   // hướng từ ngòi lên cán
        Vector3 ngoi = cham + phap * 0.003f;
        but.SetPositionAndRotation(ngoi + truc * 0.115f, Quaternion.FromToRotation(Vector3.up, truc));
    }

    /// <summary>Cây bút chấm vào đĩa màu.</summary>
    void DatButVaoDia()
    {
        if (but == null || diaMau == null) return;
        Vector3 ngoi = diaMau.position + Vector3.up * 0.01f;
        but.SetPositionAndRotation(ngoi + Vector3.up * 0.115f, Quaternion.identity);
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
                if (mauDangCham != MauDung)
                {
                    // SAI màu mực: nét hiện màu mực đang chấm, không tính là đã vẽ (chấm đúng mực tô đè lại được)
                    if (mau[i].a > 60) { Color m = MauLo[Mathf.Max(0, mauDangCham)]; lop[i] = new Color32((byte)(m.r * 255), (byte)(m.g * 255), (byte)(m.b * 255), mau[i].a); }
                    continue;
                }
                daVe[i] = true;
                lop[i] = mau[i];
                if (mau[i].a > 60) netDaVe++;
            }
        }
        float truoc = DaTo;
        DaTo = (float)netDaVe / tongNet;
        // mỗi lần chấm mực tô được 1/(soLanHetMuc + 0,5) phần cần tô: cả bài chỉ hết mực khoảng soLanHetMuc lần
        float moiLan = phanPhaiTo / (soLanHetMuc + 0.5f);
        mucConLai = Mathf.Max(0f, mucConLai - (DaTo - truoc) / Mathf.Max(0.01f, moiLan));
        if (mauDangCham != MauDung) mucConLai = Mathf.Max(0f, mucConLai - Time.deltaTime / 6f);   // tô sai màu cũng hao mực
        if (mucConLai <= 0f && veNgoi != null) veNgoi.material.color = new Color(0.85f, 0.82f, 0.75f);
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
        can.transform.localScale = new Vector3(0.007f, 0.06f, 0.007f);                // cán dài 12 cm, mảnh
        can.GetComponent<Renderer>().material.color = new Color(0.55f, 0.42f, 0.22f);
        var ngoi = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ngoi.name = "Ngoi";
        Destroy(ngoi.GetComponent<Collider>());
        ngoi.transform.SetParent(goc.transform, false);
        ngoi.transform.localPosition = new Vector3(0f, -0.068f, 0f);
        ngoi.transform.localScale = new Vector3(0.009f, 0.02f, 0.009f);
        veNgoi = ngoi.GetComponent<Renderer>();
        veNgoi.material.color = new Color(0.85f, 0.82f, 0.75f);                     // ngòi khô: màu lông trắng ngà
        dauBut = new GameObject("DauBut").transform;
        dauBut.SetParent(goc.transform, false);
        dauBut.localPosition = new Vector3(0f, -0.078f, 0f);

        but = goc.transform;
        choBut = but.position; gocBut = but.rotation;

        // cầm bút: bút đi theo tay do script này tự điều khiển (không để XR tự kéo), nên chặn được ngòi không xuyên vào bình
        var vo = goc.AddComponent<BoxCollider>();
        vo.size = new Vector3(0.06f, 0.18f, 0.06f);                                   // vùng cầm rộng hơn cây bút cho dễ cầm
        vo.center = new Vector3(0f, -0.01f, 0f);
        var than = goc.AddComponent<Rigidbody>();
        than.isKinematic = true; than.useGravity = false;
        var bam = goc.AddComponent<XRSimpleInteractable>();
        bam.selectEntered.AddListener(e => { tayCam = e.interactorObject.transform; });
        bam.selectExited.AddListener(_ => { tayCam = null; DatLaiBut(); });
        Application.onBeforeRender += TheoTay;

        // cò tay cầm (trái hoặc phải) để chấm màu / tô
        nutCo = new UnityEngine.InputSystem.InputAction("CoVe", UnityEngine.InputSystem.InputActionType.Button);
        nutCo.AddBinding("<XRController>{RightHand}/triggerPressed");
        nutCo.AddBinding("<XRController>{LeftHand}/triggerPressed");
        nutCo.Enable();
    }

    void OnDestroy() { if (nutCo != null) nutCo.Dispose(); Application.onBeforeRender -= TheoTay; }

    Transform tayCam;                 // tay đang cầm bút (null = bút nằm trên bàn)
    float cachBinh = -1f;             // ngòi bút cách mặt bình bao nhiêu mét (-1 = không ở ngang thân bình)

    /// <summary>Khoảng cách từ một điểm tới mặt ngoài bình (theo chiều ngang, ở đúng độ cao đó). -1 nếu điểm cao / thấp hơn bình.</summary>
    float KhoangCachToiBinh(Vector3 diem)
    {
        if (binh == null || dang == null) return -1f;
        Vector3 p = binh.InverseTransformPoint(diem);
        if (p.y < 0f || p.y > dang.height) return -1f;
        return Mathf.Max(0f, new Vector2(p.x, p.z).magnitude - dang.RadiusAtLocalY(p.y));
    }

    void LateUpdate() => TheoTay();

    /// <summary>Bút đi theo tay: cầm ở cán, ngòi chĩa ra trước. Ngòi chạm mặt bình thì dừng ở mặt bình, không xuyên vào.</summary>
    void TheoTay()
    {
        if (but == null || tayCam == null) return;
        // ngòi luôn chĩa VÀO BÌNH (không theo chiều xoay của tay), nên xoay tay thế nào bút cũng không quay ngược lại
        Vector3 huong = tayCam.forward;
        Vector3 tay = tayCam.position + Vector3.up * lechDoc;                  // U / I nâng hạ bút (đeo kính thì cứ đưa tay lên xuống)
        if (binh != null && dang != null)
        {
            Vector3 trucBinh = binh.position + Vector3.up * Mathf.Clamp(tay.y - binh.position.y, 0f, dang.height);
            Vector3 veBinh = trucBinh - tay;
            if (veBinh.sqrMagnitude > 0.0001f) huong = veBinh.normalized;
        }
        if (loMuc != null)
            foreach (var lo in loMuc)
                if (lo != null && Vector3.Distance(tay, lo.position) < 0.3f)
                    huong = (lo.position + Vector3.up * 0.03f - tay).normalized;   // tay ở gần lọ mực thì ngòi chúc vào lọ
        Quaternion goc = Quaternion.FromToRotation(Vector3.down, huong);           // trục -Y của bút (phía ngòi) chĩa theo hướng đó
        but.SetPositionAndRotation(tay + huong * 0.03f, goc);
        if (binh == null || dauBut == null || dang == null) return;
        Vector3 p = binh.InverseTransformPoint(dauBut.position);
        if (p.y < 0f || p.y > dang.height) return;
        Vector2 ngang = new Vector2(p.x, p.z);
        float d = ngang.magnitude, r = dang.RadiusAtLocalY(p.y);
        if (d >= r || d < 0.0001f) return;
        Vector2 ra = ngang / d * (r - d + 0.002f);
        but.position += binh.TransformVector(new Vector3(ra.x, 0f, ra.y));
    }

    /// <summary>Đầu bút đang chạm đĩa mực.</summary>
    bool GanDia(Vector3 dau) => LoMucCham(dau) >= 0;

    /// <summary>Ngòi bút đang nhúng trong lọ mực nào (0 lam, 1 nâu), -1 nếu không nhúng.</summary>
    int LoMucCham(Vector3 dau)
    {
        if (loMuc == null) return -1;
        for (int i = 0; i < loMuc.Length; i++)
        {
            if (loMuc[i] == null) continue;
            Vector3 p = loMuc[i].position;                                   // tâm đáy lọ
            float ngang = new Vector2(dau.x - p.x, dau.z - p.z).magnitude;
            if (ngang < 0.045f && dau.y > p.y - 0.01f && dau.y < p.y + 0.07f) return i;   // ngòi phải chạm vào trong miệng lọ
        }
        return -1;
    }

    /// <summary>Hai lọ mực trên bàn vẽ, cạnh đĩa: mực lam (cô-ban) và mực nâu (sắt), có chữ ghi tên.</summary>
    void TaoLoMuc()
    {
        Vector3 goc = diaMau != null ? TamDia() : TamGia() + new Vector3(0.3f, 0f, 0f);
        float matBan = diaMau != null ? BaoDia().max.y : TamGia().y;
        Vector3 ngang = Vector3.Cross(Vector3.up, (TamGia() - goc)).normalized;
        if (ngang.sqrMagnitude < 0.01f) ngang = Vector3.right;
        loMuc = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var lo = new GameObject("LoMuc_" + (i == 0 ? "Lam" : "Nau")).transform;
            lo.position = new Vector3(goc.x, matBan, goc.z) + ngang * (i == 0 ? -0.12f : 0.12f);
            var than = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(than.GetComponent<Collider>());
            than.transform.SetParent(lo, false);
            than.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            than.transform.localScale = new Vector3(0.08f, 0.025f, 0.08f);
            than.GetComponent<Renderer>().material.color = new Color(0.9f, 0.88f, 0.82f);   // lọ sứ trắng
            var muc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(muc.GetComponent<Collider>());
            muc.transform.SetParent(lo, false);
            muc.transform.localPosition = new Vector3(0f, 0.051f, 0f);
            muc.transform.localScale = new Vector3(0.066f, 0.002f, 0.066f);
            muc.GetComponent<Renderer>().material.color = MauLo[i];             // mặt mực
            var ten = BangChu.Tao("TenLoMuc_" + i, lo.position + Vector3.up * 0.14f);
            ten.Viet(i == 0 ? "Mực lam" : "Mực nâu");
            ten.transform.localScale = Vector3.one * 0.5f;
            loMuc[i] = lo;
        }
    }

    /// <summary>Khung bao đĩa mực (lấy theo hình thật, không theo tâm object, vì tâm object có thể nằm chỗ khác).</summary>
    void ChamMuc(int mau)
    {
        mauDangCham = mau;
        mucConLai = 1f;
        if (veNgoi != null) veNgoi.material.color = MauLo[mau];             // ngòi thấm màu mực
    }

    Bounds BaoDia()
    {
        var ve = diaMau.GetComponentInChildren<Renderer>();
        return ve != null ? ve.bounds : new Bounds(diaMau.position, Vector3.one * 0.1f);
    }

    Vector3 TamDia() => diaMau == null ? Vector3.zero : BaoDia().center;

    /// <summary>Đầu bút đang sát mặt bình thì tô hoa văn quanh chỗ đó. Trả về true nếu có chạm.</summary>
    bool ToTaiDauBut()
    {
        Vector3 p = binh.InverseTransformPoint(dauBut.position);
        if (p.y < -0.01f || p.y > dang.height + 0.01f) return false;
        float y = Mathf.Clamp(p.y, 0f, dang.height);
        float r = dang.RadiusAtLocalY(y);
        float d = new Vector2(p.x, p.z).magnitude;
        if (d - r > tamCham + 0.05f || r - d > 0.06f) return false;      // gần mặt ngoài (8 cm), hoặc chạm vào trong một chút
        float u = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f), 1f);
        To(u, y / dang.height, r);
        return true;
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
