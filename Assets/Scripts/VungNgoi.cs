using UnityEngine;

/// <summary>
/// Vùng ngồi: người chơi đứng trong vùng thì góc nhìn tự hạ xuống như ngồi ghế, ra khỏi vùng thì đứng dậy.
/// Gắn lên một object trống có Box Collider (tick Is Trigger), đặt bao quanh chỗ ngồi (ví dụ trước bàn xoay).
/// Mỗi khung hình kiểm tra vị trí đầu người chơi (camera) theo chiều ngang có nằm trong hộp không,
/// nên đi bộ hay dịch chuyển (teleport) vào đều nhận ra.
/// </summary>
[RequireComponent(typeof(Collider))]
public class VungNgoi : MonoBehaviour
{
    [Tooltip("Hạ bao nhiêu mét khi ngồi (âm). Ghế thấp bên bàn xoay: khoảng -0.45")]
    public float doLechKhiNgoi = -0.45f;
    [Tooltip("Để trống: tự tìm ChieuCao trong scene")]
    public ChieuCao chieuCao;

    Collider vung;
    Transform dau;
    bool dangNgoi;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Start()
    {
        vung = GetComponent<Collider>();
        if (chieuCao == null) chieuCao = FindFirstObjectByType<ChieuCao>();
        if (Camera.main != null) dau = Camera.main.transform;
    }

    void Update()
    {
        if (chieuCao == null || dau == null) return;
        Bounds b = vung.bounds;
        Vector3 p = dau.position;
        bool trong = p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;  // bỏ qua chiều cao
        if (trong == dangNgoi) return;
        dangNgoi = trong;
        chieuCao.DatDoCao(trong ? doLechKhiNgoi : 0f);
    }
}
