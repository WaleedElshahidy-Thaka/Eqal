using System.Collections.Generic;
using TMPro;
using UnityEngine;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // Goes next to each RtlMirror. TextMeshPro draws the Arabic glyphs (from the fallback font) on sub-mesh children
    // that must share their label's pivot. RtlMirror flips every child rect: TMP has already moved the sub-mesh with
    // its label by then, so the flip puts it back on the old pivot and the Arabic draws a label-width away. This puts
    // them back after every mirror. Not needed once the kit skips sub-mesh objects.
    [DefaultExecutionOrder(RtlMirror.ExecutionOrder + 1)]
    [RequireComponent(typeof(RtlMirror))]
    public class MirroredSubMeshes : MonoBehaviour
    {
        readonly List<TMP_SubMeshUI> subMeshes = new();
        int checkedCount = -1;

        void OnEnable()
        {
            GameLanguage.Changed += Fix;
            Fix();
        }

        void OnDisable() => GameLanguage.Changed -= Fix;

        // RtlMirror mirrors new children in its LateUpdate, and TMP adds a sub-mesh the first time a label needs one.
        void LateUpdate()
        {
            if (transform.hierarchyCount != checkedCount) Fix();
        }

        void Fix()
        {
            checkedCount = transform.hierarchyCount;
            GetComponentsInChildren(true, subMeshes);
            foreach (var subMesh in subMeshes)
                if (subMesh.transform.parent is RectTransform label) subMesh.rectTransform.pivot = label.pivot;
        }
    }
}
