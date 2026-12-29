using UnityEngine;
using UnityEngine.InputSystem;
using Unity.XR.CoreUtils;

/// <summary>
/// Cho người chơi đổi độ cao góc nhìn (ngồi / đứng). Gắn lên XR Origin Hands (XR Rig).
/// - Tự chỉnh bằng nút: tay cầm TRÁI, nút Y = nâng lên, nút X = hạ xuống.
///   Thử trên máy tính: Page Up = nâng, Page Down = hạ.
/// - Các vùng VungNgoi gọi DatDoCao() để tự hạ khi tới bàn xoay, tự nâng khi rời đi.
/// Cách làm: dời "Camera Offset" (cha của camera và hai tay cầm) lên / xuống,
/// nên đầu và tay cùng đổi độ cao, sàn và va chạm giữ nguyên.
/// </summary>
public class ChieuCao : MonoBehaviour
{
    [Tooltip("Để trống: tự lấy XR Origin trên cùng object")]
    public XROrigin origin;

    [Header("Giới hạn (mét, so với lúc bắt đầu)")]
    public float thapNhat = -0.7f;
    public float caoNhat = 0.3f;
    [Tooltip("Tốc độ nâng / hạ khi giữ nút (mét mỗi giây)")]
    public float tocDoNut = 0.4f;
    [Tooltip("Tốc độ chuyển khi vào / ra vùng ngồi (mét mỗi giây)")]
    public float tocDoChuyen = 0.8f;

    [Header("Phím thử trên máy tính")]
    public Key phimNang = Key.PageUp;
    public Key phimHa = Key.PageDown;

    /// <summary>Độ lệch hiện tại so với độ cao ban đầu (âm = thấp hơn).</summary>
    public float DoLech { get; private set; }

    Transform cameraOffset;
    float goc;            // độ cao gốc của Camera Offset
    float dich;           // độ lệch mà vùng ngồi muốn
    float tuChinh;        // phần người chơi tự chỉnh thêm bằng nút
    InputAction nutNang, nutHa;

    void Awake()
    {
        if (origin == null) origin = GetComponent<XROrigin>();
        cameraOffset = origin != null && origin.CameraFloorOffsetObject != null
            ? origin.CameraFloorOffsetObject.transform : null;
        if (cameraOffset != null) goc = cameraOffset.localPosition.y;

        nutNang = new InputAction("Nang", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");
        nutHa = new InputAction("Ha", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
    }

    void OnEnable() { nutNang.Enable(); nutHa.Enable(); }
    void OnDisable() { nutNang.Disable(); nutHa.Disable(); }

    /// <summary>Vùng ngồi gọi hàm này: ví dụ -0.45 = hạ 45 cm như ngồi ghế, 0 = đứng.</summary>
    public void DatDoCao(float doLechMuon) => dich = doLechMuon;

    void LateUpdate()
    {
        if (cameraOffset == null) return;

        var kb = Keyboard.current;
        float huong = 0f;
        if (nutNang.IsPressed() || (kb != null && kb[phimNang].isPressed)) huong += 1f;
        if (nutHa.IsPressed() || (kb != null && kb[phimHa].isPressed)) huong -= 1f;
        tuChinh += huong * tocDoNut * Time.deltaTime;

        float muon = Mathf.Clamp(dich + tuChinh, thapNhat, caoNhat);
        tuChinh = muon - dich;                                       // không cho vượt giới hạn
        DoLech = Mathf.MoveTowards(DoLech, muon, tocDoChuyen * Time.deltaTime);

        Vector3 p = cameraOffset.localPosition;
        p.y = goc + DoLech;
        cameraOffset.localPosition = p;
    }

    /// <summary>Đặt lại về độ cao ban đầu (bỏ phần tự chỉnh).</summary>
    public void DatLai() { tuChinh = 0f; dich = 0f; }
}
