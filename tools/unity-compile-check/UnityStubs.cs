// Unity API 스텁 — View 코드를 Unity 없이 컴파일 검증하기 위한 최소 표면.
// 실행용이 아니며, 실제 동작은 로컬 Unity Editor에서 확인한다.
// 스텁에 없는 API를 View가 쓰기 시작하면 여기에 추가한다 (컴파일 실패로 드러남).
#nullable disable
using System;

namespace UnityEngine
{
    // Unity 6에도 같은 이름이 있다. Kernel EntityId와의 모호한 참조를 CI에서 검출한다.
    public readonly struct EntityId { }
    public struct Vector2Int
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 zero => default;
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float f) => new Vector3(a.x * f, a.y * f, a.z * f);
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) => b;
    }

    public struct Vector3Int
    {
        public int x, y, z;
        public Vector3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Rect
    {
        public bool Contains(Vector2 point)=>false;
        public Rect(float x, float y, float w, float h) { }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1f; }
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => new Color32();
    }

    public struct Color32 : IEquatable<Color32>
    {
        public byte r, g, b, a;
        public bool Equals(Color32 other) => r == other.r && g == other.g && b == other.b && a == other.a;
        public override bool Equals(object o) => o is Color32 c && Equals(c);
        public override int GetHashCode() => 0;
    }

    public static class Mathf
    {
        public static float Clamp(float v, float min, float max) => v;
        public static int Min(int a,int b)=>a<b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int RoundToInt(float f) => (int)f;
        public const float Rad2Deg = 57.29578f;
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Abs(float f) => Math.Abs(f);
        public static float Atan2(float x, float y) => (float)Math.Atan2(x, y);
    }

    public struct Quaternion
    {
        public static Quaternion identity => default;
        public static Quaternion Euler(float x, float y, float z) => default;
        public static Quaternion Euler(Vector3 v) => default;
        public static Quaternion LookRotation(Vector3 direction, Vector3 up) => default;
        public static Quaternion operator *(Quaternion a, Quaternion b) => default;
    }
    public struct Ray { public Vector3 GetPoint(float distance) => default; }
    public struct Bounds
    {
        public Bounds(Vector3 center,Vector3 size) { }
        public bool IntersectRay(Ray ray, out float distance) { distance = 0; return false; }
    }
    public struct Plane
    {
        public Plane(Vector3 normal, Vector3 point) { }
        public bool Raycast(Ray ray, out float distance) { distance = 0; return false; }
    }

    public enum FilterMode { Point }
    public enum TextureWrapMode { Clamp }
    public enum TextureFormat { RGBA32 }

    [Flags]
    public enum HideFlags { None = 0, HideAndDontSave = 61 }

    public class Object
    {
        public static void Destroy(Object obj) { }
        public static T Instantiate<T>(T original, Transform parent, bool worldPositionStays) where T : Object => original;
        public string name { get; set; }
        public HideFlags hideFlags { get; set; }
    }

    public class Texture2D : Object
    {
        public int width => 2;
        public int height => 2;
        public Texture2D(int w, int h, TextureFormat f, bool mip) { }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
        public void SetPixels32(Color32[] colors) { }
        public void Apply() { }
    }

    public class Sprite : Object
    {
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu) => new Sprite();
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    [System.AttributeUsage(System.AttributeTargets.Class)]
    public sealed class CreateAssetMenuAttribute : System.Attribute
    {
        public string fileName;
        public string menuName;
        public int order;
    }

    public class Transform : Object
    {
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 position { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Transform Find(string name) => null;
        public void SetParent(Transform p, bool worldPositionStays) { }
    }

    public class Component : Object
    {
        public Transform transform { get; }
        public GameObject gameObject { get; }
        public T GetComponent<T>() where T : Component => null;
    }

    public class Behaviour : Component { public bool enabled { get; set; } }

    public class MonoBehaviour : Behaviour { }

    public class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { this.name = name; }
        public Transform transform { get; }
        public string tag { get; set; }
        public void SetActive(bool active) { }
        public T AddComponent<T>() where T : Component => null;
        public T GetComponent<T>() where T : Component => null;
        public T[] GetComponentsInChildren<T>() where T : Component => Array.Empty<T>();
    }
    public class MeshRenderer : Component
    {
        public void SetPropertyBlock(MaterialPropertyBlock block) { }
        public bool enabled { get; set; }
        public Bounds bounds => default;
    }

    public class SpriteRenderer : Component
    {
        public Sprite sprite { get; set; }
        public int sortingOrder { get; set; }
        public bool enabled { get; set; }
    }

    public enum CameraClearFlags { SolidColor }

    public class Camera : Component
    {
        public static Camera main => null;
        public bool orthographic { get; set; }
        public float orthographicSize { get; set; }
        public Color backgroundColor { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Vector3 ScreenToWorldPoint(Vector3 p) => p;
        public Ray ScreenPointToRay(Vector3 p) => default;
    }
    public static class Resources { public static T Load<T>(string path) where T : Object => null; }
    public enum LightType { Directional }
    public class Light : Behaviour
    {
        public LightType type;
        public float intensity;
        public Color color;
    }
    public static class RenderSettings
    {
        public static UnityEngine.Rendering.AmbientMode ambientMode;
        public static Color ambientLight;
    }

    public class Grid : Component { public Vector3 cellSize { get; set; } }

    public enum KeyCode { Tab }

    public static class Input
    {
        public static Vector3 mousePosition => default;
        public static Vector2 mouseScrollDelta => default;
        public static bool GetKeyDown(KeyCode k) => false;
        public static bool GetMouseButtonDown(int b) => false;
        public static float GetAxisRaw(string axis) => 0f;
    }

    public static class Time
    {
        public static float deltaTime => 0f;
        public static float unscaledTime => 0f;
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }

    public enum RuntimePlatform { OSXEditor }

    public static class Application
    {
        public static string unityVersion => string.Empty;
        public static RuntimePlatform platform => RuntimePlatform.OSXEditor;
        public static string streamingAssetsPath => string.Empty;
        public static string dataPath => string.Empty;
    }

    public class GUIStyle
    {
        public bool wordWrap { get; set; }
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
        public int fontSize { get; set; }
        public bool richText { get; set; }
    }

    public class GUISkin { public GUIStyle label => null; }

    public static class GUI
    {
        public static GUISkin skin => null;
        public static void Box(Rect r, string text) { }
        public static void Label(Rect r, string text, GUIStyle style) { }
        public static void Label(Rect r, string text) { }
        public static bool Button(Rect r, string text) => false;
        public static string TextField(Rect r, string text) => text;
        public static string PasswordField(Rect r, string password, char mask) => password;
    }

    public class PropertyAttribute : Attribute { }
    public class RangeAttribute : PropertyAttribute { public RangeAttribute(float min, float max) { } }
    public class HeaderAttribute : PropertyAttribute { public HeaderAttribute(string header) { } }
    public class TooltipAttribute : PropertyAttribute { public TooltipAttribute(string tooltip) { } }

    [AttributeUsage(AttributeTargets.Class)]
    public class DisallowMultipleComponent : Attribute { }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class RequireComponent : Attribute { public RequireComponent(Type t) { } }
}

namespace UnityEngine.Tilemaps
{
    public class TileBase : ScriptableObject { }

    public class Tile : TileBase { public Sprite sprite { get; set; } }

    public class Tilemap : Component
    {
        public void SetTile(Vector3Int pos, TileBase tile) { }
        public void ClearAllTiles() { }
    }

    public class TilemapRenderer : Component { public int sortingOrder { get; set; } }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { }
}

namespace UnityEditor
{
    public class MenuItem : Attribute { public MenuItem(string path) { } }

    public static class AssetDatabase { public static void Refresh() { } }

    public static class EditorUtility
    {
        public static void RevealInFinder(string path) { }
    }

    // 스탠드얼론 빌드 API (Editor 전용 빌드 메뉴가 쓴다)
    public enum BuildTarget { StandaloneOSX }

    [Flags]
    public enum BuildOptions { None = 0, Development = 1, ConnectWithProfiler = 2, AllowDebugging = 4 }

    public struct BuildPlayerOptions
    {
        public string[] scenes;
        public string locationPathName;
        public BuildTarget target;
        public BuildOptions options;
    }

    public static class BuildPipeline
    {
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) => null;
    }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown, Succeeded, Failed, Cancelled }

    public class BuildSummary
    {
        public BuildResult result;
        public int totalErrors;
        public TimeSpan totalTime;
    }

    public class BuildReport
    {
        public BuildSummary summary;
    }
}

namespace UnityEditor.SceneManagement
{
    using UnityEngine.SceneManagement;

    public enum NewSceneSetup { EmptyScene }
    public enum NewSceneMode { Single }

    public static class EditorSceneManager
    {
        public static Scene NewScene(NewSceneSetup setup, NewSceneMode mode) => default;
        public static bool SaveScene(Scene scene, string path) => true;
    }
}

namespace UnityEngine
{
    public static class ImageConversion
    {
        public static bool LoadImage(Texture2D texture, byte[] bytes) => true;
    }
}
namespace WebP
{
    public enum Error { Success }
    public static class Texture2DExt
    {
        public static UnityEngine.Texture2D CreateTexture2DFromWebP(byte[] data, bool mipmaps,
            bool linear, out Error error)
        {
            error = Error.Success;
            return null;
        }
    }
}

namespace UnityEngine.Rendering
{
    public enum AmbientMode { Flat }
}

namespace UnityEngine
{
    public static class ColorUtility { public static bool TryParseHtmlString(string html,out Color color) { color=default;return true; } }
    public class MaterialPropertyBlock { public void SetColor(string name,Color color) { } }
    public static class Screen { public static int width=>1280;public static int height=>800; }
}
