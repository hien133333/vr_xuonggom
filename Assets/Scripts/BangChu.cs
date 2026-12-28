using TMPro;
using UnityEngine;

/// <summary>
/// Dòng chữ hướng dẫn nổi trong không gian, luôn quay mặt về người chơi.
/// Không phải gắn tay: script khác gọi BangChu.Tao(...) để tạo rồi gọi Viet(...) để đổi chữ.
/// </summary>
public class BangChu : MonoBehaviour
{
    TextMeshPro chu;

    public static BangChu Tao(string ten, Vector3 viTri)
    {
        var bang = new GameObject(ten).AddComponent<BangChu>();
        bang.transform.position = viTri;
        bang.chu = bang.gameObject.AddComponent<TextMeshPro>();
        bang.chu.rectTransform.sizeDelta = new Vector2(1.8f, 0.4f);
        bang.chu.fontSize = 1.1f;
        bang.chu.alignment = TextAlignmentOptions.Center;
        bang.chu.text = "";
        VienDen(bang.chu);
        return bang;
    }

    /// <summary>Viền chữ màu đen, để chữ trắng vẫn đọc được khi phía sau là trời sáng.</summary>
    public static void VienDen(TMP_Text chu)
    {
        Material son = chu.fontMaterial;
        son.EnableKeyword("OUTLINE_ON");
        son.SetColor("_OutlineColor", Color.black);
        son.SetFloat("_OutlineWidth", 0.25f);
        son.SetFloat("_FaceDilate", 0.2f);
    }

    public void Viet(string noiDung)
    {
        chu.text = noiDung;
    }

    void LateUpdate()
    {
        Camera mat = Camera.main;
        if (mat == null) return;
        Vector3 nhin = transform.position - mat.transform.position;
        nhin.y = 0f;
        if (nhin.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(nhin);
    }
}
