using TMPro;
using UnityEngine;

/// <summary>
/// Bảng hướng dẫn nổi: có nền tối, luôn cách mắt một khoảng cố định, nổi phía trên chỗ đang làm
/// (ví dụ cái bình trên bàn vẽ), đi theo đầu mượt mà. Đứng, ngồi, quay đầu đều đọc được.
/// Dùng: var b = BangNoi.Tao(choLamViec); b.Viet("..."); xong việc thì Destroy(b.gameObject).
/// </summary>
public class BangNoi : MonoBehaviour
{
    public Transform choLamViec;            // bảng nổi phía trên chỗ này trong tầm nhìn
    public float cachMat = 0.7f;
    public float caoHonDo = 14f;
    public float anKhiXa = 3f;              // đứng xa chỗ làm việc quá thì ẩn
    public float lechNgang = 0f;            // lệch sang trái (âm) / phải (dương) bao nhiêu độ so với chỗ làm việc, để khỏi che

    public TextMeshPro chu;
    Transform nen;

    public static BangNoi Tao(Transform choLamViec, string ten = "BangNoi")
    {
        var go = new GameObject(ten);
        var b = go.AddComponent<BangNoi>();
        b.choLamViec = choLamViec;
        b.chu = go.AddComponent<TextMeshPro>();
        b.chu.rectTransform.sizeDelta = new Vector2(0.62f, 0.4f);
        b.chu.fontSize = 0.24f;
        b.chu.alignment = TextAlignmentOptions.Center;
        b.chu.textWrappingMode = TextWrappingModes.Normal;
        b.chu.lineSpacing = 8f;
        b.chu.isOverlay = true;                 // vẽ đè lên mọi thứ: cái bình hay tay cầm ở gần cũng không che mất chữ
        ChuDeDoc.chiLamDep.Add(b.chu);
        ChuDeDoc.LamDep(b.chu);
        b.TaoNen();
        return b;
    }

    public void Viet(string noiDung)
    {
        if (chu != null && chu.text != noiDung) chu.text = noiDung;
    }

    void TaoNen()
    {
        var sh = Shader.Find("UI/Default");                                   // cho phép vẽ đè (không bị vật ở gần che)
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) return;
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Nen";
        Destroy(q.GetComponent<Collider>());
        var m = new Material(sh);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
        m.renderQueue = 3990;                                                  // vẽ trước chữ, sau mọi vật
        Color mau = new Color(0.06f, 0.05f, 0.04f, 0.78f);
        m.SetColor("_BaseColor", mau);
        m.color = mau;
        var ve = q.GetComponent<Renderer>();
        ve.sharedMaterial = m;
        ve.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        nen = q.transform;
        nen.SetParent(transform, false);
    }

    void LateUpdate()
    {
        Camera mat = Camera.main;
        if (mat == null || choLamViec == null || chu == null) return;
        Vector3 viTriMat = mat.transform.position;
        bool gan = Vector3.Distance(viTriMat, choLamViec.position) < anKhiXa;
        chu.enabled = gan;
        if (nen != null) nen.gameObject.SetActive(gan && chu.text.Length > 0);
        if (!gan) return;

        Vector3 huong = (choLamViec.position - viTriMat).normalized;
        Vector3 phai = Vector3.Cross(Vector3.up, huong);
        if (phai.sqrMagnitude < 0.0001f) phai = mat.transform.right;
        huong = Quaternion.AngleAxis(-caoHonDo, phai.normalized) * huong;
        if (lechNgang != 0f) huong = Quaternion.AngleAxis(lechNgang, Vector3.up) * huong;
        float xaViec = Vector3.Distance(viTriMat, choLamViec.position);
        Vector3 den = viTriMat + huong * Mathf.Clamp(Mathf.Min(cachMat, xaViec * 0.7f), 0.35f, cachMat);   // đứng sát bình thì bảng lại gần mắt hơn bình
        float muot = 1f - Mathf.Exp(-6f * Time.deltaTime);
        transform.position = (transform.position - den).sqrMagnitude > 1f ? den : Vector3.Lerp(transform.position, den, muot);
        transform.rotation = Quaternion.LookRotation(transform.position - viTriMat);

        if (nen != null)
        {
            chu.ForceMeshUpdate();
            Bounds b = chu.textBounds;
            nen.localPosition = new Vector3(b.center.x, b.center.y, 0.005f);
            nen.localScale = new Vector3(b.size.x + 0.06f, b.size.y + 0.05f, 1f);
        }
    }
}
