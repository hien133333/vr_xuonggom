using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Chặn đầu người chơi đi xuyên tường, cột, kệ, lò...
/// Khi đeo kính đi bộ thật (hoặc dùng phím WASD trên máy tính để đi), camera có thể thò vào trong vật.
/// Script này đẩy cả người chơi (XR Origin) lùi ra ngoài mặt vật, và chặn không cho đi lọt qua tường mỏng
/// khi bước nhanh. Dịch chuyển tức thời (teleport) vẫn dùng bình thường.
/// Tự chạy khi vào scene, không cần gắn vào đâu.
/// </summary>
public class ChanTuong : MonoBehaviour
{
    [Tooltip("Bỏ tick để tắt chặn tường")]
    public bool bat = true;
    [Tooltip("Đầu người chơi giữ cách mặt tường ít nhất bao nhiêu mét")]
    public float banKinh = 0.18f;
    [Tooltip("Một khung hình đầu đi xa hơn mức này (mét) thì coi là dịch chuyển tức thời, không chặn")]
    public float nguongDichChuyen = 0.5f;

    Camera mat;
    Transform goc;                          // XR Origin: dời cái này là dời cả người chơi
    SphereCollider dau;                     // khối cầu ảo quanh đầu, chỉ dùng để đo độ lấn vào vật
    Vector3 truoc;
    bool coTruoc;
    readonly Collider[] gan = new Collider[32];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void TuChay()
    {
        if (FindAnyObjectByType<ChanTuong>() != null) return;
        new GameObject("ChanTuong").AddComponent<ChanTuong>();
    }

    void Start()
    {
        var doDau = new GameObject("DauNguoiChoi_Do");
        doDau.layer = 2;                    // Ignore Raycast: không làm vướng tia của tay
        dau = doDau.AddComponent<SphereCollider>();
        dau.isTrigger = true;
        dau.radius = banKinh;
        doDau.transform.SetParent(transform, false);
    }

    bool TimNguoiChoi()
    {
        if (mat == null) mat = Camera.main;
        if (mat == null) return false;
        if (goc == null)
        {
            var cc = mat.GetComponentInParent<CharacterController>();
            if (cc == null) cc = FindAnyObjectByType<CharacterController>();
            goc = cc != null ? cc.transform : (mat.transform.parent != null && mat.transform.parent.parent != null ? mat.transform.parent.parent : mat.transform.parent);
        }
        return goc != null;
    }

    /// <summary>Vật này có chặn đầu người chơi không.</summary>
    bool Chan(Collider c)
    {
        if (c == null || !c.enabled || c.isTrigger || c == dau) return false;
        if (c is CharacterController) return false;
        if (goc != null && c.transform.IsChildOf(goc)) return false;            // tay, thân người chơi
        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return false;     // đồ đang rơi, lăn
        if (c.GetComponentInParent<XRGrabInteractable>() != null) return false; // đồ cầm được: đất, bình, bút, gáo...
        return true;
    }

    void LateUpdate()
    {
        if (!bat || !TimNguoiChoi()) return;
        dau.radius = banKinh;
        Vector3 p = mat.transform.position;

        // 1. Bước nhanh qua tường mỏng: quét từ chỗ cũ tới chỗ mới, gặp vật thì dừng trước mặt vật
        if (coTruoc)
        {
            Vector3 di = p - truoc; di.y = 0f;
            float xa = di.magnitude;
            if (xa > 0.001f && xa < nguongDichChuyen)
            {
                Vector3 huong = di / xa;
                float gan1 = float.MaxValue;
                foreach (var h in Physics.SphereCastAll(truoc, banKinh * 0.8f, huong, xa, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance > 0f && h.distance < gan1 && Chan(h.collider)) gan1 = h.distance;
                if (gan1 < float.MaxValue)
                {
                    Vector3 an = truoc + huong * Mathf.Max(0f, gan1 - 0.01f);
                    Vector3 lui = an - p; lui.y = 0f;
                    goc.position += lui;
                    p += lui;
                }
            }
        }

        // 2. Đầu đang lấn vào vật: đẩy lùi ra ngoài (chỉ theo chiều ngang, không nhấc người lên xuống)
        for (int lan = 0; lan < 3; lan++)
        {
            int n = Physics.OverlapSphereNonAlloc(p, banKinh, gan, ~0, QueryTriggerInteraction.Ignore);
            Vector3 tong = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Collider c = gan[i];
                if (!Chan(c)) continue;
                if (Physics.ComputePenetration(dau, p, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 huong, out float sau))
                    tong += huong * sau;
            }
            tong.y = 0f;
            if (tong.sqrMagnitude < 0.000001f) break;
            goc.position += tong;
            p += tong;
        }

        truoc = mat.transform.position;
        coTruoc = true;
    }
}
