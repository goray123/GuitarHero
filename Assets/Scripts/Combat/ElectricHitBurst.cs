using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class ElectricHitBurst : MonoBehaviour
{
    private static readonly int EffectId = Shader.PropertyToID("_Effect");
    private static readonly Vector3[] Corners =
    {
        new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f)
    };
    private static readonly Vector2[] UVs = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
    private static readonly int[] Triangles = { 0, 1, 2, 0, 2, 3 };

    private Mesh mesh;
    private MeshRenderer burstRenderer;
    private MaterialPropertyBlock properties;
    private float startedAt;
    private float duration;
    private float seed;
    private float heavy;

    public static void Play(Component owner, Material material, Vector2 point, Vector2 direction, float scale,
        int sortingLayer, int sortingOrder, bool heavy = false)
    {
        if (material == null) return;
        var root = new GameObject("Electric Hit Burst");
        root.layer = owner.gameObject.layer;
        SceneManager.MoveGameObjectToScene(root, owner.gameObject.scene);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        root.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, 0f, angle));
        root.transform.localScale = Vector3.one * (0.66f * Mathf.Max(0.01f, scale));
        root.AddComponent<ElectricHitBurst>().Begin(material, sortingLayer, sortingOrder, heavy);
    }

    private void Begin(Material material, int sortingLayer, int sortingOrder, bool heavyHit)
    {
        mesh = new Mesh { name = "Electric Impact Quad", vertices = Corners, uv = UVs, triangles = Triangles };
        GetComponent<MeshFilter>().sharedMesh = mesh;
        burstRenderer = GetComponent<MeshRenderer>();
        burstRenderer.sharedMaterial = material;
        burstRenderer.sortingLayerID = sortingLayer;
        burstRenderer.sortingOrder = sortingOrder;
        burstRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        burstRenderer.receiveShadows = false;

        properties = new MaterialPropertyBlock();
        // 타격 이펙트가 게임 플레이의 랜덤 상태를 소비하지 않도록 인스턴스마다 시드를 지정.
        seed = Mathf.Repeat(GetInstanceID() * 0.1031f, 113f);
        heavy = heavyHit ? 1f : 0f;
        duration = heavyHit ? 0.19f : 0.14f;
        startedAt = Time.unscaledTime;
        UpdateSpark(0f);
    }

    private void Update()
    {
        if (properties == null) return;
        float progress = (Time.unscaledTime - startedAt) / duration;
        if (progress < 1f)
            UpdateSpark(progress);
        else
            Destroy(gameObject);
    }

    private void UpdateSpark(float progress)
    {
        properties.SetVector(EffectId, new Vector4(progress, seed, heavy, 0f));
        burstRenderer.SetPropertyBlock(properties);
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
