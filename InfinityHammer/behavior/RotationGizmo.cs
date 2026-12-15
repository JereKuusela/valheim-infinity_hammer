using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
namespace InfinityHammer;

[HarmonyPatch]
public class RotationGizmo : MonoBehaviour
{
  private const int Segments = 64;
  private const float Radius = 1f;
  private static readonly Vector3 Offset = new(0f, 0.5f, 0f);
  private static readonly Color[] AxisColors = [Color.red, Color.green, Color.blue];
  private static RotationGizmo? Instance;
#nullable disable
  private Renderer Renderer;
  private Material Material;
  private Mesh Mesh;
#nullable enable
  private readonly Color[] Colors = new Color[3 * Segments];
  private int Active = -2;

  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyPostfix]
  static void Create()
  {
    if (Instance || PlaceRotation.Comfy != null || PlaceRotation.Reloaded != null) return;
    Instance = new GameObject("RotationGizmo").AddComponent<RotationGizmo>();
  }

  public void Awake()
  {
    Material = new Material(Shader.Find("Hidden/Internal-Colored"));
    Material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
    Material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
    Material.SetInt("_Cull", (int)CullMode.Off);
    Material.SetInt("_ZWrite", 0);
    Material.SetInt("_ZTest", (int)CompareFunction.Always);
    var vertices = new Vector3[3 * Segments];
    var indices = new int[6 * Segments];
    for (var i = 0; i < Segments; i++)
    {
      var angle = 2f * Mathf.PI * i / Segments;
      var a = Radius * Mathf.Cos(angle);
      var b = Radius * Mathf.Sin(angle);
      vertices[i] = new(0f, a, b);
      vertices[Segments + i] = new(a, 0f, b);
      vertices[2 * Segments + i] = new(a, b, 0f);
      for (var axis = 0; axis < 3; axis++)
      {
        indices[2 * (axis * Segments + i)] = axis * Segments + i;
        indices[2 * (axis * Segments + i) + 1] = axis * Segments + (i + 1) % Segments;
      }
    }
    Mesh = new Mesh { vertices = vertices };
    Mesh.SetIndices(indices, MeshTopology.Lines, 0);
    gameObject.AddComponent<MeshFilter>().mesh = Mesh;
    Renderer = gameObject.AddComponent<MeshRenderer>();
    Renderer.material = Material;
    Renderer.shadowCastingMode = ShadowCastingMode.Off;
  }

  public void LateUpdate()
  {
    var player = Player.m_localPlayer;
    var ghost = player ? player.m_placementGhost : null;
    var active = Configuration.rotateX.Value.IsPressed() ? 0 : Configuration.rotateZ.Value.IsPressed() ? 2 : -1;
    Renderer.enabled = ghost && ghost!.activeSelf && !Configuration.HideRotationGizmo && (active >= 0 || PlaceRotation.Tilt != Quaternion.identity);
    if (!Renderer.enabled) return;
    transform.position = ghost!.transform.position + Offset;
    transform.rotation = ghost.transform.rotation;
    if (active == Active) return;
    Active = active;
    for (var i = 0; i < Colors.Length; i++)
    {
      var axis = i / Segments;
      Colors[i] = AxisColors[axis] with { a = axis == active ? 1f : 0.5f };
    }
    Mesh.colors = Colors;
  }

  public void OnDestroy()
  {
    Destroy(Material);
    Destroy(Mesh);
  }
}
