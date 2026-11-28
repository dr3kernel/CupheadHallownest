using UnityEngine;
using System.Collections.Generic;

public sealed class GameCameras
{
    public static GameCameras instance;
    public GameObject hudCanvas;
    public PlayMakerFSM soulOrbFSM;
}

namespace UnityEngine
{
    public static class Application { public static string dataPath => "fixture-no-game"; }
    public static class Screen
    {
        public static int width { get; internal set; } = 1280;
        public static int height { get; internal set; } = 720;
    }
    public enum TextureFormat { RGBA32 }
    public enum FilterMode { Bilinear }
    public enum FontStyle { Bold }
    public enum TextAnchor { MiddleCenter, MiddleLeft }
    public enum EventType { Repaint }
    public sealed class Event
    {
        public static readonly Event current = new Event();
        public EventType type => EventType.Repaint;
    }
    public sealed class Texture2D
    {
        public static readonly Texture2D whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        public readonly int width, height;
        public FilterMode filterMode;
        public bool Destroyed;
        public Texture2D(int width, int height, TextureFormat format, bool mipmaps)
        {
            this.width = width;
            this.height = height;
        }
    }
    public static class ImageConversion
    {
        internal static Texture2D LastDecoded;
        public static bool LoadImage(Texture2D texture, byte[] bytes, bool markNonReadable = false)
        {
            LastDecoded = texture;
            return bytes.Length > 0 && bytes[0] != 0;
        }
    }
    public struct Rect
    {
        public readonly float x, y, width, height;
        public Rect(float x, float y, float width, float height)
        {
            this.x = x; this.y = y; this.width = width; this.height = height;
        }
    }
    public struct Matrix4x4
    {
        internal Vector3 Scale;
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s) => new Matrix4x4 { Scale = s };
    }
    public sealed class GUIStyle
    {
        public GUIStyle() { }
        public GUIStyle(GUIStyle original) { }
        public int fontSize;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public readonly LabelStyle normal = new LabelStyle();
        public sealed class LabelStyle { public Color textColor; }
    }
    public static class GUIUtility { public static void ScaleAroundPivot(Vector2 scale, Vector2 pivot) { } }
    public static class GUI
    {
        internal static int DrawCalls;
        internal static string LastLabel;
        internal static readonly List<string> Labels = new List<string>();
        internal static readonly List<(string Text, Rect Bounds, Vector3 Scale)> LabelLayouts =
            new List<(string Text, Rect Bounds, Vector3 Scale)>();
        internal static readonly List<Rect> TextureRects = new List<Rect>();
        internal static readonly List<(Rect Draw, Rect UV)> CroppedTextures = new List<(Rect, Rect)>();
        internal static System.Action BeforeLabel { get; set; }
        public static Color color;
        public static Matrix4x4 matrix;
        public static readonly Skin skin = new Skin();
        public sealed class Skin { public readonly GUIStyle label = new GUIStyle(); }
        public static void DrawTexture(Rect rect, Texture2D texture) { DrawCalls++; TextureRects.Add(rect); }
        public static void DrawTextureWithTexCoords(Rect rect, Texture2D texture, Rect uv) { DrawCalls++; CroppedTextures.Add((rect, uv)); }
        public static void Label(Rect rect, string label, GUIStyle style)
        {
            BeforeLabel?.Invoke();
            LastLabel = label;
            Labels.Add(label);
            LabelLayouts.Add((label, rect, matrix.Scale));
        }
    }
}
