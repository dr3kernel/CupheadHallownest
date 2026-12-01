using System;
using System.Collections.Generic;

namespace UnityEngine
{
    // Deliberately synthetic. Physics2D returns prerecorded answers supplied by each case.
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public static Vector2 up => new Vector2(0, 1);
        public static Vector2 down => new Vector2(0, -1);
        public static Vector2 right => new Vector2(1, 0);
        public static Vector2 left => new Vector2(-1, 0);
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector2 normalized => magnitude > 0f ? this * (1f / magnitude) : zero;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => a + -b;
        public static Vector2 operator -(Vector2 a) => a * -1f;
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator *(float k, Vector2 a) => a * k;
        public static Vector2 MoveTowards(Vector2 a, Vector2 b, float distance)
        {
            var offset = b - a;
            return offset.magnitude <= distance ? b : a + offset.normalized * distance;
        }
        public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
        public static Vector2 Reflect(Vector2 v, Vector2 n) => v - n * (2f * (v.x * n.x + v.y * n.y));
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a * (1f - t) + b * t;
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
    }

    public struct Quaternion
    {
        public Vector3 eulerAngles;
        public static Quaternion identity => default;
        public static Quaternion Euler(float x, float y, float z) =>
            new Quaternion { eulerAngles = new Vector3(x, y, z) };
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            float angle = q.eulerAngles.z * Mathf.Deg2Rad;
            return new Vector3(v.x * Mathf.Cos(angle) - v.y * Mathf.Sin(angle),
                v.x * Mathf.Sin(angle) + v.y * Mathf.Cos(angle), v.z);
        }
    }

    public static class Mathf
    {
        public const float Deg2Rad = (float)(Math.PI / 180d), Rad2Deg = (float)(180d / Math.PI);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public const float PI = (float)Math.PI;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float PingPong(float t, float count) => count - Abs(Repeat(t, count * 2) - count);
        public static float Abs(float a) => Math.Abs(a);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Round(float value) => (float)Math.Round(value);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Clamp(int a, int min, int max) => Math.Max(min, Math.Min(a, max));
        public static float Clamp(float a, float min, float max) => Math.Max(min, Math.Min(a, max));
        public static float Clamp01(float a) => Math.Max(0f, Math.Min(1f, a));
        public static float Repeat(float a, float length) => a - (float)Math.Floor(a / length) * length;
        public static float Sign(float a) => a < 0f ? -1f : 1f;
    }

    public static class Random
    {
        public static float Range(float min, float max) => (min + max) * 0.5f;
    }

    public sealed class GameObject
    {
        internal static int NextInstanceId;
        private readonly int id = ++NextInstanceId;
        public int GetInstanceID() => id;
        public bool activeInHierarchy = true;
        public string tag;
        public int layer;
        public readonly Transform transform;
        internal readonly List<MonoBehaviour> Components = new List<MonoBehaviour>();
        public readonly string name;
        public GameObject(string name = null) { this.name = name; transform = new Transform(this); }
        internal Action<bool> OnActiveChange { get; set; }
        public void SetActive(bool value)
        {
            if (activeInHierarchy == value) return;
            activeInHierarchy = value;
            OnActiveChange?.Invoke(value);
        }

        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            var component = new T { gameObject = this };
            Components.Add(component);
            return component;
        }
    }

    public sealed class Transform
    {
        private readonly GameObject gameObject;
        public string name => gameObject.name;
        public Transform parent;
        internal readonly List<Transform> Children = new List<Transform>();
        internal int RendererScans;
        public Vector3 position, localPosition, localScale = Vector3.one;
        public Vector3 lossyScale => localScale;
        public void SetParent(Transform value, bool worldPositionStays)
        {
            parent?.Children.Remove(this);
            parent = value;
            parent?.Children.Add(this);
        }
        public Vector3 InverseTransformPoint(Vector3 point)
        {
            point = (parent == null ? point - position : parent.InverseTransformPoint(point)) - localPosition;
            return new Vector3(point.x / localScale.x, point.y / localScale.y, point.z / localScale.z);
        }
        public Vector3 InverseTransformVector(Vector3 vector)
        {
            if (parent != null) vector = parent.InverseTransformVector(vector);
            return new Vector3(vector.x / localScale.x, vector.y / localScale.y, vector.z / localScale.z);
        }
        public Vector3 TransformPoint(float x, float y, float z)
        {
            var point = localPosition + new Vector3(x * localScale.x, y * localScale.y, z * localScale.z);
            return parent == null ? position + point : parent.TransformPoint(point.x, point.y, point.z);
        }
        public Quaternion rotation;
        public Quaternion localRotation { get => rotation; set => rotation = value; }
        internal Transform(GameObject owner) { gameObject = owner; }
        public Transform Find(string name) => Children.Find(child => child.gameObject.name == name);
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class
        {
            var list = new List<T>();
            GetComponentsInChildren(includeInactive, list);
            return list.ToArray();
        }
        public void GetComponentsInChildren<T>(bool includeInactive, List<T> list) where T : class
        {
            RendererScans++;
            list.Clear();
            CollectChildren(list);
        }
        private void CollectChildren<T>(List<T> list) where T : class
        {
            foreach (var comp in gameObject.Components)
                if (comp is T value) list.Add(value);
            foreach (var child in Children) child.CollectChildren(list);
        }
        public T GetComponent<T>() where T : class => gameObject.Components.Find(c => c is T) as T;
        public void GetComponents<T>(List<T> results) where T : class
        {
            results.Clear();
            foreach (var component in gameObject.Components)
                if (component is T value) results.Add(value);
        }
        public bool IsChildOf(Transform root)
        {
            for (var node = this; node != null; node = node.parent)
                if (node == root) return true;
            return false;
        }
    }

    public class Component
    {
        private readonly int id = ++GameObject.NextInstanceId;
        public GameObject gameObject = new GameObject();
        public Transform transform => gameObject.transform;
        public string name = "fixture";
        public int GetInstanceID() => id;
        public T GetComponent<T>() where T : class => transform.GetComponent<T>();
        public T GetComponentInChildren<T>() where T : class =>
            Array.Find(GetComponentsBelow<T>(), component => component != null);
        private T[] GetComponentsBelow<T>() where T : class => transform.GetComponentsInChildren<T>(false);
        protected static void Destroy(GameObject value) { value.activeInHierarchy = false; }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public virtual bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    }
    public class MonoBehaviour : Behaviour
    {
        protected static T[] FindObjectsOfType<T>() => Array.Empty<T>();
        protected static void Destroy(Component value) { }
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : class =>
            transform.GetComponentsInChildren<T>(includeInactive);
    }

    public sealed class Sprite
    {
        public string name = "fixture sprite";
        public Texture2D texture;
        public Vector2[] uv;
        public SpritePackingRotation packingRotation;
        public Vector2[] vertices;
        public float pixelsPerUnit = 1f;
        public Bounds bounds = new Bounds { extents = new Vector3(40, 64, 0) };
    }
    public enum SpritePackingRotation { None }
    public sealed class Rigidbody2D : MonoBehaviour { public Vector2 velocity; public float gravityScale = 1f; }
    public sealed class MissingComponentException : Exception
    {
        public MissingComponentException(string text) : base(text) { }
    }
    public static class Object
    {
        public static void DontDestroyOnLoad(GameObject go) { }
        public static void Destroy(GameObject go) { go.SetActive(false); }
        public static void Destroy(Texture2D texture) { texture.Destroyed = true; }
    }
    public struct Color
    {
        private float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color Lerp(Color x, Color y, float t) => new Color(Mathf.Lerp(x.r, y.r, t),
            Mathf.Lerp(x.g, y.g, t), Mathf.Lerp(x.b, y.b, t), Mathf.Lerp(x.a, y.a, t));
    }
    public class Renderer : MonoBehaviour { public bool forceRenderingOff; }
    public class SpriteRenderer : Renderer
    {
        public Sprite sprite;
        public Color color;
        public bool flipX;
        public int sortingLayerID, sortingOrder;
        public string sortingLayerName;
    }
    public sealed class MeshRenderer : Renderer
    {
        public int sortingLayerID, sortingOrder;
        public Bounds bounds;
    }

    public struct Bounds
    {
        public Vector3 center, extents;
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
        public Vector3 size => extents * 2f;
    }
    public class Collider2D : MonoBehaviour
    {
        public Bounds bounds;
        public bool isTrigger;
        public HealthManager Enemy;
        public Vector2 ClosestPoint(Vector2 point) => transform.position;
        public T GetComponentInParent<T>() where T : class
        {
            if (Enemy is T enemy) return enemy;
            for (var node = transform; node != null; node = node.parent)
                if (node.GetComponent<T>() is T component) return component;
            return null;
        }
    }
    public sealed class CircleCollider2D : Collider2D { }
    public sealed class BoxCollider2D : Collider2D { public Vector2 offset, size; }
    public struct ContactFilter2D { public bool useLayerMask, useTriggers; public int layerMask; }

    public struct RaycastHit2D
    {
        public Collider2D collider;
        public Vector2 point, centroid, normal;
        public float distance;
    }

    public static class LayerMask
    {
        public static int GetMask(params string[] names) => 0;
        public static int NameToLayer(string name) => name == "Enemies" ? 11 : -1;
    }

    public static class Physics2D
    {
        internal static Func<Vector2, float, Vector2, float, RaycastHit2D[]> Cast { get; set; }
        internal static Func<Vector2, Vector2, float, Vector2, float, RaycastHit2D[]> BoxCast { get; set; }
        public static int BoxCastNonAlloc(Vector2 at, Vector2 size, float angle, Vector2 dir, RaycastHit2D[] buffer,
            float distance, int mask) => Copy(BoxCast != null ? BoxCast(at, size, angle, dir, distance) :
                Cast?.Invoke(at, size.y * .5f, dir, distance), buffer);
        internal static Func<Vector2, float, Collider2D[]> Overlap { get; set; }
        internal static Func<Vector2, Vector2, float, Collider2D[]> OverlapBox { get; set; }
        internal static Collider2D[] LastOverlapBuffer;
        internal static Func<Vector2, Vector2, RaycastHit2D[]> Line { get; set; }
        public static int Linecast(Vector2 from, Vector2 to, ContactFilter2D filter, RaycastHit2D[] buffer) =>
            Copy(Line?.Invoke(from, to), buffer);
        public static int Raycast(Vector2 from, Vector2 dir, ContactFilter2D filter, RaycastHit2D[] buffer, float distance) =>
            Copy(Cast?.Invoke(from, 0, dir, distance), buffer);
        public static int CircleCastNonAlloc(Vector2 at, float radius, Vector2 dir, RaycastHit2D[] buffer, float distance, int mask) =>
            Copy(Cast?.Invoke(at, radius, dir, distance), buffer);
        public static int RaycastNonAlloc(Vector2 at, Vector2 dir, RaycastHit2D[] buffer, float distance, int mask) =>
            Copy(Cast?.Invoke(at, 0, dir, distance), buffer);
        public static int OverlapCircleNonAlloc(Vector2 at, float radius, Collider2D[] buffer, int mask)
        {
            LastOverlapBuffer = buffer;
            return Copy(Overlap?.Invoke(at, radius), buffer);
        }
        public static int OverlapCircle(Vector2 at, float radius, ContactFilter2D filter, Collider2D[] buffer)
        {
            LastOverlapBuffer = buffer;
            int count = 0;
            foreach (var col in Overlap?.Invoke(at, radius) ?? Array.Empty<Collider2D>())
            {
                if (!col.isActiveAndEnabled || (col.isTrigger && !filter.useTriggers) ||
                    (col.ClosestPoint(at) - at).sqrMagnitude > radius * radius) continue;
                buffer[count++] = col;
                if (count == buffer.Length) break;
            }
            return count;
        }
        public static int OverlapBoxNonAlloc(Vector2 at, Vector2 size, float angle, Collider2D[] buffer, int mask)
        {
            LastOverlapBuffer = buffer;
            return Copy(OverlapBox != null ? OverlapBox(at, size, angle) : Overlap?.Invoke(at, size.y * .5f), buffer);
        }

        private static int Copy<T>(T[] results, T[] destination)
        {
            if (results == null) return 0;
            int count = Math.Min(results.Length, destination.Length);
            Array.Copy(results, destination, count);
            return count;
        }
    }

    public static class Time
    {
        public static float time, fixedTime, fixedDeltaTime, unscaledTime, deltaTime;
        public static float timeScale = 1f;
        public static float unscaledDeltaTime => deltaTime;
        public static double realtimeSinceStartupAsDouble => unscaledTime;
        public static int frameCount;
    }

    public static class Debug { public static void LogWarning(string text) => Console.WriteLine(text); }

    public enum KeyCode
    {
        None, Z, X, C, V, B, LeftShift, RightShift, Tab, F7, F9, Space, LeftControl,
        RightArrow, D, LeftArrow, A, UpArrow, W, DownArrow, S, H, J, Keypad7
    }

    public static class Input
    {
        internal static readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();
        internal static readonly HashSet<KeyCode> Down = new HashSet<KeyCode>();
        public static bool GetKey(KeyCode key) => Held.Contains(key);
        public static bool GetKeyDown(KeyCode key) => Down.Contains(key);
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { public int handle; }
    public static class SceneManager { public static Scene GetActiveScene() => default; }
}
