using System.Globalization;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Thaka.Graphics.Editor
{
    // Sets serialized properties by name, so the tool needs no compile dependency on a render pipeline package.
    // A property missing in this Unity or pipeline version is skipped with one warning.
    class PropertyEditor
    {
        readonly PresetContext context;

        public PropertyEditor(Object obj, PresetContext context)
        {
            SerializedObject = new SerializedObject(obj);
            this.context = context;
        }

        public SerializedObject SerializedObject { get; }

        public void Set(string path, int value) => SetText(path, value.ToString(CultureInfo.InvariantCulture));
        public void Set(string path, float value) => SetText(path, value.ToString("R", CultureInfo.InvariantCulture));
        public void Set(string path, bool value) => SetText(path, value ? "1" : "0");
        public void Set(string path, Object value) => SetText(path, SerializedValue.ObjectToString(value));

        public bool Has(string path) => SerializedObject.FindProperty(path) != null;

        public float GetFloat(string path, float fallback)
        {
            var property = SerializedObject.FindProperty(path);
            return property != null && property.propertyType == SerializedPropertyType.Float ? property.floatValue : fallback;
        }

        void SetText(string path, string value)
        {
            var property = SerializedObject.FindProperty(path);
            if (property == null || !SerializedValue.IsSupported(property))
            {
                context.WarnMissing(SerializedObject.targetObject, path);
                return;
            }
            if (SerializedValue.Read(property) != value)
                SerializedValue.Write(property, value);
        }

        public void Apply()
        {
            if (SerializedObject.hasModifiedProperties)
                SerializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
