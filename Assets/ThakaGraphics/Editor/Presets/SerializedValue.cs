using System.Globalization;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Thaka.Graphics.Editor
{
    // Serialized property values as text, so they can be compared and saved in the record.
    static class SerializedValue
    {
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        const string SettingsPrefix = "settings:";

        public static bool IsSupported(SerializedProperty p) => Read(p) != null;

        public static string Read(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.ArraySize:
                    return p.longValue.ToString(Invariant);
                case SerializedPropertyType.Boolean:
                    return p.boolValue ? "1" : "0";
                case SerializedPropertyType.Float:
                    return p.floatValue.ToString("R", Invariant);
                case SerializedPropertyType.String:
                    return p.stringValue;
                case SerializedPropertyType.ObjectReference:
                    return ObjectToString(p.objectReferenceValue);
                case SerializedPropertyType.Color:
                    var c = p.colorValue;
                    return Join(c.r, c.g, c.b, c.a);
                case SerializedPropertyType.Vector2:
                    return Join(p.vector2Value.x, p.vector2Value.y);
                case SerializedPropertyType.Vector3:
                    return Join(p.vector3Value.x, p.vector3Value.y, p.vector3Value.z);
                case SerializedPropertyType.Vector4:
                    var v = p.vector4Value;
                    return Join(v.x, v.y, v.z, v.w);
                default:
                    return null;
            }
        }

        public static void Write(SerializedProperty p, string text)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Enum:
                    p.longValue = long.Parse(text, Invariant);
                    break;
                case SerializedPropertyType.ArraySize:
                    p.intValue = int.Parse(text, Invariant);
                    break;
                case SerializedPropertyType.Boolean:
                    p.boolValue = text == "1";
                    break;
                case SerializedPropertyType.Float:
                    p.floatValue = float.Parse(text, Invariant);
                    break;
                case SerializedPropertyType.String:
                    p.stringValue = text;
                    break;
                case SerializedPropertyType.ObjectReference:
                    p.objectReferenceValue = StringToObject(text);
                    break;
                case SerializedPropertyType.Color:
                    var c = Split(text);
                    p.colorValue = new Color(c[0], c[1], c[2], c[3]);
                    break;
                case SerializedPropertyType.Vector2:
                    var v2 = Split(text);
                    p.vector2Value = new Vector2(v2[0], v2[1]);
                    break;
                case SerializedPropertyType.Vector3:
                    var v3 = Split(text);
                    p.vector3Value = new Vector3(v3[0], v3[1], v3[2]);
                    break;
                case SerializedPropertyType.Vector4:
                    var v4 = Split(text);
                    p.vector4Value = new Vector4(v4[0], v4[1], v4[2], v4[3]);
                    break;
            }
        }

        // Project settings files have no GlobalObjectId, so they're identified by path.
        public static string ObjectToString(Object obj)
        {
            if (obj == null)
                return "";
            string path = AssetDatabase.GetAssetPath(obj);
            if (path.StartsWith("ProjectSettings/"))
                return SettingsPrefix + path;
            return GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString();
        }

        public static Object StringToObject(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            if (text.StartsWith(SettingsPrefix))
                return LoadSettings(text.Substring(SettingsPrefix.Length));
            return GlobalObjectId.TryParse(text, out var id) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) : null;
        }

        public static Object LoadSettings(string path)
        {
            var objects = AssetDatabase.LoadAllAssetsAtPath(path);
            return objects.Length > 0 ? objects[0] : null;
        }

        static string Join(params float[] values)
        {
            var parts = new string[values.Length];
            for (int i = 0; i < values.Length; i++)
                parts[i] = values[i].ToString("R", Invariant);
            return string.Join(",", parts);
        }

        static float[] Split(string text)
        {
            var parts = text.Split(',');
            var values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                values[i] = float.Parse(parts[i], Invariant);
            return values;
        }
    }
}
