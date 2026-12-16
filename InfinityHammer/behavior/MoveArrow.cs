using UnityEngine;
using UnityEngine.Rendering;
namespace InfinityHammer;

public class MoveArrow : MonoBehaviour
{
  private const float BlinkTime = 1f;
  private const int Blinks = 2;
  private const float Spacing = 0.75f;
  private const float Margin = 2f;
  private const float Speed = 1.5f;
  private static readonly Vector3 TipTop = new(0f, 0.05f, 0.25f);
  private static readonly Vector3 RightTop = new(0.15f, 0.05f, -0.25f);
  private static readonly Vector3 LeftTop = new(-0.15f, 0.05f, -0.25f);
  private static readonly Vector3 TipBottom = new(0f, -0.05f, 0.25f);
  private static readonly Vector3 RightBottom = new(0.15f, -0.05f, -0.25f);
  private static readonly Vector3 LeftBottom = new(-0.15f, -0.05f, -0.25f);
  public static readonly Vector3[] Head = [
    TipTop, RightTop, LeftTop,
    TipBottom, LeftBottom, RightBottom,
    LeftTop, RightTop, RightBottom, LeftBottom,
    RightTop, TipTop, TipBottom, RightBottom,
    TipTop, LeftTop, LeftBottom, TipBottom,
  ];
  public static readonly int[] HeadTriangles = [0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 8, 9, 10, 11, 12, 10, 12, 13, 14, 15, 16, 14, 16, 17];
  private static MoveArrow? Instance;
#nullable disable
  private GameObject Ghost;
  private Renderer Renderer;
  private Material Material;
  private Mesh Mesh;
#nullable enable
  private int Heads;
  private float Reach;
  private float Length;
  private Vector3[] Vertices = [];
  private Color[] Colors = [];
  private Vector3 LocalCenter;
  private float Timer;

  public static void Show(GameObject ghost)
  {
    if (Instance) Destroy(Instance!.gameObject);
    if (Configuration.HideMoveArrow) return;
    Instance = new GameObject("MoveArrow").AddComponent<MoveArrow>();
    Instance.Init(ghost);
  }

  private void Init(GameObject ghost)
  {
    Ghost = ghost;
    Material = new Material(Shader.Find("Hidden/Internal-Colored"));
    Material.color = Color.red;
    Material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
    Material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
    Material.SetInt("_Cull", (int)CullMode.Back);
    Material.SetInt("_ZWrite", 0);
    Material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
    Mesh = new Mesh();
    gameObject.AddComponent<MeshFilter>().mesh = Mesh;
    Renderer = gameObject.AddComponent<MeshRenderer>();
    Renderer.material = Material;
    Renderer.shadowCastingMode = ShadowCastingMode.Off;

    var rotation = ghost.transform.rotation;
    var frame = Position.Frame(rotation);
    var area = Measure(ghost, frame);
    Reach = area.extents.z;
    LocalCenter = Quaternion.Inverse(rotation) * frame * area.center;
    Length = 2f * (Reach + Margin);
    Heads = Mathf.CeilToInt(Length / Spacing);
    Vertices = new Vector3[Heads * Head.Length];
    Colors = new Color[Heads * Head.Length];
    UpdateVisual();
    var triangles = new int[Heads * HeadTriangles.Length];
    for (var i = 0; i < triangles.Length; i++)
      triangles[i] = HeadTriangles[i % HeadTriangles.Length] + i / HeadTriangles.Length * Head.Length;
    Mesh.triangles = triangles;
    Mesh.bounds = new Bounds(Vector3.zero, (Length + 1f) * Vector3.one);
  }

  public static Bounds Measure(GameObject ghost, Quaternion frame)
  {
    var toFrame = Quaternion.Inverse(frame);
    var piece = Position.CenterPiece ? Position.CenterPiece!.gameObject : ghost;
    Bounds? bounds = null;
    foreach (var renderer in piece.GetComponentsInChildren<MeshRenderer>())
    {
      if (!renderer.enabled) continue;
      var box = renderer.localBounds;
      for (var i = 0; i < 8; i++)
      {
        var corner = box.center + Vector3.Scale(box.extents, new(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1));
        var point = toFrame * (renderer.transform.TransformPoint(corner) - ghost.transform.position);
        var current = bounds ?? new Bounds(point, Vector3.zero);
        current.Encapsulate(point);
        bounds = current;
      }
    }
    return bounds ?? new Bounds(toFrame * (piece.transform.position - ghost.transform.position), Vector3.zero);
  }

  public void LateUpdate()
  {
    Timer += Time.deltaTime;
    var player = Player.m_localPlayer;
    if (!player || !Ghost || Ghost != player.m_placementGhost || Timer >= Blinks * BlinkTime)
    {
      Destroy(gameObject);
      return;
    }
    UpdateVisual();
  }

  private void UpdateVisual()
  {
    Renderer.enabled = Ghost.activeInHierarchy;
    var rotation = Ghost.transform.rotation;
    transform.position = Ghost.transform.position + rotation * LocalCenter;
    var direction = Position.Frame(rotation) * Vector3.forward;
    transform.rotation = Quaternion.LookRotation(direction, Utils.GetMainCamera().transform.position - transform.position);

    var fade = Mathf.Sin(Mathf.PI * Timer / BlinkTime);
    for (var i = 0; i < Heads; i++)
    {
      var path = i * Spacing + Timer * Speed % Spacing;
      var offset = Vector3.forward * (path - Length / 2f);
      var alpha = fade * fade * Mathf.Clamp01(2f * Mathf.Min(path, Length - path)) * Mathf.Clamp01(4f * (Mathf.Abs(offset.z) - Reach) + 1f);
      for (var j = 0; j < Head.Length; j++)
      {
        Vertices[i * Head.Length + j] = Head[j] + offset;
        var shade = j < 6 ? 1f : 0.5f;
        Colors[i * Head.Length + j] = new Color(shade, shade, shade, alpha);
      }
    }
    Mesh.vertices = Vertices;
    Mesh.colors = Colors;
  }

  public void OnDestroy()
  {
    Destroy(Material);
    Destroy(Mesh);
  }
}
