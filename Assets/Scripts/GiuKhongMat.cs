using UnityEngine;

/// <summary>
/// Sàn vô hình cho đất: đất rơi, văng đi đâu trong xưởng cũng nằm lại trên sàn,
/// người chơi phải đi tới nhặt lên. Chỉ chặn trường hợp đất rơi XUYÊN qua sàn
/// (chỗ sàn không có collider), lúc đó đất dừng lại đúng ở mặt sàn, ngay chỗ nó rơi.
/// Mặt sàn = chỗ chân người chơi đang đứng.
/// NoiLuong và ClayFinishPanel tự gắn script này, không cần gắn tay.
/// </summary>
public class GiuKhongMat : MonoBehaviour
{
    [Tooltip("Ma sát với sàn: càng lớn thì đất lăn càng nhanh dừng")]
    public float maSat = 4f;
    [Tooltip("Thấp hơn chỗ chân người chơi bao nhiêu mét mới coi là lọt sàn. Sân thấp hơn nền nhà một chút vẫn là bình thường")]
    public float thapHonSan = 0.3f;

    Rigidbody than;
    Renderer hinh;
    UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable cam;
    bool daCaiCam;

    /// <summary>
    /// Đang cầm trên tay thì đất vẫn va chạm với sàn, tấm bạt, bàn...: tay đi xuyên qua được (tay thật mà),
    /// nhưng cục đất bị chặn lại ở bề mặt chứ không chui xuống dưới rồi biến mất.
    /// (XR gọi là "Velocity Tracking": vật được kéo theo tay bằng vật lý thay vì dịch chuyển thẳng tới tay.)
    /// </summary>
    void CaiCachCam()
    {
        daCaiCam = true;
        if (cam.isSelected) { daCaiCam = false; return; }       // đổi lúc đang cầm thì đợi thả ra rồi đổi
        cam.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.VelocityTracking;
        cam.throwOnDetach = false;                              // thả tay thì rơi thẳng xuống
        if (danHoi) DatVatLieuNay();
        // kính VR vẽ 72-120 hình/giây, vật lý chỉ tính 50 lần/giây: làm mượt để đất trên tay không bị giật
        var tb = GetComponent<Rigidbody>();
        if (tb != null) tb.interpolation = RigidbodyInterpolation.Interpolate;
        // không va vào người chơi (không đẩy người, không bị kẹt vào thân)
        if (thanNguoiChoi != null)
            foreach (var vo in GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(vo, thanNguoiChoi);
    }
    static Transform chanNguoiChoi;
    static CharacterController thanNguoiChoi;

    void Start()
    {
        TimNguoiChoi();
        BatVaChamLienTuc();
    }

    /// <summary>
    /// Đất nhỏ rơi nhanh có thể "nhảy" qua mặt sàn mỏng giữa hai khung hình vật lý (lọt sàn).
    /// Bật va chạm liên tục để Unity kiểm tra cả đoạn đường rơi.
    /// </summary>
    void BatVaChamLienTuc()
    {
        if (than == null) than = GetComponent<Rigidbody>();
        if (than != null && than.collisionDetectionMode == CollisionDetectionMode.Discrete)
            than.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    static void TimNguoiChoi()
    {
        if (chanNguoiChoi != null) return;
        thanNguoiChoi = FindAnyObjectByType<CharacterController>();
        if (thanNguoiChoi != null) { chanNguoiChoi = thanNguoiChoi.transform; return; }
        var goc = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (goc != null) chanNguoiChoi = goc.transform;
    }

    /// <summary>Độ cao mặt sàn (chỗ chân người chơi).</summary>
    static float MatSan()
    {
        if (thanNguoiChoi != null)
            return thanNguoiChoi.transform.position.y + thanNguoiChoi.center.y - thanNguoiChoi.height * 0.5f;
        return chanNguoiChoi.position.y;
    }

    void FixedUpdate() => ChanSan(true);
    void LateUpdate()
    {
        ChanSan(false);   // cả với đất di chuyển bằng script (không dùng vật lý)
        BepKhiRoi();
    }

    // ---- Rơi xuống thì bẹp (bẹp luôn, không trở lại), rơi càng cao càng bẹp nhiều ----
    // Đất dẻo chạm đất thì bẹp xuống, phình ra hai bên, rung nhẹ một chút rồi NẰM BẸP như vậy.
    // Rơi nhiều lần thì bẹp dần thêm (có giới hạn). Khối đất vuốt bị bẹp thật trong hình dạng đất,
    // nên đặt lên bàn xoay sẽ là một cục đất dẹt, lệch tâm, phải vuốt định tâm lại.
    [Header("Bẹp khi rơi")]
    [Tooltip("Bật hiệu ứng đất bẹp khi rơi xuống")]
    public bool danHoi = true;
    [Tooltip("Mỗi 1 m/s tốc độ chạm đất thì bẹp thêm bao nhiêu (0,06 = thấp đi 6%)")]
    public float bepMoiMetGiay = 0.06f;
    [Tooltip("Một lần rơi bẹp nhiều nhất bao nhiêu (0,35 = thấp đi 35%)")]
    public float bepToiDa = 0.35f;
    [Tooltip("Rơi nhiều lần thì cục đất thấp nhất còn bao nhiêu so với lúc đầu")]
    public float bepTongToiDa = 0.45f;
    [Tooltip("Độ nảy vật lý (0 = không nảy). Đất dẻo nên để rất thấp")]
    [Range(0f, 1f)] public float doNay = 0.05f;

    /// <summary>Chiều cao còn lại so với lúc đầu sau các lần rơi (1 = chưa bẹp). NoiLuong chuyển độ bẹp này sang khối đất vuốt.</summary>
    public float HeSoBep { get; private set; } = 1f;

    Vector3 viTriTruoc, coGocRung, coVuaDat;
    Transform vatRung;
    float vanTocTruoc, tRung = -1f, bienDoRung;
    bool coViTriTruoc;
    ClayLathe lathe;

    /// <summary>Phần nhìn thấy để làm bẹp: lớp vỏ "VoDat" nếu có (cục đất của bước bốc đất), không thì chính nó.</summary>
    Transform HinhDeBep()
    {
        var vo = transform.Find("VoDat");
        return vo != null ? vo : transform;
    }

    void BepKhiRoi()
    {
        if (!danHoi) return;
        if (lathe == null) lathe = GetComponent<ClayLathe>();
        bool dangCam = cam != null && cam.isSelected;
        Vector3 p = transform.position;
        float vy = coViTriTruoc && Time.deltaTime > 0f ? (p.y - viTriTruoc.y) / Time.deltaTime : 0f;
        viTriTruoc = p; coViTriTruoc = true;

        if (tRung >= 0f) Rung(dangCam);
        else if (!dangCam && vanTocTruoc < -1f && vanTocTruoc > -20f && vy > vanTocTruoc * 0.3f)   // nhanh hơn 20 m/s là bị dịch chỗ tức thì, không phải rơi
            ChamDat(-vanTocTruoc);
        vanTocTruoc = dangCam ? 0f : vy;
    }

    void ChamDat(float tocDo)
    {
        if (lathe != null && lathe.locked) return;            // bình đã xong (đã khô, đã nung): không bẹp
        float bep = Mathf.Clamp(tocDo * bepMoiMetGiay, 0f, bepToiDa);
        float conLai = Mathf.Max(1f - bep, bepTongToiDa / HeSoBep);   // không bẹp quá giới hạn tổng
        if (conLai >= 0.995f) return;
        HeSoBep *= conLai;
        float phinh = 1f / Mathf.Sqrt(conLai);

        vatRung = HinhDeBep();
        if (lathe != null)
            lathe.LamBep(conLai);                             // khối đất vuốt: bẹp thật trong hình dạng đất
        else
        {
            Vector3 c = vatRung.localScale;                   // cục đất bốc từ bể ủ: bẹp lớp vỏ nhìn thấy
            vatRung.localScale = new Vector3(c.x * phinh, c.y * conLai, c.z * phinh);
        }
        // rung nhẹ quanh dáng bẹp mới rồi nằm yên
        coGocRung = vatRung.localScale;
        coVuaDat = coGocRung;
        bienDoRung = (1f - conLai) * 0.4f;
        tRung = 0f;
    }

    void Rung(bool dangCam)
    {
        if (vatRung == null) { tRung = -1f; return; }
        if (dangCam || vatRung.localScale != coVuaDat)        // có script khác đổi cỡ, hoặc đã cầm lên: dừng rung
        {
            if (vatRung.localScale == coVuaDat) vatRung.localScale = coGocRung;
            tRung = -1f;
            return;
        }
        tRung += Time.deltaTime;
        if (tRung > 0.5f) { vatRung.localScale = coGocRung; tRung = -1f; return; }
        float w = bienDoRung * Mathf.Exp(-8f * tRung) * Mathf.Cos(20f * tRung);
        float ngang = 1f / Mathf.Sqrt(Mathf.Max(0.3f, 1f - w));
        vatRung.localScale = new Vector3(coGocRung.x * ngang, coGocRung.y * (1f - w), coGocRung.z * ngang);
        coVuaDat = vatRung.localScale;
    }

    /// <summary>Vật liệu vật lý cho đất: hơi nảy (khi rơi cao), ma sát lớn để không trượt xa.</summary>
    void DatVatLieuNay()
    {
        var vl = new PhysicsMaterial("DatDeo")
        {
            bounciness = doNay,
            bounceCombine = PhysicsMaterialCombine.Maximum,
            dynamicFriction = 0.8f,
            staticFriction = 0.9f,
            frictionCombine = PhysicsMaterialCombine.Maximum
        };
        foreach (var vo in GetComponentsInChildren<Collider>()) vo.sharedMaterial = vl;
    }

    // ---- Kẹt sau vật cản khi đang cầm ----
    // Cầm bằng vật lý thì đất không xuyên qua sàn, bạt, bàn... Nếu đất bị vật cản giữ lại mà tay đã đi xa
    // (ví dụ với tay ra sau bàn xoay rồi kéo xuyên qua bàn), thì đất TỰ RƠI KHỎI TAY ngay chỗ đó,
    // người chơi phải đi vòng ra nhặt lại. Theo hướng dẫn thiết kế tương tác của Meta:
    // vật luôn tuân theo va chạm thì phải tự thả ra khi vượt quá khoảng cách giới hạn.
    [Tooltip("Đất bị kẹt cách tay quá bao nhiêu mét thì tự rơi khỏi tay")]
    public float khoangCachTha = 0.3f;
    [Tooltip("Kẹt quá bao nhiêu giây thì mới thả (tránh rơi khi tay chỉ vung nhanh)")]
    public float giayKet = 0.3f;
    float demKet;

    // ---- Lăn vào gầm ghế, gầm bàn: tay và tia không với tới được ----
    // Nằm yên dưới gầm (ngay phía trên có mặt ghế / mặt bàn) quá 1,5 giây thì đất tự trườn ra
    // chỗ trống gần nhất (ưu tiên phía người chơi), để nhặt lên được. Chỉ áp dụng khi nằm dưới gầm.
    [Header("Lăn vào gầm")]
    [Tooltip("Bật: đất nằm dưới gầm ghế / bàn thì tự trườn ra chỗ trống gần nhất")]
    public bool raKhoiGam = true;
    [Tooltip("Có vật che ngay phía trên trong khoảng bao nhiêu mét thì coi là đang nằm dưới gầm")]
    public float caoGam = 0.9f;
    float demGam, lanXetGam;
    bool dangTruon;

    void XetGam()
    {
        if (!raKhoiGam || dangTruon || Time.time < lanXetGam) return;
        lanXetGam = Time.time + 0.5f;
        // chỉ xét đất đang nằm tự do (rơi bằng vật lý): đất nằm trong bể ủ, trên giàn, trong lò... (đứng yên bằng script) thì bỏ qua
        if ((cam != null && cam.isSelected) || than == null || than.isKinematic || than.linearVelocity.sqrMagnitude > 0.01f) { demGam = 0f; return; }
        Vector3 giua = hinh != null ? hinh.bounds.center : transform.position;
        if (!CoVatChe(giua)) { demGam = 0f; return; }
        demGam += 0.5f;
        if (demGam < 1.5f) return;
        demGam = 0f;
        if (TimChoTrong(giua, out Vector3 den)) StartCoroutine(TruonRa(den - giua));
    }

    /// <summary>Ngay phía trên có vật (không phải chính nó) trong khoảng caoGam: đang ở dưới gầm.</summary>
    bool CoVatChe(Vector3 diem)
    {
        foreach (var c in Physics.RaycastAll(diem + Vector3.up * 0.02f, Vector3.up, caoGam, ~0, QueryTriggerInteraction.Ignore))
            if (!c.collider.transform.IsChildOf(transform) && !(c.collider is CharacterController)) return true;
        return false;
    }

    /// <summary>Chỗ trống gần nhất quanh đó: trên đầu thoáng, dưới chân có sàn. Ưu tiên hướng về phía người chơi.</summary>
    bool TimChoTrong(Vector3 tu, out Vector3 den)
    {
        den = tu;
        Vector3 veNguoi = Camera.main != null ? Camera.main.transform.position - tu : Vector3.forward;
        veNguoi.y = 0f;
        veNguoi = veNguoi.sqrMagnitude > 0.0001f ? veNguoi.normalized : Vector3.forward;
        foreach (float r in new[] { 0.35f, 0.5f, 0.7f, 0.9f, 1.2f })
            for (int k = 0; k < 12; k++)
            {
                float goc = (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 30f;            // 0, +30, -30, +60, -60...
                Vector3 thu = tu + Quaternion.AngleAxis(goc, Vector3.up) * veNguoi * r;
                if (CoVatChe(thu)) continue;
                if (!Physics.Raycast(thu + Vector3.up * 0.3f, Vector3.down, out RaycastHit san, 1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                den = new Vector3(thu.x, tu.y, thu.z);
                return true;
            }
        return false;
    }

    System.Collections.IEnumerator TruonRa(Vector3 doi)
    {
        dangTruon = true;
        bool tinh = than.isKinematic;
        if (than != null) than.isKinematic = true;
        var vo = GetComponentsInChildren<Collider>();
        foreach (var v in vo) v.enabled = false;                                   // trườn qua chân ghế, không vướng
        Vector3 bd = transform.position, kt = bd + doi;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            if (cam != null && cam.isSelected) break;
            transform.position = Vector3.Lerp(bd, kt, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (cam == null || !cam.isSelected) transform.position = kt;
        foreach (var v in vo) if (v != null) v.enabled = true;
        if (than != null) than.isKinematic = tinh;
        dangTruon = false;
        Debug.Log($"[Giữ không mất] {name} lăn vào gầm, đã trườn ra chỗ trống để nhặt");
    }

    void Update()
    {
        XetGam();
        if (cam == null) return;
        var ai = cam.isSelected && cam.interactorsSelecting.Count > 0 ? cam.interactorsSelecting[0] : null;
        if (ai == null || ai is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor) { demKet = 0f; return; }
        if (cam.movementType != UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.VelocityTracking) { demKet = 0f; return; }

        Vector3 tay = ai.GetAttachTransform(cam).position;
        Vector3 vat = hinh != null ? hinh.bounds.center : transform.position;
        demKet = Vector3.Distance(tay, vat) > khoangCachTha ? demKet + Time.deltaTime : 0f;
        if (demKet >= giayKet && cam.interactionManager != null)
        {
            demKet = 0f;
            // thả ra như người chơi tự buông tay (không phải "huỷ"), để các bước phơi / vẽ / tráng men vẫn nhận là đã thả
            cam.interactionManager.SelectExit(ai,
                (UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)cam);   // tuột khỏi tay, rơi xuống ngay chỗ bị kẹt
            Debug.Log($"[Giữ không mất] {name} bị vật cản giữ lại, tuột khỏi tay");
        }
    }

    void ChanSan(bool vatLy)
    {
        if (chanNguoiChoi == null) { TimNguoiChoi(); if (chanNguoiChoi == null) return; }
        if (than == null) { than = GetComponent<Rigidbody>(); BatVaChamLienTuc(); }
        if (hinh == null) hinh = GetComponentInChildren<Renderer>();
        if (cam == null) cam = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (cam != null && !daCaiCam) CaiCachCam();
        if (lathe == null) lathe = GetComponent<ClayLathe>();
        // bình đã vuốt xong (đã khoá dáng): cầm kiểu "dịch thẳng tới tay", không bị kệ, bàn chặn lại,
        // để đặt lên giàn phơi, giá xoay, chum men cho dễ (các bước đó tự đặt bình vào đúng chỗ)
        if (cam != null && !cam.isSelected && lathe != null && lathe.locked
            && cam.movementType != UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous)
            cam.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;
        if (cam != null && cam.isSelected) return;              // đang cầm, đang gắn trên bàn xoay / trong lò: để yên

        float day = hinh != null ? hinh.bounds.min.y : transform.position.y;
        float san = MatSan();
        if (day >= san - thapHonSan) return;                   // còn ở trên sàn (hoặc sân thấp hơn chút): để vật lý tự lo

        // Lọt xuống dưới sàn: nâng lên đúng mặt sàn, ngay chỗ đó
        transform.position += Vector3.up * (san - day);
        if (than != null && !than.isKinematic)
        {
            Vector3 v = than.linearVelocity;
            if (v.y < 0f) v.y = 0f;                            // không rơi tiếp
            if (vatLy) v = Vector3.MoveTowards(v, new Vector3(0f, v.y, 0f), maSat * Time.fixedDeltaTime);   // lăn chậm dần rồi dừng
            than.linearVelocity = v;
        }
    }
}
