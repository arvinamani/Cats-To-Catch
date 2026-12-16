using UnityEngine;

public class ColliderMassAdder : MonoBehaviour
{
    [Header("Ayarlar")]
    public bool isConvex = false; // RigidBody ile etkileşime girecekse true yap
    public bool isTrigger = false;

    [ContextMenu("Hiyerarşiye Collider Ekle")]
    public void AddColliders()
    {
        // Sadece MeshFilter olan (görseli olan) objeleri bulur
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
        int count = 0;

        foreach (var filter in filters)
        {
            // Zaten collider varsa atla
            if (filter.GetComponent<Collider>() != null) continue;

            MeshCollider mc = filter.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = filter.sharedMesh;
            mc.convex = isConvex;
            mc.isTrigger = isTrigger;
            count++;
        }

        Debug.Log($"{count} adet objeye Mesh Collider başarıyla eklendi!");
    }
}