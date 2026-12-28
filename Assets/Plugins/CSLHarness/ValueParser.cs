#if CSL_PRESENT
using System;
using System.Globalization;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Reads values that Tools/PanelReader wrote as text: numbers with commas between them for the types of Unity.</summary>
    public static class ValueParser
    {
        public static bool CanParse(Type type)
        {
            return type == typeof(string) || type.IsEnum || type.IsPrimitive || IsUnityType(type);
        }

        public static object Parse(Type type, string text)
        {
            if (type == typeof(string)) return text;
            if (type.IsEnum) return Enum.Parse(type, text);
            if (type.IsPrimitive) return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            if (type == typeof(Vector2)) return Vector2(text);
            if (type == typeof(Vector3)) return Vector3(text);
            if (type == typeof(Vector4)) return Vector4(text);
            if (type == typeof(Quaternion)) return Quaternion(text);
            if (type == typeof(Color)) return (Color)Vector4(text);
            if (type == typeof(Color32)) return Color32(text);
            if (type == typeof(Rect)) return Rect(text);
            if (type == typeof(RectOffset)) return RectOffset(text);
            if (type == typeof(LayerMask)) return (LayerMask)(int)Numbers(text)[0];
            throw new NotSupportedException(type.Name);
        }

        public static Vector2 Vector2(string text)
        {
            float[] n = Numbers(text);
            return new Vector2(n[0], n[1]);
        }

        public static Vector3 Vector3(string text)
        {
            float[] n = Numbers(text);
            return new Vector3(n[0], n[1], n[2]);
        }

        public static Vector4 Vector4(string text)
        {
            float[] n = Numbers(text);
            return new Vector4(n[0], n[1], n[2], n[3]);
        }

        public static Quaternion Quaternion(string text)
        {
            float[] n = Numbers(text);
            return new Quaternion(n[0], n[1], n[2], n[3]);
        }

        public static Rect Rect(string text)
        {
            float[] n = Numbers(text);
            return new Rect(n[0], n[1], n[2], n[3]);
        }

        public static RectOffset RectOffset(string text)
        {
            float[] n = Numbers(text);
            return new RectOffset((int)n[0], (int)n[1], (int)n[2], (int)n[3]);
        }

        private static Color32 Color32(string text)
        {
            float[] n = Numbers(text);
            return new Color32((byte)n[0], (byte)n[1], (byte)n[2], (byte)n[3]);
        }

        private static bool IsUnityType(Type type)
        {
            return type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4) || type == typeof(Quaternion)
                || type == typeof(Color) || type == typeof(Color32) || type == typeof(Rect) || type == typeof(RectOffset)
                || type == typeof(LayerMask);
        }

        private static float[] Numbers(string text)
        {
            return Array.ConvertAll(text.Split(','), delegate (string number) { return float.Parse(number, CultureInfo.InvariantCulture); });
        }
    }
}
#endif
