using UnityEngine;

/// <summary>
/// Viên vàng xoay xoay lơ lửng, đứng xa cũng thấy phải đi về đâu.
/// Không phải gắn tay: script khác gọi DauCho.Tao(...) để tạo, xong việc thì Destroy.
/// </summary>
public class DauCho : MonoBehaviour
{
    Vector3 cho;
    float nhun = 0.06f;

    public static DauCho Tao(string ten, Vector3 viTri, float coTo = 0.12f)
    {
        GameObject vien = GameObject.CreatePrimitive(PrimitiveType.Cube);
        vien.name = ten;
        Destroy(vien.GetComponent<Collider>());                         // chỉ để nhìn, không cản tay
        vien.GetComponent<Renderer>().material.color = new Color(1f, 0.78f, 0.1f);
        vien.transform.localScale = Vector3.one * coTo;
        vien.transform.position = viTri;
        DauCho dau = vien.AddComponent<DauCho>();
        dau.cho = viTri;
        dau.nhun = coTo * 0.5f;                                        // viên nhỏ thì nhún nhẹ
        return dau;
    }

    void Update()
    {
        transform.SetPositionAndRotation(cho + Vector3.up * (nhun * Mathf.Sin(Time.time * 3f)),
            Quaternion.Euler(0f, Time.time * 90f, 0f) * Quaternion.Euler(45f, 0f, 35.3f));
    }
}
