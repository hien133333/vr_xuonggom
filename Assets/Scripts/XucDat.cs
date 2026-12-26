using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Bước 1.1: cầm xẻng xúc đất thô, đổ vào bể đánh. Gắn lên SM_Xeng.
/// Đưa lưỡi xẻng tới gần đống đất -> có đất trên xẻng. Đưa xẻng tới gần bể -> đất được hất vào bể.
/// Thả tay ra thì xẻng tự về chỗ cũ.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class XucDat : MonoBehaviour
{
    [Header("Ba món liên quan")]
    [Tooltip("Đống đất thô: SM_DongDatTho")]
    public Transform dongDat;
    [Tooltip("Cục đất hiện trên lưỡi xẻng: SM_DatTrenXeng")]
    public Transform datTrenXeng;
    [Tooltip("Mặt nước trong bể đánh: SM_Mat_BeDanh")]
    public Transform matBe;

    [Header("Luật chơi")]
    [Tooltip("Đổ đủ bao nhiêu xẻng thì xong")]
    public int soXengCan = 3;
    [Tooltip("Lưỡi xẻng cách mép đống đất bao nhiêu mét thì xúc được. Càng lớn càng dễ")]
    public float tamXuc = 0.3f;
    [Tooltip("Lưỡi xẻng cách mặt nước bao nhiêu mét (tính ngang) thì đổ được. Càng lớn càng dễ")]
    public float tamDo = 0.35f;
    [Tooltip("Việc sẽ làm khi đổ đủ, ví dụ mở bước khuấy")]
    public UnityEvent khiXong;

    public int SoXengDaDo { get; private set; }
    public bool DangCoDat { get; private set; }
    public bool DaXong => SoXengDaDo >= soXengCan;

    XRGrabInteractable cam;
    IXRSelectInteractor tay;
    CharacterController nguoiChoi;
    Vector3 viTriGoc;
    Quaternion gocXoayGoc;
    Coroutine dangVe;
    float lucCam, lucXuc;                   // cầm xẻng, xúc đất lúc mấy giây
    bool dangDo;                            // đất đang bay vào bể
    Bounds vungXuc;                         // vùng quanh đống đất, xúc được trong vùng này

    // Chạy một lần lúc gắn script vào xẻng: tự chỉnh các ô và tự tìm ba món theo tên.
    void Reset()
    {
        var than = GetComponent<Rigidbody>();
        than.isKinematic = true;
        than.useGravity = false;

        var grab = GetComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;       // nắm chỗ nào thì cầm đúng chỗ đó
        grab.throwOnDetach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;    // chỉ từ xa thì xẻng bay về tay

        var vo = GetComponent<MeshCollider>();
        if (vo != null) vo.convex = true;   // vùng cầm to hơn cán xẻng một chút, dễ nắm

        dongDat = Tim("SM_DongDatTho");
        datTrenXeng = Tim("SM_DatTrenXeng");
        matBe = Tim("SM_Mat_BeDanh");
    }

    static Transform Tim(string ten)
    {
        GameObject vat = GameObject.Find(ten);
        return vat != null ? vat.transform : null;
    }

    void Awake()
    {
        cam = GetComponent<XRGrabInteractable>();
        viTriGoc = transform.position;
        gocXoayGoc = transform.rotation;
        if (datTrenXeng != null) datTrenXeng.gameObject.SetActive(false);
        if (dongDat == null) return;
        vungXuc = dongDat.GetComponent<Renderer>().bounds;              // đo lúc đống đất còn đầy, đất vơi vẫn dễ xúc
        vungXuc.Expand(new Vector3(tamXuc * 2f, 0.9f, tamXuc * 2f));    // nới rộng ra xung quanh và lên cao 45 cm
    }

    void OnEnable()
    {
        cam.selectEntered.AddListener(KhiCam);
        cam.selectExited.AddListener(KhiTha);
    }

    void OnDisable()
    {
        cam.selectEntered.RemoveListener(KhiCam);
        cam.selectExited.RemoveListener(KhiTha);
    }

    void KhiCam(SelectEnterEventArgs args)
    {
        tay = args.interactorObject;
        lucCam = Time.time;
        if (dangVe != null) StopCoroutine(dangVe);
        nguoiChoi = tay.transform.GetComponentInParent<CharacterController>();
        ChoXuyenNguoi(true);                // không để xẻng đang cầm cản bước chân
        Debug.Log("Đã cầm xẻng");
    }

    void KhiTha(SelectExitEventArgs args)
    {
        tay = null;
        if (DangCoDat)
        {
            DangCoDat = false;
            datTrenXeng.gameObject.SetActive(false);
        }
        if (isActiveAndEnabled) dangVe = StartCoroutine(VeChoCu());
    }

    void Update()
    {
        if (tay == null || DaXong || dongDat == null || datTrenXeng == null || matBe == null) return;

        Vector3 luoi = DiemLuoi();
        if (!DangCoDat && !dangDo && Time.time - lucCam > 0.6f && ChamDongDat(luoi)) Xuc(luoi);   // chờ xẻng bay về tay xong
        else if (DangCoDat && Time.time - lucXuc > 0.5f && GanBe(luoi)) StartCoroutine(Do());
    }

    /// <summary>Điểm giữa lưỡi xẻng, tính theo mét trong scene.</summary>
    public Vector3 DiemLuoi()
    {
        Bounds b = GetComponent<MeshFilter>().sharedMesh.bounds;
        return transform.TransformPoint(new Vector3(b.center.x, b.center.y, b.min.z + b.size.z * 0.12f));
    }

    bool ChamDongDat(Vector3 luoi)
    {
        return vungXuc.Contains(luoi) && !GanBe(luoi);                  // đang ở sát bể thì phải lùi lại mới xúc tiếp
    }

    bool GanBe(Vector3 luoi)
    {
        Bounds be = matBe.GetComponent<Renderer>().bounds;
        be.Expand(new Vector3(tamDo * 2f, 0f, tamDo * 2f));             // tới gần bể là đổ được, không cần nhấc cao
        return luoi.x > be.min.x && luoi.x < be.max.x && luoi.z > be.min.z && luoi.z < be.max.z
            && luoi.y > be.max.y - 0.7f && luoi.y < be.max.y + 1.2f;
    }

    void Xuc(Vector3 luoi)
    {
        DangCoDat = true;
        lucXuc = Time.time;
        Vector3 matLuoi = transform.TransformDirection(Vector3.up);     // hướng vuông góc với lưỡi xẻng
        Camera mat = Camera.main;
        Vector3 huongMat = mat != null ? mat.transform.position - luoi : Vector3.up;
        if (Vector3.Dot(matLuoi, huongMat) < 0f) matLuoi = -matLuoi;    // đất nằm ở mặt xẻng mà người chơi nhìn thấy
        datTrenXeng.SetParent(null, true);
        datTrenXeng.rotation = Quaternion.FromToRotation(datTrenXeng.forward, matLuoi) * datTrenXeng.rotation;
        datTrenXeng.position = luoi + matLuoi * 0.005f;
        datTrenXeng.SetParent(transform, true);
        datTrenXeng.gameObject.SetActive(true);
        dongDat.localScale *= 0.9f;                                     // đống đất vơi đi một chút
        Rung(0.5f, 0.12f);
        Debug.Log("Đã xúc đất, giờ đưa tới gần bể");
    }

    IEnumerator Do()
    {
        DangCoDat = false;
        dangDo = true;
        Rung(0.3f, 0.08f);

        // Đất rời khỏi xẻng, bay vòng qua thành bể rồi rơi xuống giữa mặt nước, trong 0,6 giây.
        datTrenXeng.SetParent(null, true);
        Vector3 tu = datTrenXeng.position;
        Vector3 den = matBe.GetComponent<Renderer>().bounds.center;
        float dinh = Mathf.Max(tu.y, den.y + 0.35f) + 0.1f;             // chỗ cao nhất, qua khỏi thành bể
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            Vector3 p = Vector3.Lerp(tu, den, t);
            p.y = Mathf.Lerp(Mathf.Lerp(tu.y, dinh * 2f - (tu.y + den.y) * 0.5f, t), Mathf.Lerp(dinh * 2f - (tu.y + den.y) * 0.5f, den.y, t), t);
            datTrenXeng.position = p;
            yield return null;
        }
        datTrenXeng.gameObject.SetActive(false);
        matBe.position += Vector3.up * 0.01f;                           // nước dâng lên 1 cm
        dangDo = false;
        SoXengDaDo++;
        Debug.Log("Đã đổ " + SoXengDaDo + "/" + soXengCan + " xẻng đất vào bể");

        if (SoXengDaDo == soXengCan)
        {
            Debug.Log("Xong bước xúc đất");
            khiXong.Invoke();
        }
    }

    IEnumerator VeChoCu()
    {
        Vector3 tuViTri = transform.position;
        Quaternion tuGoc = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(tuViTri, viTriGoc, t), Quaternion.Slerp(tuGoc, gocXoayGoc, t));
            yield return null;
        }
        transform.SetPositionAndRotation(viTriGoc, gocXoayGoc);
        ChoXuyenNguoi(false);
        dangVe = null;
    }

    void ChoXuyenNguoi(bool xuyen)
    {
        if (nguoiChoi == null) return;
        foreach (Collider vo in GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(vo, nguoiChoi, xuyen);
    }

    void Rung(float manh, float giay)
    {
        if (tay is XRBaseInputInteractor tayCam) tayCam.SendHapticImpulse(manh, giay);
    }
}