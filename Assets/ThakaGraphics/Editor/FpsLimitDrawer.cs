using UnityEditor;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // Draws an [FpsLimit] int as a choice of Unlimited or a frame rate. The value stays an int (0 or the rate), so the
    // asset and the API are unchanged; only the Inspector speaks in words.
    [CustomPropertyDrawer(typeof(FpsLimitAttribute))]
    class FpsLimitDrawer : PropertyDrawer
    {
        static readonly GUIContent[] Kinds = { new("Unlimited"), new("Frame rate") };
        const int UnlimitedKind = 0, RateKind = 1;
        const int RateWhenChosen = 60;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Integer)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);
            Rect field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            int kind = property.intValue > 0 ? RateKind : UnlimitedKind;
            float popupWidth = kind == RateKind ? Mathf.Min(110f, field.width * 0.5f) : field.width;

            EditorGUI.BeginChangeCheck();
            int newKind = EditorGUI.Popup(new Rect(field.x, field.y, popupWidth, field.height), kind, Kinds);
            if (EditorGUI.EndChangeCheck() && newKind != kind)
                property.intValue = newKind == RateKind ? RateWhenChosen : FrameRateLimit.Unlimited;

            if (kind == RateKind && newKind == RateKind)
            {
                var rateRect = new Rect(field.x + popupWidth + 4f, field.y, field.width - popupWidth - 4f, field.height);
                EditorGUI.BeginChangeCheck();
                int rate = EditorGUI.IntField(rateRect, property.intValue);
                if (EditorGUI.EndChangeCheck())
                    property.intValue = Mathf.Clamp(rate, 1, 1000);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }
}
