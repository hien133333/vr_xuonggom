using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Đất ủ xong đã dẻo: bốc một cục từ bể ủ, bê vào nhà, đặt lên tấm bạt để chuẩn bị nhồi.
/// Gắn lên tấm bạt SM_TamBat.
/// </summary>
public class BocDat : MonoBehaviour
{
    [Header("Các món liên quan")]
    [Tooltip("Vật có script U Dat, để biết đã ủ xong chưa")]
    public UDat uDat;
    [Tooltip("Cục đất sẽ bốc: SM_Nhoi_1_ChuaNhoi. Chỗ nó đang nằm trong scene chính là chỗ phải đặt xuống")]
    public Transform cucDat;
    [Tooltip("Tấm bạt để đặt đất: SM_TamBat")]
    public Transform tamBat;
    [Tooltip("Đất của các bước sau (đang nhồi, đã nhồi, đất cắt đôi), lúc này chưa cần nên ẩn đi")]
    public Renderer[] datBuocSau;

    [Header("Luật chơi")]
    [Tooltip("Thả tay cách mép bạt bao nhiêu mét thì vẫn tính là đặt lên bạt. Càng lớn càng dễ")]
    public float tamTha = 0.6f;
    [Tooltip("Thả cách tâm bàn xoay bao nhiêu mét thì tính là đặt thẳng lên bàn xoay (bỏ qua tấm bạt)")]
    public float tamBanXoay = 0.35f;
    [Tooltip("Việc sẽ làm khi đặt đất xong, ví dụ mở bước nhồi đất")]
    public UnityEvent khiXong;

    public bool DaXong { get; private set; }
    public BangChu Bang { get; private set; }           // dòng chữ phía trên tấm bạt
    public bool DatLenBanXoay { get; private set; }     // người chơi đặt thẳng lên bàn xoay, không qua tấm bạt

    Vector3 choTrenBat;                     // chỗ cục đất nằm trên bạt
    Quaternion gocTrenBat;
    Vector3 coThat;                         // cỡ thật của cục đất
    XRGrabInteractable cam;                 // phần giúp cục đất cầm được
    Transform dauCho;                       // viên vàng xoay xoay chỉ chỗ đặt đất
    bool daCam, boQua;

    // Chạy một lần lúc gắn script vào bạt: tự tìm các món theo tên.
    void Reset()
    {
        uDat = FindAnyObjectByType<UDat>();
        cucDat = Tim("SM_Nhoi_1_ChuaNhoi");
        tamBat = Tim("SM_TamBat");
        string[] ten = { "SM_Nhoi_2_DangNhoi", "SM_Nhoi_3_DaNhoi", "SM_DatCat_CoBotKhi", "SM_DatCat_DaMin" };
        datBuocSau = new Renderer[ten.Length];
        for (int i = 0; i < ten.Length; i++)
        {
            Transform vat = Tim(ten[i]);
            if (vat != null) datBuocSau[i] = vat.GetComponent<Renderer>();
        }
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    void Awake()
    {
        choTrenBat = cucDat.position;                                   // nhớ chỗ đặt trước khi dời cục đất ra bể ủ
        gocTrenBat = cucDat.rotation;
        coThat = cucDat.localScale;
        cucDat.GetComponent<Renderer>().enabled = false;                // chỉ ẩn hình, chưa ủ xong thì chưa có đất dẻo
        foreach (Renderer r in datBuocSau) if (r != null) r.enabled = false;
    }

    // Kịch bản của cả bước, đọc từ trên xuống.
    IEnumerator Start()
    {
        while (!uDat.DaXong && !boQua) yield return null;               // chờ ủ xong
        yield return new WaitForSeconds(2f);                            // cho người chơi kịp đọc chữ "Đất dẻo rồi"

        DatVaoBeU();
        BangChu chuBeU = uDat.Bang != null ? uDat.Bang : BangChu.Tao("ChuBeU", cucDat.position + Vector3.up);
        chuBeU.Viet("Bốc cục đất dẻo lên");
        Debug.Log("Đất dẻo rồi, bốc một cục đem vào nhà");
        while (!daCam) yield return null;                               // chờ người chơi cầm cục đất

        chuBeU.Viet("Bê đất vào tấm bạt xanh trong nhà");
        Bang = BangChu.Tao("ChuTamBat", choTrenBat + Vector3.up * 0.95f);
        Bang.Viet("Đặt cục đất xuống đây");
        TaoDauCho();
        while (!DaXong)                                                 // chờ đặt xuống, trong lúc đó dấu vàng xoay và nhấp nhô
        {
            dauCho.SetPositionAndRotation(choTrenBat + Vector3.up * (0.5f + 0.06f * Mathf.Sin(Time.time * 3f)),
                Quaternion.Euler(0f, Time.time * 90f, 0f) * Quaternion.Euler(45f, 0f, 35.3f));
            yield return null;
        }

        Destroy(dauCho.gameObject);
        chuBeU.Viet("");
        Bang.Viet("Có đất rồi, giờ nhồi cho thật dẻo!");
        Debug.Log("Xong bước bốc đất");
        khiXong.Invoke();
    }

    /// <summary>Đưa cục đất ra bể ủ và làm cho nó cầm được.</summary>
    void DatVaoBeU()
    {
        Renderer hinh = cucDat.GetComponent<Renderer>();
        Bounds be = uDat.matBeU.GetComponent<Renderer>().bounds;
        Vector3 giua = new Vector3(be.center.x, be.max.y + hinh.bounds.extents.y * 0.6f, Mathf.Lerp(be.min.z, be.max.z, 0.4f));
        cucDat.position += giua - hinh.bounds.center;                   // phần dưới còn dính trong lớp đất
        hinh.enabled = true;

        var vo = cucDat.gameObject.AddComponent<BoxCollider>();         // vỏ tự ôm vừa cục đất
        vo.size *= 1.3f;                                                // rộng hơn một chút cho dễ chỉ trúng
        var nguoiChoi = FindAnyObjectByType<CharacterController>();
        if (nguoiChoi != null) Physics.IgnoreCollision(vo, nguoiChoi);  // không cản bước chân
        var than = cucDat.gameObject.AddComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;
        cam = cucDat.gameObject.AddComponent<XRGrabInteractable>();
        cam.throwOnDetach = false;
        cam.trackScale = false;
        cam.farAttachMode = InteractableFarAttachMode.Near;             // chỉ từ xa thì cục đất bay về tay
        cam.selectEntered.AddListener(_ => KhiCam());
        cam.selectExited.AddListener(_ => KhiTha());
    }

    void KhiCam()
    {
        daCam = true;
        cucDat.localScale = coThat * 0.4f;                              // cầm trên tay thì nhỏ lại, để còn nhìn thấy đường đi
    }

    void KhiTha()
    {
        if (!isActiveAndEnabled) return;
        Vector3 tay = cucDat.position;

        // 1. Thả gần bàn xoay: đặt thẳng lên mâm
        var banXoay = FindAnyObjectByType<WheelSpin>();
        if (banXoay != null)
        {
            Transform mam = banXoay.clayAnchor != null ? banXoay.clayAnchor : banXoay.platter;
            if (mam != null)
            {
                Vector2 lech = new Vector2(tay.x - mam.position.x, tay.z - mam.position.z);
                if (lech.magnitude <= tamBanXoay)
                {
                    DatLenBanXoay = true;
                    StartCoroutine(Roi(mam.position, true));
                    return;
                }
            }
        }

        // 2. Thả trên tấm bạt: đất nằm đúng chỗ thả (ở đâu trên bạt cũng được)
        Bounds bat = tamBat.GetComponent<Renderer>().bounds;
        Bounds vung = bat;
        vung.Expand(new Vector3(tamTha * 2f, 10f, tamTha * 2f));        // chỉ xét chiều ngang, tay cao thấp gì cũng được
        if (vung.Contains(tay))
        {
            float le = 0.08f;                                           // chừa mép bạt để đất không lòi ra ngoài
            float x = Mathf.Clamp(tay.x, bat.min.x + le, Mathf.Max(bat.min.x + le, bat.max.x - le));
            float z = Mathf.Clamp(tay.z, bat.min.z + le, Mathf.Max(bat.min.z + le, bat.max.z - le));
            StartCoroutine(Roi(new Vector3(x, choTrenBat.y, z), true));
            return;
        }

        // 3. Thả giữa đường: rơi tự do bằng vật lý, trúng gì nằm đó (ghế, chậu, sàn...), nhặt lên đi tiếp
        RoiTuDo();
    }

    /// <summary>Cho cục đất rơi thật bằng trọng lực: va vào ghế, chậu, bàn... thì nằm lại trên đó.</summary>
    void RoiTuDo()
    {
        cucDat.localScale = coThat;                                     // về cỡ thật (lúc cầm bị thu nhỏ)
        var than = cucDat.GetComponent<Rigidbody>();
        if (than == null) { StartCoroutine(Roi(ChoDuoiDat(), false)); return; }
        than.isKinematic = false;
        than.useGravity = true;
        than.linearVelocity = Vector3.zero;
        than.angularVelocity = Vector3.zero;
    }

    /// <summary>Lỡ thả giữa đường thì đất rơi ngay xuống dưới chân, nhặt lên đi tiếp.</summary>
    Vector3 ChoDuoiDat()
    {
        Collider vo = cucDat.GetComponent<Collider>();
        vo.enabled = false;                                             // để tia dò không trúng chính cục đất
        bool trung = Physics.Raycast(cucDat.position, Vector3.down, out RaycastHit cham, 5f, ~0, QueryTriggerInteraction.Ignore);
        vo.enabled = true;
        return trung ? cham.point : cucDat.position;
    }

    IEnumerator Roi(Vector3 den, bool trenBat)
    {
        cam.enabled = false;                                            // đang rơi thì không cầm
        var thanVL = cucDat.GetComponent<Rigidbody>();
        if (thanVL != null) { thanVL.isKinematic = true; thanVL.useGravity = false; }   // đặt bằng tay: tắt trọng lực để không giành giật
        Vector3 tu = cucDat.position;
        Quaternion gocTu = cucDat.rotation;
        Vector3 coTu = cucDat.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            cucDat.SetPositionAndRotation(Vector3.Lerp(tu, den, t * t), Quaternion.Slerp(gocTu, gocTrenBat, t));
            cucDat.localScale = Vector3.Lerp(coTu, coThat, t);
            yield return null;
        }
        cucDat.SetPositionAndRotation(den, gocTrenBat);
        cucDat.localScale = coThat;
        if (trenBat) DaXong = true;
        else cam.enabled = true;
    }

    /// <summary>Viên vàng lơ lửng trên bạt, đứng ngoài sân cũng thấy phải đi về đâu.</summary>
    void TaoDauCho()
    {
        GameObject vien = GameObject.CreatePrimitive(PrimitiveType.Cube);
        vien.name = "DauChoTamBat";
        Destroy(vien.GetComponent<Collider>());
        vien.GetComponent<Renderer>().material.color = new Color(1f, 0.78f, 0.1f);
        dauCho = vien.transform;
        dauCho.localScale = Vector3.one * 0.12f;
    }

    /// <summary>Để thử nhanh lúc đang Play: bấm chuột phải vào tên script, chọn dòng này.</summary>
    [ContextMenu("Thử nhanh: coi như đã ủ xong")]
    void BoQua()
    {
        uDat.StopAllCoroutines();
        Renderer datU = uDat.matBeU.GetComponent<Renderer>();           // cho hiện lớp đất dẻo trong bể ủ
        datU.enabled = true;
        datU.material.color = uDat.mauDatU;
        uDat.matBeU.position += Vector3.up * 0.08f;
        boQua = true;
    }
}
