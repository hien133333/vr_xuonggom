using TMPro;
using UnityEngine;

/// <summary>
/// Hướng dẫn dưới chân: mũi tên và dòng chữ nằm trên sàn ngay trước chân người chơi,
/// chỉ tới khu vực cần đến tiếp theo kèm số mét ("Tiếp theo: Bàn xoay · 6 m").
/// Tới gần khu vực đó thì tự ẩn. Cúi nhìn xuống là thấy, nhìn thẳng thì không vướng mắt.
///
/// Script này chỉ ĐỌC trạng thái các bước (như AmThanh.cs), không sửa gì; xoá đi thì xưởng vẫn chạy bình thường.
/// Không cần gắn tay: bấm Play là tự chạy.
/// </summary>
public class HuongDanChan : MonoBehaviour
{
    [Tooltip("Bỏ tick để tắt hướng dẫn dưới chân")]
    public bool bat = true;
    [Tooltip("Hướng dẫn nằm cách chân bao nhiêu mét về phía trước")]
    public float truocChan = 0.85f;
    [Tooltip("Đứng cách khu vực cần đến dưới khoảng này (mét) thì ẩn hướng dẫn")]
    public float toiNoi = 2.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void TuChay()
    {
        if (FindAnyObjectByType<HuongDanChan>() == null) new GameObject("HuongDanChan").AddComponent<HuongDanChan>();
    }

    // các bước, tự tìm
    XucDat xucDat; KhuayDat khuayDat; MucHo mucHo; VotTapChat votTapChat; PhoiDat phoiDat; UDat uDat; BocDat bocDat;
    WheelSpin banXoay; ClayFinishPanel bangVuot; PhoiBinh phoiBinh; VeHoaTiet veHoaTiet; TrangMen trangMen; LoNung loNung;
    Transform gianPhoi;
    CanhCua cuaHong;
    bool luonHien;              // bước cần làm ngay tại chỗ (mở cửa): tới gần vẫn hiện
    float lanTimSau;

    Transform goc, muiTen;
    TextMeshPro chu;
    Material vatLieuMuiTen;
    float hien;                 // 0 = ẩn, 1 = hiện (mờ dần cho êm)

    void Start()
    {
        goc = new GameObject("HuongDanChan_Hinh").transform;
        muiTen = TaoMuiTen().transform;
        muiTen.SetParent(goc, false);
        var go = new GameObject("ChuHuongDanChan");
        go.transform.SetParent(goc, false);
        go.transform.localPosition = new Vector3(0f, 0.002f, -0.2f);          // chữ nằm phía gần chân, mũi tên phía trước
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);           // nằm phẳng trên sàn, đọc được khi cúi nhìn
        chu = go.AddComponent<TextMeshPro>();
        ChuDeDoc.chiLamDep.Add(chu); ChuDeDoc.boQuaChongCheo.Add(chu); ChuDeDoc.giuMau.Add(chu);
        ChuDeDoc.LamDep(chu);
        chu.fontSize = 0.6f;
        chu.alignment = TextAlignmentOptions.Center;
        chu.textWrappingMode = TextWrappingModes.Normal;
        chu.rectTransform.sizeDelta = new Vector2(1.1f, 0.3f);
        chu.lineSpacing = -10f;
        chu.text = "";
    }

    GameObject TaoMuiTen()
    {
        var go = new GameObject("MuiTen");
        // mũi tên phẳng: thân + đầu nhọn, chỉ về phía +z
        var v = new[] {
            new Vector3(-0.035f, 0f, 0f), new Vector3(0.035f, 0f, 0f), new Vector3(0.035f, 0f, 0.16f), new Vector3(-0.035f, 0f, 0.16f),
            new Vector3(-0.1f, 0f, 0.16f), new Vector3(0.1f, 0f, 0.16f), new Vector3(0f, 0f, 0.3f) };
        var t = new[] { 0, 3, 2, 0, 2, 1, 4, 6, 5 };
        var m = new Mesh { vertices = v, triangles = t };
        m.RecalculateNormals(); m.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("UI/Default");
        vatLieuMuiTen = new Material(sh);
        if (vatLieuMuiTen.HasProperty("_Surface"))
        {
            vatLieuMuiTen.SetFloat("_Surface", 1f);
            vatLieuMuiTen.SetFloat("_Cull", 0f);
            vatLieuMuiTen.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            vatLieuMuiTen.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            vatLieuMuiTen.SetFloat("_ZWrite", 0f);
            vatLieuMuiTen.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            vatLieuMuiTen.renderQueue = 3000;
        }
        r.sharedMaterial = vatLieuMuiTen;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void TimCacBuoc()
    {
        if (Time.time < lanTimSau) return;
        lanTimSau = Time.time + 1f;
        if (xucDat == null) xucDat = FindAnyObjectByType<XucDat>();
        if (khuayDat == null) khuayDat = FindAnyObjectByType<KhuayDat>();
        if (mucHo == null) mucHo = FindAnyObjectByType<MucHo>();
        if (votTapChat == null) votTapChat = FindAnyObjectByType<VotTapChat>();
        if (phoiDat == null) phoiDat = FindAnyObjectByType<PhoiDat>();
        if (uDat == null) uDat = FindAnyObjectByType<UDat>();
        if (bocDat == null) bocDat = FindAnyObjectByType<BocDat>();
        if (banXoay == null) banXoay = FindAnyObjectByType<WheelSpin>();
        if (bangVuot == null) bangVuot = FindAnyObjectByType<ClayFinishPanel>();
        if (phoiBinh == null) phoiBinh = FindAnyObjectByType<PhoiBinh>();
        if (veHoaTiet == null) veHoaTiet = FindAnyObjectByType<VeHoaTiet>();
        if (trangMen == null) trangMen = FindAnyObjectByType<TrangMen>();
        if (loNung == null) loNung = FindAnyObjectByType<LoNung>();
        if (cuaHong == null)
            foreach (var c in FindObjectsByType<CanhCua>(FindObjectsSortMode.None))
                if (c != null && c.name.StartsWith("SM_CanhCua")) { cuaHong = c; break; }
        if (gianPhoi == null)
        {
            var g = GameObject.Find("28_GianPhoiNgoaiTroi");
            if (g == null) g = GameObject.Find("13_GianPhoi");
            if (g != null) gianPhoi = g.transform;
        }
    }

    /// <summary>Bước hiện tại: tên khu vực, việc cần làm và chỗ cần đến. Sai nếu đã xong hết.</summary>
    bool BuocTiepTheo(out string khu, out string viec, out Vector3 cho)
    {
        khu = viec = ""; cho = Vector3.zero; luonHien = false;
        if (xucDat != null && !xucDat.DaXong)
        { khu = "Bể đánh đất"; viec = xucDat.DangCoDat ? "đổ đất vào bể" : "xúc đất thô ở đống đất"; cho = Giua(xucDat.DangCoDat ? xucDat.matBe : xucDat.dongDat); return true; }
        if (khuayDat != null && !khuayDat.DaXong)
        { khu = "Bể đánh đất"; viec = "khuấy cho đất tan"; cho = Giua(khuayDat.matBe); return true; }
        if (mucHo != null && !mucHo.DaXong)
        { khu = mucHo.DangCoHo ? "Sàng lọc" : "Bể đánh đất"; viec = mucHo.DangCoHo ? "đổ hồ qua sàng" : "múc hồ đất"; cho = Giua(mucHo.DangCoHo ? mucHo.sang : mucHo.matBeDanh); return true; }
        if (votTapChat != null && !votTapChat.DaXong)
        { khu = "Bể lắng"; viec = "cất sàng, vớt lá và rễ"; cho = Giua(votTapChat.matBeLang); return true; }
        if (phoiDat != null && !phoiDat.DaXong)
        { khu = phoiDat.DangCoDat ? "Bể phơi" : "Bể lắng"; viec = phoiDat.DangCoDat ? "đổ đất lắng sang bể phơi" : "bơm nước, xúc đất lắng"; cho = Giua(phoiDat.DangCoDat ? phoiDat.matBePhoi : phoiDat.matBeLang); return true; }
        if (uDat != null && !uDat.DaXong)
        { khu = "Bể ủ"; viec = "bốc đất khô bỏ vào bể ủ"; cho = Giua(uDat.matBeU); return true; }
        if (bocDat != null && !bocDat.DaXong && banXoay != null)
        { khu = "Bàn xoay"; viec = "mang cục đất vào bàn xoay"; cho = Giua(banXoay.platter != null ? banXoay.platter : banXoay.transform); return true; }
        if (bangVuot != null && !bangVuot.Finished && banXoay != null)
        { khu = "Bàn xoay"; viec = "vuốt gốm theo phiếu mẫu"; cho = Giua(banXoay.platter != null ? banXoay.platter : banXoay.transform); return true; }
        if (phoiBinh != null && !phoiBinh.DaXong && gianPhoi != null)
        { khu = "Giàn phơi"; viec = "mang bình ra phơi"; cho = Giua(gianPhoi); return true; }
        if (veHoaTiet != null && !veHoaTiet.DaXong && veHoaTiet.giaXoay != null)
        { khu = "Bàn vẽ"; viec = "vẽ họa tiết"; cho = Giua(veHoaTiet.giaXoay); return true; }
        if (trangMen != null && !trangMen.DaXong && trangMen.chumMen != null && trangMen.chumMen.Length > 0 && trangMen.chumMen[0] != null)
        { khu = "Chum men"; viec = "tráng men"; cho = Giua(trangMen.chumMen[0]); return true; }
        if (loNung != null && loNung.trangThai != LoNung.TrangThai.Xong)
        {
            // tráng men xong, còn ở trong nhà xưởng mà cửa hông đóng: dẫn ra cửa trước, mở cửa rồi mới ra lò
            Camera mat = Camera.main;
            if (cuaHong != null && !cuaHong.DangMo && mat != null && loNung.trangThai == LoNung.TrangThai.ChoBinh)
            {
                Vector3 cua = Giua(cuaHong.transform), lo = Giua(loNung.transform), dau = mat.transform.position;
                float denCua = Vector2.Distance(new Vector2(dau.x, dau.z), new Vector2(cua.x, cua.z));
                float cuaDenLo = Vector2.Distance(new Vector2(cua.x, cua.z), new Vector2(lo.x, lo.z));
                float denLo = Vector2.Distance(new Vector2(dau.x, dau.z), new Vector2(lo.x, lo.z));
                if (denLo > cuaDenLo - 0.3f)                                    // người chơi còn ở phía trong cửa
                {
                    khu = "Cửa hông"; cho = cua;
                    bool phim = ThietBi.HienPhim;
                    viec = denCua > toiNoi ? "ra cửa hông để tới lò nung"
                         : "đặt bình xuống, " + (phim ? "bấm O hoặc trỏ tia vào cánh cửa để mở" : "trỏ tia vào cánh cửa + bóp cò để mở");
                    luonHien = true;
                    return true;
                }
            }
            khu = "Lò nung"; viec = "mang bình ra lò nung"; cho = Giua(loNung.transform); return true;
        }
        return false;
    }

    static Vector3 Giua(Transform t)
    {
        if (t == null) return Vector3.zero;
        var r = t.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : t.position;
    }

    void LateUpdate()
    {
        if (goc == null) return;
        TimCacBuoc();
        Camera mat = Camera.main;
        string khu = "", viec = ""; Vector3 cho = Vector3.zero;
        bool co = bat && mat != null && BuocTiepTheo(out khu, out viec, out cho);
        float xa = 0f;
        Vector3 huong = Vector3.forward;
        if (co)
        {
            Vector3 dau = mat.transform.position;
            Vector3 toi = cho - dau; toi.y = 0f;
            xa = toi.magnitude;
            co = xa > toiNoi || luonHien;
            if (co)
            {
                huong = xa > 0.01f ? toi / xa : huong;
                chu.text = xa > toiNoi ? $"Tiếp theo: {khu}  ·  {Mathf.RoundToInt(xa)} m\n<size=70%>{viec}</size>"
                                       : $"{khu}\n<size=70%>{viec}</size>";
            }
        }
        hien = Mathf.MoveTowards(hien, co ? 1f : 0f, Time.deltaTime * 2.5f);
        goc.gameObject.SetActive(hien > 0.01f);
        if (hien <= 0.01f || mat == null) return;

        // đặt trên sàn, trước chân, theo hướng người chơi đang nhìn
        Vector3 nhin = mat.transform.forward; nhin.y = 0f;
        if (nhin.sqrMagnitude < 0.001f) nhin = mat.transform.up; nhin.y = 0f;
        nhin.Normalize();
        Vector3 chan = mat.transform.position;
        float san = MatSan(chan);
        Vector3 den = new Vector3(chan.x, san + 0.015f, chan.z) + nhin * truocChan;
        goc.position = (goc.position - den).sqrMagnitude > 4f ? den : Vector3.Lerp(goc.position, den, 1f - Mathf.Exp(-8f * Time.deltaTime));
        goc.rotation = Quaternion.Slerp(goc.rotation, Quaternion.LookRotation(nhin, Vector3.up), 1f - Mathf.Exp(-8f * Time.deltaTime));
        // mũi tên chỉ về khu vực cần đến (so với hướng đang nhìn)
        muiTen.localPosition = new Vector3(0f, 0.004f, 0.08f);
        muiTen.rotation = Quaternion.LookRotation(huong, Vector3.up);
        Color mau = new Color(1f, 1f, 1f, 0.85f * hien);
        if (vatLieuMuiTen.HasProperty("_BaseColor")) vatLieuMuiTen.SetColor("_BaseColor", mau);
        vatLieuMuiTen.color = mau;
        chu.color = new Color(1f, 1f, 1f, hien);
    }

    /// <summary>Độ cao mặt sàn dưới chân: lấy theo người chơi (XR Origin), không có thì dò tia xuống.</summary>
    CharacterController cc;
    float MatSan(Vector3 dau)
    {
        if (cc == null) cc = FindAnyObjectByType<CharacterController>();
        if (cc != null) return cc.transform.position.y;
        if (Physics.Raycast(dau, Vector3.down, out RaycastHit h, 3f, ~0, QueryTriggerInteraction.Ignore)) return h.point.y;
        return dau.y - 1.6f;
    }
}
