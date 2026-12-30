using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bình khô rồi thì đem tráng men: chọn một chum, nhúng bình xuống cho men phủ kín, đặt lên giá xoay cho ráo,
/// rồi cầm mút lau sạch men dưới chân bình (men dính ở chân thì khi nung bình sẽ dính chặt vào chỗ kê).
/// Gắn lên bàn vẽ men 03_BanVeMen.
/// </summary>
public class TrangMen : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Vật có script Phoi Binh, để biết bình đã khô chưa")]
    public PhoiBinh phoiBinh;
    [Tooltip("Bước vẽ hoa tiết (nằm giữa phơi và tráng men). Để trống thì tự tìm; không có thì bỏ qua")]
    public VeHoaTiet veHoaTiet;
    [Tooltip("Các chum đựng men: SM_ChumMen. Để trống thì lúc Play script tự tìm")]
    public Transform[] chumMen;
    [Tooltip("Mặt giá xoay để đặt bình cho ráo men: SM_GiaXoay")]
    public Transform giaXoay;
    [Tooltip("Miếng mút để lau chân bình: SM_MutLau")]
    public Transform mutLau;

    [Header("Màu men, theo thứ tự các chum")]
    public string[] tenMen = { "Men trắng", "Men ngọc", "Men nâu" };
    public Color[] mauMen = { new Color(0.95f, 0.93f, 0.87f), new Color(0.42f, 0.62f, 0.52f), new Color(0.62f, 0.37f, 0.13f) };

    [Header("Luật chơi")]
    [Range(0.3f, 1f), Tooltip("Nhúng ngập bao nhiêu phần bình thì tính là phủ kín. Càng nhỏ càng dễ")]
    public float phanPhaiNgap = 0.85f;
    [Tooltip("Thả tay cách giá xoay bao nhiêu mét thì bình vẫn vào giá. Càng lớn càng dễ")]
    public float tamTha = 0.9f;
    [Tooltip("Mút cách chân bình bao nhiêu mét thì tính là đang lau. Càng lớn càng dễ")]
    public float tamLau = 0.14f;
    [Tooltip("Dời miếng mút ra mép bàn bao xa, vì chỗ cũ bị cái cốc nước che")]
    public Vector3 doiMut = new Vector3(0.23f, 0f, -0.37f);
    [Tooltip("Chờ mấy giây thì men ráo")]
    public float giayRao = 4f;
    [Tooltip("Việc sẽ làm khi tráng men xong, ví dụ mở bước nung")]
    public UnityEvent khiXong;

    public bool DaXong { get; private set; }
    public string TenMenDaChon { get; private set; }
    public Material Men { get; private set; }           // vật liệu lớp men trên bình, bước nung sẽ đổi nó cho bóng lên
    public BangChu Bang { get; private set; }           // dòng chữ phía trên giá xoay

    const float LongChum = 0.2f;                        // giữa bình cách giữa chum chừng này thì đang ở trong lòng chum

    Transform binh;
    ClayLathe dang;                                     // dáng bình: có bao nhiêu tầng, bao nhiêu múi
    XRGrabInteractable camBinh, camMut;
    Renderer[] matMen;                                  // mặt nước men trong từng chum
    BangChu chuChum;                                    // dòng chữ phía trên các chum
    int chumDangDung = -1;
    Vector3 choMut;                                     // chỗ miếng mút nằm khi không cầm
    Quaternion gocMut;
    bool daCam, daPhuKin, daLenGia, dangRoi;

    // Lớp men là một lưới mỏng bọc ngoài bình, chỗ nào đã nhúng thì chỗ đó mới hiện
    Mesh luoiMen;
    Vector3[] dinhBinh;
    int[] tamGiacBinh;
    bool[] coMen;
    readonly List<int> tamGiacMen = new List<int>();

    // Chạy một lần lúc gắn script: tự tìm các món theo tên.
    void Reset()
    {
        phoiBinh = FindAnyObjectByType<PhoiBinh>();
        giaXoay = Tim("SM_GiaXoay");
        mutLau = Tim("SM_MutLau");
        chumMen = TimChum();
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    /// <summary>Tìm mọi chum trong scene, chum gần bàn vẽ nhất đứng đầu.</summary>
    Transform[] TimChum()
    {
        var chum = new List<Transform>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == "SM_ChumMen") chum.Add(t);
        chum.Sort((a, b) => (a.position - transform.position).sqrMagnitude.CompareTo((b.position - transform.position).sqrMagnitude));
        return chum.ToArray();
    }

    // Kịch bản của cả bước, đọc từ trên xuống.
    IEnumerator Start()
    {
        if (chumMen == null || chumMen.Length == 0 || System.Array.IndexOf(chumMen, null) >= 0) chumMen = TimChum();
        if (chumMen.Length == 0) { Debug.LogError("Chưa có chum men nào. Hãy kéo model 29_ChumMen vào scene", this); yield break; }
        PhaMen();
        while (!phoiBinh.DaXong) yield return null;                     // chờ phơi khô
        if (veHoaTiet == null) veHoaTiet = FindAnyObjectByType<VeHoaTiet>();
        while (veHoaTiet != null && veHoaTiet.isActiveAndEnabled && !veHoaTiet.DaXong) yield return null;   // chờ vẽ hoa tiết xong (vẽ dưới men)

        ChuanBiBinh();
        if (veHoaTiet == null) phoiBinh.Bang.Viet("Bình khô rồi, cầm lên đem đi tráng men");
        while (!daCam) yield return null;

        phoiBinh.Bang.Viet("");
        Vector3 giua = Vector3.zero;
        foreach (Transform c in chumMen) giua += c.position / chumMen.Length;
        giua -= Vector3.ProjectOnPlane(binh.position - giua, Vector3.up).normalized * 0.4f;     // treo phía sau chum, cúi xuống nhúng không bị chữ che mặt
        chuChum = BangChu.Tao("ChuChumMen", giua + Vector3.up * 1.4f);
        chuChum.Viet("Chọn một chum, nhúng bình xuống men");
        DauCho dau = DauCho.Tao("DauChoChumMen", giua + Vector3.up * 1.1f);
        while (!daPhuKin) yield return null;                            // nhúng: xem Update

        Destroy(dau.gameObject);
        chuChum.Viet("Men phủ kín rồi, đặt bình lên giá xoay");
        Bang = BangChu.Tao("ChuGiaXoay", TamGia() + Vector3.up * 0.75f);
        Bang.Viet("Đặt bình lên giá xoay");
        dau = DauCho.Tao("DauChoGiaXoay", TamGia() + Vector3.up * 0.5f);
        while (!daLenGia) yield return null;                            // đặt lên giá: xem KhiTha

        Destroy(dau.gameObject);
        chuChum.Viet("");
        yield return RaoMen();
        yield return LauChan();

        DaXong = true;
        camBinh.enabled = true;                                         // cầm được bình để mang ra lò nung
        Bang.Viet("Tráng men xong, đem đi nung!");
        Debug.Log("Xong bước tráng men: " + TenMenDaChon);
        khiXong.Invoke();
    }

    /// <summary>Đổ mỗi chum một màu men, treo tên men, và dựng vỏ để người chơi không đi xuyên qua chum.</summary>
    void PhaMen()
    {
        matMen = new Renderer[chumMen.Length];
        voChum = new Collider[chumMen.Length];
        for (int i = 0; i < chumMen.Length; i++)
        {
            foreach (Renderer r in chumMen[i].parent.GetComponentsInChildren<Renderer>())
                if (r.name == "SM_MatMen") matMen[i] = r;
            matMen[i].material.color = mauMen[i % mauMen.Length];
            matMen[i].material.SetFloat("_Smoothness", 0.85f);

            BangChu ten = BangChu.Tao("TenChum" + (i + 1), chumMen[i].position + Vector3.up * 0.7f);
            ten.transform.localScale = Vector3.one * 0.6f;
            ten.Viet(tenMen[i % tenMen.Length]);

            var vo = new GameObject("VoChum" + (i + 1)).AddComponent<CapsuleCollider>();
            voChum[i] = vo;
            vo.transform.position = chumMen[i].position;
            vo.center = Vector3.up * 0.28f;
            vo.radius = 0.28f;
            vo.height = 0.56f;
        }
    }

    /// <summary>Cho cầm lại cái bình đang nằm trên giàn, và bọc sẵn lớp men (chưa hiện chỗ nào).</summary>
    void ChuanBiBinh()
    {
        phoiBinh.enabled = false;                                       // bước phơi hết việc, từ giờ thả tay là do script này lo
        dang = phoiBinh.bangVuotGom.clay;
        binh = dang.transform;
        var banXoay = FindAnyObjectByType<XRSocketInteractor>();
        if (banXoay != null) banXoay.socketActive = false;              // đi ngang thì bàn xoay không hút bình về nữa

        camBinh = binh.GetComponent<XRGrabInteractable>();
        var quai = new GameObject("ChoCamMieng").transform;             // cầm ở miệng bình, để nhúng mà tay không chạm men
        quai.SetParent(binh, false);
        quai.localPosition = Vector3.up * dang.height;
        camBinh.attachTransform = quai;
        camBinh.trackRotation = false;                                  // bình luôn đứng thẳng, dễ nhúng
        camBinh.throwOnDetach = false;
        camBinh.selectEntered.AddListener(KhiCam);
        camBinh.selectExited.AddListener(KhiTha);
        camBinh.enabled = true;

        Mesh luoiBinh = binh.GetComponent<MeshFilter>().mesh;
        dinhBinh = luoiBinh.vertices;
        tamGiacBinh = luoiBinh.triangles;
        coMen = new bool[dinhBinh.Length];
        Vector3[] huong = luoiBinh.normals;
        for (int v = 0; v + dang.segments < huong.Length - 2; v += dang.segments + 1)               // hai mép nối của mỗi vòng phải cùng hướng, không thì lớp men hở một khe
            huong[v] = huong[v + dang.segments] = (huong[v] + huong[v + dang.segments]).normalized;
        var dinhMen = new Vector3[dinhBinh.Length];
        for (int v = 0; v < dinhMen.Length; v++) dinhMen[v] = dinhBinh[v] + huong[v] * 0.001f;      // men dày 1 mm
        luoiMen = new Mesh { name = "LopMen" };
        luoiMen.vertices = dinhMen;
        luoiMen.normals = huong;
        var ao = new GameObject("LopMen");
        ao.transform.SetParent(binh, false);
        ao.AddComponent<MeshFilter>().sharedMesh = luoiMen;
        Men = new Material(matMen[0].sharedMaterial);
        ao.AddComponent<MeshRenderer>().sharedMaterial = Men;
    }

    void Update()
    {
        if (!daCam || daPhuKin) return;
        int i = ChumGan(binh.position, LongChum);
        if (i < 0 || binh.position.y >= matMen[i].transform.position.y) return;     // chưa chạm mặt men

        if (i != chumDangDung)                                          // đổi ý sang chum khác thì tráng lại từ đầu
        {
            chumDangDung = i;
            System.Array.Clear(coMen, 0, coMen.Length);
            TenMenDaChon = tenMen[i % tenMen.Length];
            Men.color = matMen[i].sharedMaterial.color;
        }
        float phan = PhuMen(matMen[i].transform.position.y);
        daPhuKin = phan >= phanPhaiNgap;
        if (daPhuKin)
        {
            for (int v = 0; v < coMen.Length; v++) coMen[v] = true;
            VeLopMen();
            Debug.Log("Đã nhúng kín bình vào chum " + TenMenDaChon);
        }
        else if (chuChum != null) chuChum.Viet("Nhúng sâu thêm: " + Mathf.RoundToInt(phan / phanPhaiNgap * 100f) + "%");
    }

    /// <summary>Phần bình nằm dưới mặt men thì dính men. Trả về phần mặt ngoài đã có men, từ 0 đến 1.</summary>
    float PhuMen(float caoMatMen)
    {
        int moiVong = dang.segments + 1, soNgoai = dang.rings * moiVong;    // ClayLathe xếp các vòng mặt ngoài trước, lòng bình sau
        int dem = 0;
        bool themMoi = false;
        for (int v = 0; v < soNgoai; v++)
        {
            if (!coMen[v] && binh.TransformPoint(dinhBinh[v]).y < caoMatMen) coMen[v] = themMoi = true;
            if (coMen[v]) dem++;
        }
        if (themMoi) VeLopMen();
        return (float)dem / soNgoai;
    }

    /// <summary>Chỉ vẽ những mảnh mà cả ba góc đều đã dính men.</summary>
    void VeLopMen()
    {
        tamGiacMen.Clear();
        for (int t = 0; t < tamGiacBinh.Length; t += 3)
        {
            int a = tamGiacBinh[t], b = tamGiacBinh[t + 1], c = tamGiacBinh[t + 2];
            if (!coMen[a] || !coMen[b] || !coMen[c]) continue;
            tamGiacMen.Add(a);
            tamGiacMen.Add(b);
            tamGiacMen.Add(c);
        }
        luoiMen.SetTriangles(tamGiacMen, 0);
    }

    /// <summary>Số thứ tự của chum nằm ngay dưới một chỗ, không có thì trả về -1.</summary>
    int ChumGan(Vector3 cho, float tam)
    {
        for (int i = 0; i < chumMen.Length; i++)
        {
            Vector3 cach = cho - chumMen[i].position;
            cach.y = 0f;
            if (cach.magnitude < tam) return i;
        }
        return -1;
    }

    /// <summary>Điểm giữa mặt trên của giá xoay, chỗ chân bình đứng.</summary>
    Vector3 TamGia()
    {
        Bounds b = giaXoay.GetComponent<Renderer>().bounds;
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    Collider[] voChum;                    // vỏ va chạm của từng chum men

    void KhiCam(SelectEnterEventArgs e)
    {
        daCam = true;
        if (voChum != null) foreach (var v in voChum) if (v != null) v.enabled = true;   // vớt bình ra rồi thì bật lại vỏ chum
    }

    void KhiTha(SelectExitEventArgs e)
    {
        if (!isActiveAndEnabled || dangRoi || e.isCanceled) return;
        if (DaXong)
        {
            // tráng men xong: thả vào lò thì chỗ đặt bình trong lò tự giữ; thả chỗ khác thì bình rơi xuống, nhặt lại được
            foreach (var s in FindObjectsByType<XRSocketInteractor>(FindObjectsSortMode.None))
                if (s.socketActive && s.isActiveAndEnabled && Vector3.Distance(s.transform.position, binh.position) < 0.45f) return;
            StartCoroutine(XuongDat(binh.position));
            return;
        }
        int i = ChumGan(binh.position, 0.34f);
        Vector3 cachGia = binh.position - TamGia();
        cachGia.y = 0f;
        if (i >= 0) StartCoroutine(TuNhung(i));
        else if (daPhuKin && cachGia.magnitude < tamTha) StartCoroutine(LenGia());
        else StartCoroutine(XuongDat(binh.position));
    }

    /// <summary>Thả tay ngay trên miệng chum: bình tự chìm vào men, rồi trồi lên đứng cạnh chum, phía người chơi.</summary>
    IEnumerator TuNhung(int i)
    {
        Vector3 giua = chumMen[i].position, matNuoc = new Vector3(giua.x, matMen[i].transform.position.y, giua.z);
        if (!daPhuKin)
        {
            yield return Bay(matNuoc + Vector3.up * 0.1f, 0.3f);
            yield return Bay(matNuoc + Vector3.down * (dang.height + 0.01f), 1.2f);
        }
        // nhúng xong: bình nổi lên, miệng ló khỏi mặt men, nằm yên trong chum chờ người chơi tự tay vớt ra
        yield return Bay(matNuoc + Vector3.down * Mathf.Max(0f, dang.height - 0.05f), 0.6f);
        if (voChum != null && i < voChum.Length && voChum[i] != null) voChum[i].enabled = false;   // vỏ chum không chắn tia tay khi vớt bình
        camBinh.enabled = true;
    }

    /// <summary>Chỗ trống trên sàn cạnh chum, ưu tiên phía người chơi đứng, không đè lên chum khác.</summary>
    Vector3 CanhChum(Vector3 giua)
    {
        Vector3 veNguoi = Vector3.ProjectOnPlane(Camera.main.transform.position - giua, Vector3.up).normalized * 0.45f;
        foreach (float goc in new[] { 0f, 45f, -45f, 90f, -90f, 135f, -135f })
        {
            Vector3 cho = giua + Quaternion.Euler(0f, goc, 0f) * veNguoi;
            if (ChumGan(cho, 0.4f) < 0) return cho;
        }
        return giua + veNguoi;
    }

    IEnumerator LenGia()
    {
        yield return Bay(TamGia() + Vector3.up * 0.12f, 0.35f);         // vào phía trên giá rồi mới hạ, khỏi xuyên qua bàn
        yield return Bay(TamGia(), 0.25f);
        daLenGia = true;                                                // lên giá rồi thì để yên, không cầm lại
    }

    /// <summary>Thả giữa đường thì bình đứng ngay dưới chỗ thả, nhặt lên đi tiếp.</summary>
    IEnumerator XuongDat(Vector3 tu)
    {
        RaycastHit[] cham = Physics.RaycastAll(tu + Vector3.up * 0.1f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(cham, (a, b) => a.distance.CompareTo(b.distance));
        Vector3 den = tu;
        foreach (RaycastHit c in cham)
        {
            if (c.collider.transform.IsChildOf(binh) || c.collider is CharacterController) continue;
            den = c.point;
            break;
        }
        yield return Bay(den, 0.35f);
        camBinh.enabled = true;
    }

    /// <summary>Đưa bình tới một chỗ, trong lúc đó không cầm được.</summary>
    IEnumerator Bay(Vector3 den, float giay)
    {
        dangRoi = true;
        camBinh.enabled = false;
        binh.GetComponent<Rigidbody>().isKinematic = true;              // đứng yên, không lăn không đổ
        Vector3 tu = binh.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / giay)
        {
            binh.position = Vector3.Lerp(tu, den, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        binh.position = den;
        dangRoi = false;
    }

    /// <summary>Men ướt thì bóng, ráo rồi thì mờ và nhạt đi như phủ phấn.</summary>
    IEnumerator RaoMen()
    {
        Debug.Log("Đã đặt bình lên giá xoay");
        Color uot = Men.color, kho = Color.Lerp(uot, Color.white, 0.2f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / giayRao)
        {
            Bang.Viet("Chờ men ráo: " + Mathf.CeilToInt((1f - t) * giayRao) + " giây");
            Men.color = Color.Lerp(uot, kho, t);
            Men.SetFloat("_Smoothness", Mathf.Lerp(0.85f, 0.15f, t));
            yield return null;
        }
    }

    /// <summary>Chạm mút vào chân bình thì giá tự xoay, lau hết một vòng là xong.</summary>
    IEnumerator LauChan()
    {
        ChuanBiMut();
        yield return MutVeCho();
        DauCho dau = DauCho.Tao("DauChoMut", mutLau.position + Vector3.up * 0.3f);
        int mui = dang.segments, sach = 0;
        var daLau = new bool[mui];
        while (sach < mui)
        {
            if (camMut.isSelected && dau != null) { Destroy(dau.gameObject); dau = null; }
            Bang.Viet(!camMut.isSelected ? "Cầm miếng mút trên bàn lên"
                : sach == 0 ? "Chạm mút vào chân bình" : "Lau sạch chân bình: " + Mathf.RoundToInt(100f * sach / mui) + "%");
            if (camMut.isSelected && MutChamChan())
            {
                float goc = 110f * Time.deltaTime;
                binh.Rotate(0f, goc, 0f, Space.World);
                giaXoay.RotateAround(TamGia(), Vector3.up, goc);
                sach = LauMui(daLau);
            }
            yield return null;
        }
        if (dau != null) Destroy(dau.gameObject);
    }

    bool MutChamChan()
    {
        Vector3 cach = mutLau.GetComponent<Renderer>().bounds.center - binh.position;
        float ngang = new Vector2(cach.x, cach.z).magnitude;
        return ngang < dang.radii[0] + tamLau && Mathf.Abs(cach.y) < tamLau;
    }

    /// <summary>Lau những múi chân bình đang quay về phía miếng mút. Trả về số múi đã sạch.</summary>
    int LauMui(bool[] daLau)
    {
        Vector3 huongMut = Vector3.ProjectOnPlane(mutLau.GetComponent<Renderer>().bounds.center - binh.position, Vector3.up);
        int moiVong = dang.segments + 1, dem = 0;
        bool themMoi = false;
        for (int s = 0; s < daLau.Length; s++)
        {
            Vector3 huongMui = binh.TransformVector(new Vector3(dinhBinh[s].x, 0f, dinhBinh[s].z));
            if (!daLau[s] && Vector3.Angle(huongMui, huongMut) < 20f)
            {
                daLau[s] = themMoi = true;
                for (int vong = 0; vong < dang.rings && (vong == 0 || dinhBinh[vong * moiVong].y < 0.012f); vong++)
                {
                    coMen[vong * moiVong + s] = false;                  // sạch men, lộ đất
                    if (s == 0) coMen[vong * moiVong + dang.segments] = false;      // điểm cuối vòng trùng chỗ với điểm đầu
                }
            }
            if (daLau[s]) dem++;
        }
        if (themMoi) VeLopMen();
        return dem;
    }

    /// <summary>Làm cho miếng mút cầm được. Buông tay thì mút tự bay về chỗ cũ, không lo rơi mất.</summary>
    void ChuanBiMut()
    {
        foreach (Collider cu in mutLau.GetComponents<Collider>()) cu.enabled = false;
        var vo = mutLau.gameObject.AddComponent<BoxCollider>();         // vỏ tự ôm vừa miếng mút
        vo.size *= 1.6f;                                                // rộng hơn cho dễ chỉ trúng
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        if (nguoiChoi != null) Physics.IgnoreCollision(vo, nguoiChoi);
        var than = mutLau.gameObject.AddComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;

        choMut = mutLau.position + doiMut;
        gocMut = mutLau.rotation;
        var quai = new GameObject("ChoCamMut").transform;               // cầm ngay giữa miếng mút, mút nằm ngang theo tay
        quai.SetPositionAndRotation(mutLau.GetComponent<Renderer>().bounds.center, Quaternion.identity);
        quai.SetParent(mutLau, true);
        camMut = mutLau.gameObject.AddComponent<XRGrabInteractable>();
        camMut.attachTransform = quai;
        camMut.throwOnDetach = false;
        camMut.trackScale = false;
        camMut.farAttachMode = InteractableFarAttachMode.Near;          // chỉ từ xa thì mút bay về tay
        camMut.selectExited.AddListener(e => { if (isActiveAndEnabled && !e.isCanceled) StartCoroutine(MutVeCho()); });
    }

    IEnumerator MutVeCho()
    {
        Vector3 tu = mutLau.position;
        Quaternion gocTu = mutLau.rotation;
        for (float t = 0f; t < 1f && !camMut.isSelected; t += Time.deltaTime / 0.4f)
        {
            mutLau.SetPositionAndRotation(Vector3.Lerp(tu, choMut, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.1f, Quaternion.Slerp(gocTu, gocMut, t));
            yield return null;
        }
        if (!camMut.isSelected) mutLau.SetPositionAndRotation(choMut, gocMut);
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như bình đã phơi khô")]
    void BoQua()
    {
        phoiBinh.BoQuaPhoi();
    }
}
