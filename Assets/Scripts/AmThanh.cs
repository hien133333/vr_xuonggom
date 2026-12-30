using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Âm thanh của cả xưởng: nhạc nền, tiếng chim ngoài sân, và tiếng động của từng bước làm gốm.
///
/// Script này chỉ NHÌN các script của từng bước: mỗi khung hình đọc số xẻng, số gáo, tốc độ bàn xoay...
/// thấy số thay đổi thì phát tiếng. Nó không sửa gì ở các bước, nên xoá script này thì xưởng vẫn chạy, chỉ là im lặng.
///
/// Không cần gắn tay: bấm Play là tự chạy. Muốn chỉnh to nhỏ trong Inspector thì tạo một vật trống, gắn script này lên.
/// Các file tiếng nằm trong Assets/Resources/AmThanh. Muốn thay tiếng nào thì chép file khác đè lên, giữ nguyên tên.
/// </summary>
public class AmThanh : MonoBehaviour
{
    [Header("Nhạc nền")]
    [Tooltip("Bỏ tick thì tắt nhạc nền")]
    public bool batNhac = true;
    [Range(0f, 1f), Tooltip("Nhạc nền to cỡ nào")]
    public float toNhac = 0.45f;
    [Range(0f, 1f), Tooltip("Tiếng chim và gió to cỡ nào")]
    public float toChim = 0.25f;
    [Tooltip("Bài nhạc khác. Để trống thì dùng bài nhac_nen có sẵn")]
    public AudioClip nhacKhac;
    [Tooltip("Phím tắt / bật nhạc nền lúc thử trên máy tính")]
    public Key phimNhac = Key.F;

    [Header("Tiếng động các bước")]
    [Range(0f, 1f), Tooltip("Mọi tiếng động to cỡ nào")]
    public float toTieng = 0.9f;
    [Tooltip("Đứng trong bao nhiêu mét thì nghe rõ nhất. Đi xa hơn thì tiếng nhỏ dần")]
    public float gan = 1.5f;
    [Tooltip("Từ bao nhiêu mét trở ra thì tiếng không nhỏ thêm nữa")]
    public float xa = 20f;

    // Kho tiếng: tên file -> tiếng
    readonly Dictionary<string, AudioClip> kho = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lucPhat = new Dictionary<string, float>();       // tiếng nào phát lần cuối lúc mấy giây
    readonly Dictionary<object, int> nho = new Dictionary<object, int>();               // các con số của khung hình trước
    string chuPhoi = "", menCu = "";
    float nhoNhacToi;                       // tới lúc này thì nhạc nền nhỏ lại, nhường cho tiếng báo kết quả
    bool sanSang;

    AudioSource nhac, chim;                                                             // hai tiếng nền, nghe đều ở mọi chỗ
    AudioSource lapKhuay, lapBom, lapBanXoay, lapNan, lapBut, lapLau, lapLua;           // tiếng kéo dài, lặp tới khi hết việc

    // Các bước, tự tìm lúc Play
    XucDat xucDat; KhuayDat khuayDat; MucHo mucHo; VotTapChat votTapChat; PhoiDat phoiDat; UDat uDat; BocDat bocDat;
    WheelSpin banXoay; ClayFinishPanel bangVuotGom; ClayHandSculptor[] tayVuot;
    PhoiBinh phoiBinh; VeHoaTiet veHoaTiet; TrangMen trangMen; LoNung loNung; CanhCua[] cua;

    // Vài món được các bước tạo ra lúc đang chơi
    Transform hoTrongGao, nap, dauBut;
    GameObject ongBom;
    readonly Transform[] loMuc = new Transform[2];
    float lanTimSau;
    bool daBom;

    // Chỗ của các món ở khung hình trước, để biết món đó có đang chuyển động không
    Vector3 chanQueCu, napCu;
    Quaternion gocGiaCu;
    float tocDoKhuay, dangDatCu, theTichCu, daToCu, lucVuot = -1f, lucVe = -1f, lucLau = -1f;
    bool napDangBay;

    /// <summary>Tự chạy khi vào game: chỉ cần có file này trong project.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void TuBatDau()
    {
        if (FindAnyObjectByType<XucDat>() == null && FindAnyObjectByType<WheelSpin>() == null) return;     // không phải cảnh xưởng gốm
        if (FindAnyObjectByType<AmThanh>() == null) new GameObject("AmThanh").AddComponent<AmThanh>();
    }

    IEnumerator Start()
    {
        foreach (AudioClip c in Resources.LoadAll<AudioClip>("AmThanh")) kho[c.name] = c;
        if (FindAnyObjectByType<AudioListener>() == null && Camera.main != null) Camera.main.gameObject.AddComponent<AudioListener>();   // đôi tai của người chơi

        nhac = TaoNguon("nhac_nen", true, false);
        if (nhacKhac != null) nhac.clip = nhacKhac;
        chim = TaoNguon("chim", true, false);
        nhac.volume = chim.volume = 0f;                     // bắt đầu từ im lặng rồi to dần
        nhac.Play();
        chim.Play();

        lapKhuay = TaoNguon("khuay", true, true);
        lapBom = TaoNguon("bom_nuoc", true, true);
        lapBanXoay = TaoNguon("ban_xoay", true, true);
        lapNan = TaoNguon("nan_dat", true, true);
        lapBut = TaoNguon("but_ve", true, true);
        lapLau = TaoNguon("lau", true, true);
        lapLua = TaoNguon("lua", true, true);

        yield return null;                                  // chờ NoiLuong thêm xong bước vẽ và các cánh cửa
        yield return null;
        TimCacBuoc();
        NgheTay();
        sanSang = true;
        Debug.Log("[Âm thanh] Đã nạp " + kho.Count + " tiếng. Phím " + phimNhac + ": tắt / bật nhạc nền");
    }

    static T Tim<T>() where T : Object
    {
        return FindAnyObjectByType<T>(FindObjectsInactive.Include);     // tìm cả vật đang ẩn
    }

    void TimCacBuoc()
    {
        xucDat = Tim<XucDat>();
        khuayDat = Tim<KhuayDat>();
        mucHo = Tim<MucHo>();
        votTapChat = Tim<VotTapChat>();
        phoiDat = Tim<PhoiDat>();
        uDat = Tim<UDat>();
        bocDat = Tim<BocDat>();
        banXoay = Tim<WheelSpin>();
        bangVuotGom = Tim<ClayFinishPanel>();
        tayVuot = FindObjectsByType<ClayHandSculptor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        phoiBinh = Tim<PhoiBinh>();
        veHoaTiet = Tim<VeHoaTiet>();
        trangMen = Tim<TrangMen>();
        loNung = Tim<LoNung>();
        cua = FindObjectsByType<CanhCua>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        if (mucHo != null) hoTrongGao = mucHo.transform.Find("HoTrongGao");
        GameObject vatNap = GameObject.Find("NapBeU");
        if (vatNap != null) { nap = vatNap.transform; napCu = nap.position; }
        if (khuayDat != null) chanQueCu = khuayDat.transform.TransformPoint(khuayDat.chanQue);
        if (trangMen != null && trangMen.giaXoay != null) gocGiaCu = trangMen.giaXoay.rotation;
    }

    /// <summary>Hai bàn tay cầm, thả, bấm bất cứ thứ gì cũng có tiếng.</summary>
    void NgheTay()
    {
        foreach (XRBaseInteractor tay in FindObjectsByType<XRBaseInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tay is XRSocketInteractor)                  // ổ giữ đồ: mâm bàn xoay, chỗ đặt bình trong lò
            {
                tay.selectEntered.AddListener(e => Phat(BinhConUot() ? "dat_deo" : "tha", tay.transform.position, 0.8f));
                continue;
            }
            tay.selectEntered.AddListener(e =>
            {
                if (e.interactableObject is XRGrabInteractable) Phat("cam", tay.transform.position, 0.35f);
                else if (e.interactableObject is XRSimpleInteractable) Phat("bam", tay.transform.position, 0.3f);
            });
            tay.selectExited.AddListener(e =>
            {
                if (e.interactableObject is XRGrabInteractable && !e.isCanceled) Phat("tha", tay.transform.position, 0.45f);
            });
        }
    }

    bool BinhConUot()
    {
        return bangVuotGom == null || !bangVuotGom.Finished;
    }

    void Update()
    {
        if (!sanSang) return;
        TiengNen();
        if (Time.deltaTime <= 0f) return;                   // game đang tạm dừng

        if (Time.time >= lanTimSau)                         // việc tìm hơi nặng, nên một giây chỉ tìm 4 lần
        {
            lanTimSau = Time.time + 0.25f;
            TimMonMoi();
        }
        LocDat();
        PhoiVaU();
        VuotGom();
        VeVaTrangMen();
        NungGom();
        foreach (CanhCua c in cua) if (c != null && Doi(c, c.DangMo ? 1 : 0)) Phat("cua_go", Giua(c.transform), 0.8f);
        BaoXongBuoc();
    }

    // ---------- Tiếng nền ----------

    void TiengNen()
    {
        if (Keyboard.current != null && Keyboard.current[phimNhac].wasPressedThisFrame) batNhac = !batNhac;
        float to = !batNhac ? 0f : Time.time < nhoNhacToi ? toNhac * 0.25f : toNhac;
        nhac.volume = Mathf.MoveTowards(nhac.volume, to, 0.3f * Time.unscaledDeltaTime);         // to nhỏ từ từ, không giật
        chim.volume = Mathf.MoveTowards(chim.volume, toChim, 0.3f * Time.unscaledDeltaTime);
    }

    // ---------- Từng bước ----------

    /// <summary>Xúc đất, ngâm và khuấy, múc hồ qua sàng, vớt rễ lá.</summary>
    void LocDat()
    {
        if (xucDat != null)
        {
            if (Vua("xúc đất", xucDat.DangCoDat)) Phat("xuc_dat", xucDat.DiemLuoi());
            if (Tang("đổ vào bể đánh", xucDat.SoXengDaDo)) Phat("do_dat_nuoc", Giua(xucDat.matBe));
        }
        if (khuayDat != null)
        {
            Vector3 chan = khuayDat.transform.TransformPoint(khuayDat.chanQue);
            tocDoKhuay = Mathf.Lerp(tocDoKhuay, Vector3.Distance(chan, chanQueCu) / Time.deltaTime, 8f * Time.deltaTime);
            chanQueCu = chan;
            bool dangNgam = xucDat != null && xucDat.SoXengDaDo > khuayDat.SoXengDaNgam;
            float to = Mathf.Clamp01(tocDoKhuay / 0.5f);                                 // khuấy càng nhanh nước càng kêu to
            if (to < 0.05f) to = 0f;
            Giu(lapKhuay, Mathf.Max(to, dangNgam ? 0.15f : 0f), Giua(khuayDat.matBe), Mathf.Lerp(0.85f, 1.15f, to));
            if (Tang("ngâm xong", khuayDat.SoXengDaNgam)) Phat("ngay_moi", Giua(khuayDat.matBe), 0.6f);
        }
        if (mucHo != null)
        {
            if (Vua("múc hồ", hoTrongGao != null && hoTrongGao.gameObject.activeSelf)) Phat("muc_nuoc", mucHo.DiemGao(), 0.9f);
            if (Tang("đổ qua sàng", mucHo.SoGaoDaDo)) Phat("do_nuoc", Giua(mucHo.sang), 0.9f);
        }
        if (votTapChat != null && Tang("vớt", votTapChat.SoDaVot)) Phat("vot_la", votTapChat.transform.position, 0.8f);
    }

    /// <summary>Bơm nước, xúc đất lắng, phơi đất, bỏ tảng đất vào bể ủ, đậy nắp, bốc đất dẻo.</summary>
    void PhoiVaU()
    {
        if (phoiDat != null)
        {
            Giu(lapBom, ongBom != null ? 0.7f : 0f, Giua(phoiDat.matBeDanh));
            if (Vua("xúc đất lắng", phoiDat.DangCoDat)) Phat("xuc_dat", phoiDat.transform.position, 0.9f);
            if (Tang("đổ sang bể phơi", phoiDat.SoXengDaDo)) Phat("do_dat", Giua(phoiDat.matBePhoi));
            if (!phoiDat.DaXong) MoiNgay(phoiDat.Bang);
        }
        if (uDat != null)
        {
            if (Tang("bỏ vào bể ủ", uDat.SoTangDaBo)) Phat("dat_tang", Giua(uDat.matBeU));
            if (nap != null)
            {
                bool bay = (nap.position - napCu).sqrMagnitude > 1e-9f;
                if (napDangBay && !bay) Phat("nap_go", nap.position);                    // nắp vừa dừng lại: chạm vào bể
                napDangBay = bay;
                napCu = nap.position;
            }
        }
        if (bocDat != null && Vua("đặt đất lên bạt", bocDat.DaXong)) Phat("dat_deo", bocDat.cucDat.position, 0.8f);
    }

    /// <summary>Bàn xoay quay, tay nắn đất, cắt đất thừa, dáng bình đạt mẫu.</summary>
    void VuotGom()
    {
        if (banXoay != null && banXoay.spinAudio == null)                                // đã gắn tiếng riêng cho bàn xoay thì thôi
        {
            float nhanh = banXoay.CurrentRpm / Mathf.Max(1f, banXoay.maxRpm);
            float to = banXoay.CurrentClay != null ? 0.55f : 0.2f;                       // quay không, chưa có đất, thì kêu nhỏ thôi
            Giu(lapBanXoay, nhanh * to, banXoay.transform.position, 0.6f + 0.6f * nhanh);
        }
        ClayLathe dat = bangVuotGom != null ? bangVuotGom.clay : null;
        if (dat == null || dat.radii == null) return;

        // Dáng đất vừa đổi thì là đang nắn. Cách này nhận được cả tay cầm, chuột lẫn bàn phím.
        float dang = dat.height + dat.opening * 0.1f;
        for (int i = 0; i < dat.radii.Length; i++) dang += dat.radii[i] * (i + 1);
        bool dangNan = !dat.locked && dat.gameObject.activeInHierarchy && Mathf.Abs(dang - dangDatCu) > 1e-6f;
        foreach (ClayHandSculptor tay in tayVuot) if (tay != null && tay.isActiveAndEnabled && tay.IsTouching) dangNan = true;
        dangDatCu = dang;
        if (dangNan) lucVuot = Time.time;
        Giu(lapNan, Time.time - lucVuot < 0.15f ? 0.6f : 0f, dat.transform.position);

        if (dat.gameObject.activeInHierarchy && theTichCu - dat.TheTich > 2e-6f)         // bớt hẳn một khúc: vừa cắt đất thừa
        {
            Phat("xuc_dat", dat.transform.position, 0.6f);
            if (bangVuotGom.tamBat != null) StartCoroutine(PhatSau(0.8f, "dat_deo", Giua(bangVuotGom.tamBat)));
        }
        theTichCu = dat.TheTich;

        if (bangVuotGom.guide != null && Vua("đạt mẫu", dangNan && bangVuotGom.guide.Passed)) Phat("vung_xanh", dat.transform.position, 0.6f, 6f);
    }

    /// <summary>Phơi bình, chấm mực, vẽ hoa tiết, nhúng men, lau chân bình.</summary>
    void VeVaTrangMen()
    {
        if (phoiBinh != null && !phoiBinh.DaXong) MoiNgay(phoiBinh.Bang);

        if (veHoaTiet != null && dauBut != null)
        {
            if (veHoaTiet.DaTo > daToCu) lucVe = Time.time;
            daToCu = veHoaTiet.DaTo;
            Giu(lapBut, Time.time - lucVe < 0.15f ? 0.7f : 0f, dauBut.position);
            if (!veHoaTiet.DaXong && Vua("chấm mực", TrongLoMuc(dauBut.position))) Phat("cham_muc", dauBut.position, 0.7f);
        }

        if (trangMen == null) return;
        string men = trangMen.TenMenDaChon ?? "";
        if (men != menCu)                                                                // bình vừa chạm mặt men của một chum
        {
            menCu = men;
            Phat("nhung_men", bangVuotGom != null && bangVuotGom.clay != null ? bangVuotGom.clay.transform.position : trangMen.transform.position);
        }
        if (trangMen.giaXoay != null)                                                    // giá xoay chỉ quay khi mút chạm chân bình
        {
            Quaternion goc = trangMen.giaXoay.rotation;
            if (!goc.Equals(gocGiaCu)) lucLau = Time.time;
            gocGiaCu = goc;
            Giu(lapLau, Time.time - lucLau < 0.15f ? 0.7f : 0f, Giua(trangMen.giaXoay));
        }
    }

    /// <summary>Cửa lò, lửa to nhỏ theo nhiệt độ, tiếng báo khi vào vùng xanh, nhạc báo đạt hoặc hỏng.</summary>
    void NungGom()
    {
        if (loNung == null) return;
        Vector3 cho = loNung.cuaLo != null ? Giua(loNung.cuaLo) : loNung.transform.position;
        if (Doi("cửa lò", loNung.CuaMo ? 1 : 0)) Phat("cua_lo", cho);

        bool dangNung = loNung.trangThai == LoNung.TrangThai.DangNung;
        float nong = Mathf.Clamp01(loNung.Nhiet / loNung.nhietMax);
        float lua = dangNung ? Mathf.Lerp(0.35f, 1f, nong) : nong > 0.1f ? nong * 0.4f : 0f;      // nung xong thì lửa tàn dần
        Giu(lapLua, lua, cho, Mathf.Lerp(0.85f, 1.1f, nong));
        if (Vua("vùng xanh", dangNung && loNung.Nhiet >= loNung.vungXanhTu && loNung.Nhiet <= loNung.vungXanhDen)) Phat("vung_xanh", cho, 0.7f, 1.5f);

        if (Vua("nung xong", loNung.trangThai == LoNung.TrangThai.Xong))
        {
            nhoNhacToi = Time.time + (loNung.Dat ? 4f : 2f);
            PhatDeu(loNung.Dat ? "hoan_thanh" : "hong", 0.8f);
        }
    }

    /// <summary>Xong mỗi bước thì kêu một chuỗi nốt vui. Bước nung có tiếng riêng ở trên.</summary>
    void BaoXongBuoc()
    {
        bool xong = false;
        xong |= Vua("xong 1", xucDat != null && xucDat.DaXong);
        xong |= Vua("xong 2", khuayDat != null && khuayDat.DaXong);
        xong |= Vua("xong 3", mucHo != null && mucHo.DaXong);
        xong |= Vua("xong 4", votTapChat != null && votTapChat.DaXong);
        xong |= Vua("xong 5", phoiDat != null && phoiDat.DaXong);
        xong |= Vua("xong 6", uDat != null && uDat.DaXong);
        xong |= Vua("xong 7", bocDat != null && bocDat.DaXong);
        xong |= Vua("xong 8", bangVuotGom != null && bangVuotGom.Finished);
        xong |= Vua("xong 9", phoiBinh != null && phoiBinh.DaXong);
        xong |= Vua("xong 10", veHoaTiet != null && veHoaTiet.DaXong);
        xong |= Vua("xong 11", trangMen != null && trangMen.DaXong);
        if (xong) PhatDeu("xong_buoc", 0.6f);
    }

    // ---------- Nhìn xem có gì vừa đổi ----------

    /// <summary>Đúng nếu con số này vừa tăng so với khung hình trước.</summary>
    bool Tang(object ten, int so)
    {
        nho.TryGetValue(ten, out int cu);                   // chưa có thì coi như 0
        nho[ten] = so;
        return so > cu;
    }

    /// <summary>Đúng ngay khung hình mà điều này vừa trở thành đúng.</summary>
    bool Vua(object ten, bool dung)
    {
        return Tang(ten, dung ? 1 : 0);
    }

    /// <summary>Đúng nếu con số này vừa đổi, tăng hay giảm đều tính. Lần nhìn đầu tiên thì chưa tính.</summary>
    bool Doi(object ten, int so)
    {
        bool daCo = nho.TryGetValue(ten, out int cu);
        nho[ten] = so;
        return daCo && so != cu;
    }

    /// <summary>Chữ "Phơi nắng: ngày thứ..." sang ngày mới thì kêu một tiếng.</summary>
    void MoiNgay(BangChu bang)
    {
        if (bang == null) return;
        string chu = bang.GetComponent<TMP_Text>().text;
        if (chu == chuPhoi) return;
        chuPhoi = chu;
        if (chu.StartsWith("Phơi nắng")) Phat("ngay_moi", bang.transform.position, 0.6f);
    }

    /// <summary>Tìm các món mà bước khác tạo ra giữa chừng: ống bơm, cây bút, hai lọ mực.</summary>
    void TimMonMoi()
    {
        if (!daBom && votTapChat != null && votTapChat.DaXong)
        {
            bool dangBom = ongBom != null;
            ongBom = GameObject.Find("OngBom");
            if ((dangBom && ongBom == null) || phoiDat == null || phoiDat.SoXengDaDo > 0) daBom = true;      // bơm xong rồi, khỏi tìm nữa
        }
        if (dauBut == null && phoiBinh != null && phoiBinh.DaXong && veHoaTiet != null && !veHoaTiet.DaXong)
        {
            GameObject but = GameObject.Find("ButLong"), lam = GameObject.Find("LoMuc_Lam"), nau = GameObject.Find("LoMuc_Nau");
            if (but == null || lam == null || nau == null) return;
            dauBut = but.transform.Find("DauBut");
            loMuc[0] = lam.transform;
            loMuc[1] = nau.transform;
        }
    }

    bool TrongLoMuc(Vector3 ngoi)
    {
        foreach (Transform lo in loMuc)
        {
            if (lo == null) continue;
            Vector3 cach = ngoi - lo.position;
            if (new Vector2(cach.x, cach.z).magnitude < 0.045f && cach.y > -0.01f && cach.y < 0.07f) return true;
        }
        return false;
    }

    /// <summary>Điểm giữa của hình nhìn thấy. Nhiều model có gốc nằm ở chỗ khác nên không dùng position.</summary>
    static Vector3 Giua(Transform vat)
    {
        if (vat == null) return Vector3.zero;
        var hinh = vat.GetComponent<Renderer>();
        return hinh != null ? hinh.bounds.center : vat.position;
    }

    // ---------- Phát tiếng ----------

    AudioSource TaoNguon(string ten, bool lap, bool trongKhongGian)
    {
        var nguon = new GameObject("Tieng_" + ten).AddComponent<AudioSource>();
        nguon.transform.SetParent(transform, false);
        kho.TryGetValue(ten, out AudioClip tieng);
        if (tieng == null) Debug.LogWarning("[Âm thanh] Thiếu file Assets/Resources/AmThanh/" + ten, this);
        nguon.clip = tieng;
        nguon.playOnAwake = false;
        nguon.loop = lap;
        nguon.volume = 0f;
        nguon.dopplerLevel = 0f;                            // đi nhanh cũng không bị méo tiếng
        nguon.spatialBlend = trongKhongGian ? 1f : 0f;      // 1 = nghe đúng phía phát ra tiếng, 0 = nghe đều hai tai
        nguon.minDistance = gan;
        nguon.maxDistance = Mathf.Max(gan + 0.1f, xa);
        if (!trongKhongGian) nguon.priority = 0;            // nhạc nền không bao giờ bị cắt để nhường tiếng khác
        return nguon;
    }

    /// <summary>Phát một tiếng ở một chỗ trong xưởng. nghi: phải cách lần trước ít nhất bao nhiêu giây.</summary>
    void Phat(string ten, Vector3 cho, float to = 1f, float nghi = 0.08f)
    {
        AudioSource nguon = PhatMot(ten, to, nghi, true);
        if (nguon == null) return;
        nguon.transform.position = cho;
        if (ten != "vung_xanh" && ten != "ngay_moi") nguon.pitch = Random.Range(0.93f, 1.07f);   // cao thấp hơi khác nhau mỗi lần cho tự nhiên
    }

    /// <summary>Phát một tiếng nghe đều hai tai, đứng đâu cũng nghe rõ như nhau.</summary>
    void PhatDeu(string ten, float to)
    {
        PhatMot(ten, to, 0.08f, false, 0.25f);          // chờ một chút cho tiếng động vừa rồi kêu trước
    }

    AudioSource PhatMot(string ten, float to, float nghi, bool trongKhongGian, float cho = 0f)
    {
        if (toTieng <= 0f || !kho.ContainsKey(ten)) return null;
        if (lucPhat.TryGetValue(ten, out float truoc) && Time.time - truoc < nghi) return null;
        lucPhat[ten] = Time.time;
        AudioSource nguon = TaoNguon(ten, false, trongKhongGian);
        nguon.volume = to * toTieng;
        nguon.PlayDelayed(cho);
        Destroy(nguon.gameObject, cho + nguon.clip.length * 1.1f + 0.2f);                    // kêu xong thì dọn
        return nguon;
    }

    IEnumerator PhatSau(float giay, string ten, Vector3 cho)
    {
        yield return new WaitForSeconds(giay);
        Phat(ten, cho);
    }

    /// <summary>Gọi mỗi khung hình cho tiếng kéo dài: to dần hoặc nhỏ dần tới mức cần, bằng 0 thì ngừng hẳn.</summary>
    void Giu(AudioSource nguon, float to, Vector3 cho, float caoDo = 1f)
    {
        nguon.volume = Mathf.MoveTowards(nguon.volume, to * toTieng, 3f * Time.deltaTime);
        if (nguon.volume <= 0f)
        {
            if (nguon.isPlaying) nguon.Stop();
            return;
        }
        nguon.transform.position = cho;
        nguon.pitch = caoDo;
        if (!nguon.isPlaying) nguon.Play();
    }
}
