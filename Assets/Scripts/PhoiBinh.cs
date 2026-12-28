using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Vuốt gốm xong thì bê bình ra sân, đặt lên giàn phơi cho nắng làm khô: đất nâu ướt chuyển dần sang trắng.
/// Gắn lên giàn phơi 28_GianPhoiNgoaiTroi. Model này có sẵn các vật trống tên O_ViTri..., mỗi vật là một ô đặt bình.
/// </summary>
public class PhoiBinh : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Bảng nút Hoàn thành của bước vuốt gốm: BangVuotGom. Bấm Hoàn thành thì bước phơi mới mở")]
    public ClayFinishPanel bangVuotGom;

    [Header("Luật chơi")]
    [Tooltip("Thả tay cách giàn bao nhiêu mét thì bình vẫn vào ô gần nhất. Càng lớn càng dễ")]
    public float tamTha = 1.2f;
    [Tooltip("Phơi mấy ngày thì khô")]
    public int soNgay = 3;
    [Tooltip("Mỗi ngày trong game dài mấy giây")]
    public float giayMoiNgay = 2.5f;
    [Tooltip("Màu đất khi đã khô")]
    public Color mauKho = new Color(0.80f, 0.72f, 0.61f);
    [Tooltip("Việc sẽ làm khi phơi xong, ví dụ mở bước vẽ men")]
    public UnityEvent khiXong;

    public bool DaXong { get; private set; }
    public BangChu Bang { get; private set; }           // dòng chữ trước giàn phơi

    Transform binh;                         // cái bình vừa vuốt xong
    XRGrabInteractable cam;                 // phần giúp bình cầm được
    Rigidbody than;
    Vector3 choBanXoay;                     // chỗ bình nằm lúc còn trên bàn xoay
    readonly List<Transform> oPhoi = new List<Transform>();     // các ô đặt bình của giàn
    Bounds vungTha, tangGian;               // vùng thả được, và phần giàn cao (không kể ván dưới đất)
    bool sanSang, daCam, daDat;

    // Chạy một lần lúc gắn script: tự tìm bảng nút của bước vuốt gốm.
    void Reset()
    {
        bangVuotGom = FindAnyObjectByType<ClayFinishPanel>();
    }

    // Kịch bản của cả bước, đọc từ trên xuống.
    IEnumerator Start()
    {
        TimCacO();
        binh = bangVuotGom.clay.transform;
        cam = binh.GetComponent<XRGrabInteractable>();
        than = binh.GetComponent<Rigidbody>();
        choBanXoay = binh.position;
        cam.selectEntered.AddListener(KhiCam);
        cam.selectExited.AddListener(KhiTha);

        BangChu chuBanXoay = BangChu.Tao("ChuBanXoay", choBanXoay + new Vector3(0f, 0.85f, 0.6f));
        DauCho dau = null;
        while (!daDat)                                                  // chờ bê bình đặt lên giàn
        {
            bool xongVuot = bangVuotGom.Finished;                       // bấm Làm lại thì lại phải chờ
            if (xongVuot && !sanSang) ChoDeCam();
            sanSang = xongVuot;
            chuBanXoay.Viet(!xongVuot ? "" : daCam ? "Bê bình ra giàn phơi ngoài sân" : "Bình đẹp rồi, cầm bình lên");
            if (daCam && dau == null)
            {
                Vector3 nocGian = new Vector3(tangGian.center.x, tangGian.max.y, tangGian.center.z);
                Vector3 veNha = Vector3.ProjectOnPlane(choBanXoay - nocGian, Vector3.up).normalized;
                dau = DauCho.Tao("DauChoGianPhoi", nocGian + veNha * 0.5f + Vector3.up * 0.3f);     // trước giàn, trong nhà nhìn ra là thấy
                Bang = BangChu.Tao("ChuGianPhoi", nocGian - veNha * 0.5f + Vector3.up * 0.5f);      // sau giàn, đứng sát giàn vẫn đọc được
                Bang.Viet("Đặt bình lên giàn phơi nắng");
            }
            yield return null;
        }

        chuBanXoay.Viet("");
        Destroy(dau.gameObject);
        yield return PhoiNang();

        DaXong = true;
        Bang.Viet("Bình khô rồi, đem đi vẽ men!");
        Debug.Log("Xong bước phơi bình");
        khiXong.Invoke();
    }

    /// <summary>Gom các ô đặt bình có sẵn trong model. Tìm từ gốc, nên lỡ gắn script lên một phần của giàn vẫn chạy.</summary>
    void TimCacO()
    {
        foreach (Transform o in transform.root.GetComponentsInChildren<Transform>())
        {
            if (!o.name.StartsWith("O_ViTri")) continue;
            if (oPhoi.Count == 0) vungTha = new Bounds(o.position, Vector3.zero);
            vungTha.Encapsulate(o.position);
            if (o.name.StartsWith("O_ViTriGian"))
            {
                if (tangGian.size == Vector3.zero && tangGian.center == Vector3.zero) tangGian = new Bounds(o.position, Vector3.zero);
                tangGian.Encapsulate(o.position);
            }
            oPhoi.Add(o);
        }
        if (oPhoi.Count == 0) Debug.LogError("Không thấy ô O_ViTri nào. Hãy gắn PhoiBinh lên 28_GianPhoiNgoaiTroi", this);
        vungTha.Expand(new Vector3(tamTha * 2f, 10f, tamTha * 2f));     // chỉ xét chiều ngang, tay cao thấp gì cũng được
    }

    /// <summary>Ô gần tay nhất. Chiều cao tính nhẹ hơn, để đứng trước ván dưới đất thì bình xuống ván.</summary>
    Vector3 OGanNhat()
    {
        Vector3 gan = binh.position;
        float ganNhat = float.MaxValue;
        foreach (Transform o in oPhoi)
        {
            float xa = Vector3.Scale(o.position - binh.position, new Vector3(1f, 0.3f, 1f)).sqrMagnitude;
            if (xa >= ganNhat) continue;
            ganNhat = xa;
            gan = o.position;
        }
        return gan;
    }

    /// <summary>Nắng làm đất khô dần: từ màu đất ướt sang màu đất khô.</summary>
    IEnumerator PhoiNang()
    {
        Debug.Log("Đã đặt bình lên giàn phơi");
        Material dat = binh.GetComponent<Renderer>().material;          // bản riêng, không làm đổi màu tệp vật liệu gốc
        Color mauUot = dat.color;
        for (float t = 0f; t < 1f; t += Time.deltaTime / (soNgay * giayMoiNgay))
        {
            Bang.Viet("Phơi nắng: ngày thứ " + (Mathf.FloorToInt(t * soNgay) + 1) + "/" + soNgay);
            dat.color = Color.Lerp(mauUot, mauKho, t);
            yield return null;
        }
        dat.color = mauKho;
    }

    /// <summary>
    /// Lúc bấm Hoàn thành, ClayLathe thêm một MeshCollider mà XR Grab Interactable không biết tới,
    /// tia chỉ trúng nó thì không cầm được. Nên tắt nó đi, dùng vỏ con nhộng có sẵn, nới vừa cái bình.
    /// </summary>
    void ChoDeCam()
    {
        var voLuoi = binh.GetComponent<MeshCollider>();
        if (voLuoi != null) voLuoi.enabled = false;
        binh.GetComponent<CapsuleCollider>().radius = Mathf.Max(bangVuotGom.clay.radii);
        cam.farAttachMode = InteractableFarAttachMode.Near;             // chỉ từ xa thì bình bay về tay
    }

    void KhiCam(SelectEnterEventArgs e)
    {
        if (e.interactorObject is XRSocketInteractor || !bangVuotGom.Finished || daCam) return;     // bàn xoay tự giữ bình thì không tính là tay cầm
        RoiBanXoay();
    }

    /// <summary>Bình đã rời bàn xoay: khoá bảng nút, và chỉnh cho bình dễ cầm, dễ đặt.</summary>
    void RoiBanXoay()
    {
        daCam = true;
        bangVuotGom.enabled = false;                                    // bê đi rồi thì không Hoàn thành hay Làm lại nữa
        if (bangVuotGom.resetButton != null) bangVuotGom.resetButton.interactable = false;
        cam.throwOnDetach = false;                                      // thả tay là đặt xuống, không ném
        cam.trackScale = false;
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        if (nguoiChoi != null)
            foreach (Collider vo in binh.GetComponents<Collider>()) Physics.IgnoreCollision(vo, nguoiChoi);     // không cản bước chân
    }

    void KhiTha(SelectExitEventArgs e)
    {
        if (!isActiveAndEnabled || !daCam || e.isCanceled || e.interactorObject is XRSocketInteractor) return;
        if (Vector3.Distance(binh.position, choBanXoay) < 0.2f) return;                 // thả lại bàn xoay thì bàn xoay tự giữ

        bool vaoGian = vungTha.Contains(binh.position);
        StartCoroutine(Roi(vaoGian ? OGanNhat() : ChoDuoiDat(), vaoGian));
    }

    /// <summary>Lỡ thả giữa đường thì bình nằm ngay dưới chân, nhặt lên đi tiếp.</summary>
    Vector3 ChoDuoiDat()
    {
        foreach (RaycastHit cham in XepTheoXa(Physics.RaycastAll(binh.position + Vector3.up * 0.1f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore)))
            if (!cham.collider.transform.IsChildOf(binh) && !(cham.collider is CharacterController)) return cham.point;
        return binh.position;
    }

    static RaycastHit[] XepTheoXa(RaycastHit[] cham)
    {
        System.Array.Sort(cham, (a, b) => a.distance.CompareTo(b.distance));
        return cham;
    }

    IEnumerator Roi(Vector3 den, bool vaoGian)
    {
        cam.enabled = false;                                            // đang rơi thì không cầm
        than.isKinematic = true;                                        // đứng yên, không lăn không đổ
        Vector3 tu = binh.position;
        Quaternion gocTu = binh.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            binh.SetPositionAndRotation(Vector3.Lerp(tu, den, t * t), Quaternion.Slerp(gocTu, Quaternion.identity, t));
            yield return null;
        }
        binh.SetPositionAndRotation(den, Quaternion.identity);
        if (vaoGian) daDat = true;
        else cam.enabled = true;
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như đã vuốt xong bình")]
    void BoQua()
    {
        StartCoroutine(NanSan());
    }

    IEnumerator NanSan()
    {
        ClayLathe dat = bangVuotGom.clay;
        System.Array.Copy(bangVuotGom.guide.target, dat.radii, dat.radii.Length);      // lấy đúng dáng mẫu
        dat.Open(100f);                                                 // mở lòng bình
        yield return null;
        yield return null;
        bangVuotGom.Finish();                                           // y như bấm nút Hoàn thành
    }

    /// <summary>Cho các bước sau thử nhanh: bình nặn sẵn, tự bay ra giàn và khô ngay.</summary>
    [ContextMenu("Thử nhanh: coi như đã phơi khô bình")]
    public void BoQuaPhoi()
    {
        if (!daDat) StartCoroutine(PhoiSan());
    }

    IEnumerator PhoiSan()
    {
        if (!bangVuotGom.Finished) yield return NanSan();
        yield return null;
        yield return null;                                              // chờ Start mở bước phơi
        RoiBanXoay();
        yield return null;
        yield return null;
        giayMoiNgay = 0.2f;
        yield return Roi(OGanNhat(), true);
    }
}
