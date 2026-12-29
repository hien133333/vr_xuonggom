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

    Rigidbody than;
    Renderer hinh;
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
    void LateUpdate() => ChanSan(false);   // cả với đất di chuyển bằng script (không dùng vật lý)

    void ChanSan(bool vatLy)
    {
        if (chanNguoiChoi == null) { TimNguoiChoi(); if (chanNguoiChoi == null) return; }
        if (than == null) { than = GetComponent<Rigidbody>(); BatVaChamLienTuc(); }
        if (hinh == null) hinh = GetComponentInChildren<Renderer>();

        float day = hinh != null ? hinh.bounds.min.y : transform.position.y;
        float san = MatSan();
        if (day >= san - 0.005f) return;                       // còn ở trên sàn: để vật lý tự lo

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
