using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace ZeroOne.LocalizationKit.Tests
{
    public class RtlMirroringTests
    {
        private const float Tolerance = 0.01f;
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (GameObject go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();
        }

        // ---------- RectTransform ----------

        // Parent spans x = -500 .. 500, so a mirrored rect's edges are the negated, swapped original edges.
        [TestCase(0f, 0f, 0f, 40f, 120f, TestName = "Point anchor on the left, pivot left")]
        [TestCase(1f, 1f, 1f, -25f, 80f, TestName = "Point anchor on the right, pivot right")]
        [TestCase(0.5f, 0.5f, 0.5f, 130f, 200f, TestName = "Centre anchor, off-centre")]
        [TestCase(0.2f, 0.7f, 0.3f, 15f, -60f, TestName = "Partial stretch, uneven offsets")]
        public void Rect_IsMirroredAroundParentCentre(float anchorMinX, float anchorMaxX, float pivotX, float posX, float sizeX)
        {
            RectTransform rect = Child(Parent(), anchorMinX, anchorMaxX, pivotX, posX, sizeX);
            (float left, float right) = Edges(rect);

            RtlMirroring.Mirror(rect);

            (float mirroredLeft, float mirroredRight) = Edges(rect);
            Assert.That(mirroredLeft, Is.EqualTo(-right).Within(Tolerance));
            Assert.That(mirroredRight, Is.EqualTo(-left).Within(Tolerance));
        }

        [Test]
        public void Rect_StretchedWithUnevenOffsets_SwapsOffsets()
        {
            RectTransform rect = Child(Parent(), 0f, 1f, 0.5f, 0f, 0f);
            rect.offsetMin = new Vector2(20f, 0f);    // 20 from the left
            rect.offsetMax = new Vector2(-70f, 0f);   // 70 from the right

            RtlMirroring.Mirror(rect);

            Assert.That(rect.offsetMin.x, Is.EqualTo(70f).Within(Tolerance));
            Assert.That(rect.offsetMax.x, Is.EqualTo(-20f).Within(Tolerance));
        }

        [Test]
        public void Rect_MirroredTwice_IsUnchanged()
        {
            RectTransform rect = Child(Parent(), 0.1f, 0.4f, 0.25f, 33f, 50f);
            rect.localRotation = Quaternion.Euler(0f, 0f, 15f);
            Vector2 min = rect.anchorMin, max = rect.anchorMax, pivot = rect.pivot, pos = rect.anchoredPosition;

            RtlMirroring.Mirror(rect);
            RtlMirroring.Mirror(rect);

            AssertClose(rect.anchorMin, min);
            AssertClose(rect.anchorMax, max);
            AssertClose(rect.pivot, pivot);
            AssertClose(rect.anchoredPosition, pos);
            Assert.That(rect.localEulerAngles.z, Is.EqualTo(15f).Within(Tolerance));
        }

        [Test]
        public void Rect_Tilted_TiltsTheOtherWay()
        {
            RectTransform rect = Child(Parent(), 0.5f, 0.5f, 0.5f, 0f, 100f);
            rect.localRotation = Quaternion.Euler(0f, 0f, 20f);

            RtlMirroring.Mirror(rect);

            Assert.That(Mathf.DeltaAngle(rect.localEulerAngles.z, -20f), Is.EqualTo(0f).Within(Tolerance));
        }

        // ---------- Layout groups ----------

        [Test]
        public void HorizontalGroup_ReversesOrder_SwapsAlignmentAndPadding_AndBack()
        {
            var group = Parent().gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childAlignment = TextAnchor.MiddleLeft;
            group.padding = new RectOffset(10, 30, 5, 6);

            RtlMirroring.Mirror(group);

            Assert.That(group.reverseArrangement, Is.True);
            Assert.That(group.childAlignment, Is.EqualTo(TextAnchor.MiddleRight));
            Assert.That(group.padding.left, Is.EqualTo(30));
            Assert.That(group.padding.right, Is.EqualTo(10));
            Assert.That(group.padding.top, Is.EqualTo(5));

            RtlMirroring.Mirror(group);

            Assert.That(group.reverseArrangement, Is.False);
            Assert.That(group.childAlignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(group.padding.left, Is.EqualTo(10));
        }

        [Test]
        public void VerticalGroup_KeepsOrder_SwapsAlignment()
        {
            var group = Parent().gameObject.AddComponent<VerticalLayoutGroup>();
            group.childAlignment = TextAnchor.UpperLeft;

            RtlMirroring.Mirror(group);

            Assert.That(group.childAlignment, Is.EqualTo(TextAnchor.UpperRight));
        }

        [Test]
        public void Grid_StartsFromTheRight()
        {
            var grid = Parent().gameObject.AddComponent<GridLayoutGroup>();
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;

            RtlMirroring.Mirror(grid);

            Assert.That(grid.startCorner, Is.EqualTo(GridLayoutGroup.Corner.UpperRight));
        }

        [Test]
        public void TmpLabel_SwapsAlignmentAndSideMargins()
        {
            var label = Parent().gameObject.AddComponent<TextMeshProUGUI>();
            label.horizontalAlignment = HorizontalAlignmentOptions.Left;
            label.margin = new Vector4(35f, 1f, 0f, 2f);   // room for a checkbox beside the label

            RtlMirroring.Mirror(label);

            Assert.That(label.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Right));
            Assert.That(label.margin, Is.EqualTo(new Vector4(0f, 1f, 35f, 2f)));

            RtlMirroring.Mirror(label);

            Assert.That(label.margin, Is.EqualTo(new Vector4(35f, 1f, 0f, 2f)));
        }

        // ---------- Value mappings ----------

        [TestCase(TextAnchor.UpperLeft, TextAnchor.UpperRight)]
        [TestCase(TextAnchor.MiddleRight, TextAnchor.MiddleLeft)]
        [TestCase(TextAnchor.LowerLeft, TextAnchor.LowerRight)]
        [TestCase(TextAnchor.UpperCenter, TextAnchor.UpperCenter)]
        [TestCase(TextAnchor.MiddleCenter, TextAnchor.MiddleCenter)]
        public void TextAnchor_SwapsSides(TextAnchor input, TextAnchor expected) =>
            Assert.That(RtlMirroring.Mirror(input), Is.EqualTo(expected));

        [TestCase(HorizontalAlignmentOptions.Left, HorizontalAlignmentOptions.Right)]
        [TestCase(HorizontalAlignmentOptions.Right, HorizontalAlignmentOptions.Left)]
        [TestCase(HorizontalAlignmentOptions.Center, HorizontalAlignmentOptions.Center)]
        [TestCase(HorizontalAlignmentOptions.Justified, HorizontalAlignmentOptions.Justified)]
        public void TmpAlignment_SwapsLeftAndRightOnly(HorizontalAlignmentOptions input, HorizontalAlignmentOptions expected) =>
            Assert.That(RtlMirroring.Mirror(input), Is.EqualTo(expected));

        [TestCase(GridLayoutGroup.Corner.UpperLeft, GridLayoutGroup.Corner.UpperRight)]
        [TestCase(GridLayoutGroup.Corner.UpperRight, GridLayoutGroup.Corner.UpperLeft)]
        [TestCase(GridLayoutGroup.Corner.LowerLeft, GridLayoutGroup.Corner.LowerRight)]
        [TestCase(GridLayoutGroup.Corner.LowerRight, GridLayoutGroup.Corner.LowerLeft)]
        public void GridCorner_SwapsSides(GridLayoutGroup.Corner input, GridLayoutGroup.Corner expected) =>
            Assert.That(RtlMirroring.Mirror(input), Is.EqualTo(expected));

        [TestCase(Image.FillMethod.Horizontal, 0, 1)]
        [TestCase(Image.FillMethod.Radial90, 0, 3)]   // bottom-left -> bottom-right
        [TestCase(Image.FillMethod.Radial90, 1, 2)]   // top-left -> top-right
        [TestCase(Image.FillMethod.Radial180, 1, 3)]  // left -> right
        [TestCase(Image.FillMethod.Radial180, 0, 0)]  // bottom stays
        [TestCase(Image.FillMethod.Radial360, 2, 2)]  // top stays
        public void FillOrigin_SwapsSides(Image.FillMethod method, int origin, int expected) =>
            Assert.That(RtlMirroring.MirrorFillOrigin(method, origin), Is.EqualTo(expected));

        [Test]
        public void FillOrigin_MirroredTwice_IsUnchanged()
        {
            var methods = new[] { Image.FillMethod.Horizontal, Image.FillMethod.Radial90, Image.FillMethod.Radial180, Image.FillMethod.Radial360 };
            foreach (Image.FillMethod method in methods)
            for (int origin = 0; origin < (method == Image.FillMethod.Horizontal ? 2 : 4); origin++)
                Assert.That(RtlMirroring.MirrorFillOrigin(method, RtlMirroring.MirrorFillOrigin(method, origin)), Is.EqualTo(origin), $"{method} {origin}");
        }

        // ---------- RtlMirror component ----------

        [Test]
        public void Mirror_MovesChildren_NotItself_AndRestores()
        {
            RectTransform root = Parent();
            RectTransform child = Child(root, 0f, 0f, 0f, 40f, 100f);
            var mirror = root.gameObject.AddComponent<RtlMirror>();
            Vector2 rootPivot = root.pivot;

            mirror.Apply(true);

            Assert.That(child.anchorMin.x, Is.EqualTo(1f));
            Assert.That(child.anchoredPosition.x, Is.EqualTo(-40f));
            AssertClose(root.pivot, rootPivot);

            mirror.Apply(false);

            Assert.That(child.anchorMin.x, Is.EqualTo(0f));
            Assert.That(child.anchoredPosition.x, Is.EqualTo(40f));
        }

        [Test]
        public void Mirror_AppliedTwice_MirrorsOnce()
        {
            RectTransform root = Parent();
            RectTransform child = Child(root, 0f, 0f, 0f, 40f, 100f);
            var mirror = root.gameObject.AddComponent<RtlMirror>();

            mirror.Apply(true);
            mirror.Apply(true);

            Assert.That(child.anchoredPosition.x, Is.EqualTo(-40f));
        }

        [Test]
        public void ExcludeChildren_MovesTheElement_NotItsContents()
        {
            RectTransform root = Parent();
            RectTransform pill = Child(root, 0f, 0f, 0f, 40f, 100f);
            RectTransform coin = Child(pill, 0f, 0f, 0f, 5f, 20f);
            pill.gameObject.AddComponent<KeepLeftToRight>().Mode = KeepLeftToRight.Keep.Children;
            var mirror = root.gameObject.AddComponent<RtlMirror>();

            mirror.Apply(true);

            Assert.That(pill.anchoredPosition.x, Is.EqualTo(-40f));
            Assert.That(coin.anchoredPosition.x, Is.EqualTo(5f));
        }

        [Test]
        public void ExcludeEverything_StaysPut()
        {
            RectTransform root = Parent();
            RectTransform toolbar = Child(root, 0f, 0f, 0f, 40f, 100f);
            toolbar.gameObject.AddComponent<KeepLeftToRight>().Mode = KeepLeftToRight.Keep.Everything;
            var mirror = root.gameObject.AddComponent<RtlMirror>();

            mirror.Apply(true);

            Assert.That(toolbar.anchoredPosition.x, Is.EqualTo(40f));
        }

        [Test]
        public void LayoutGroupChildren_AreLeftToTheGroup()
        {
            RectTransform root = Parent();
            RectTransform row = Child(root, 0f, 1f, 0.5f, 0f, 0f);
            var group = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            RectTransform card = Child(row, 0f, 0f, 0f, 40f, 100f);
            var mirror = root.gameObject.AddComponent<RtlMirror>();

            mirror.Apply(true);

            Assert.That(group.reverseArrangement, Is.True);
            Assert.That(card.anchoredPosition.x, Is.EqualTo(40f));   // the group places it
        }

        [Test]
        public void FlipInRtl_FlipsTheImage_NotTheObjectOrItsText()
        {
            RectTransform root = Parent();
            RectTransform badge = Child(root, 0.5f, 0.5f, 0.5f, 0f, 30f);
            badge.gameObject.AddComponent<Image>();
            var flip = badge.gameObject.AddComponent<FlipInRtl>();
            RectTransform name = Child(badge, 0.5f, 0.5f, 0.5f, 0f, 20f);
            var mirror = root.gameObject.AddComponent<RtlMirror>();

            mirror.Apply(true);

            Assert.That(flip.Flipped, Is.True);
            Assert.That(badge.localScale.x, Is.EqualTo(1f));
            Assert.That(name.localScale.x, Is.EqualTo(1f));

            mirror.Apply(false);

            Assert.That(flip.Flipped, Is.False);
        }

        [Test]
        public void FlipInRtl_MirrorsTheMeshInsideItsRect()
        {
            RectTransform rect = Child(Parent(), 0.5f, 0.5f, 0.5f, 0f, 100f);   // x from -50 to 50
            var image = rect.gameObject.AddComponent<Image>();
            var flip = rect.gameObject.AddComponent<FlipInRtl>();
            flip.Toggle();

            var vh = new VertexHelper();
            vh.AddVert(new Vector3(-50f, 0f), Color.white, Vector2.zero);
            vh.AddVert(new Vector3(-10f, 0f), Color.white, Vector2.zero);
            flip.ModifyMesh(vh);

            UIVertex vertex = default;
            vh.PopulateUIVertex(ref vertex, 0);
            Assert.That(vertex.position.x, Is.EqualTo(50f).Within(Tolerance));
            vh.PopulateUIVertex(ref vertex, 1);
            Assert.That(vertex.position.x, Is.EqualTo(10f).Within(Tolerance));
            Assert.That(image, Is.Not.Null);
        }

        [Test]
        public void CopyOfMirroredObject_IsNotMirroredAgain_AndRestoresWithTheRest()
        {
            RectTransform root = Parent();
            RectTransform template = Child(root, 0f, 0f, 0f, 40f, 100f);
            var mirror = root.gameObject.AddComponent<RtlMirror>();
            mirror.Apply(true);

            // Options cloned from a template after the screen was mirrored.
            RectTransform copy = Object.Instantiate(template.gameObject, root).GetComponent<RectTransform>();
            mirror.Apply(true);

            Assert.That(copy.anchoredPosition.x, Is.EqualTo(-40f));

            mirror.Apply(false);

            Assert.That(copy.anchoredPosition.x, Is.EqualTo(40f));
            Assert.That(template.anchoredPosition.x, Is.EqualTo(40f));
        }

        // ---------- helpers ----------

        private RectTransform Parent()
        {
            var go = new GameObject("Parent", typeof(RectTransform));
            _created.Add(go);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(1000f, 500f);
            return rect;
        }

        private RectTransform Child(RectTransform parent, float anchorMinX, float anchorMaxX, float pivotX, float posX, float sizeX)
        {
            var go = new GameObject("Child", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(anchorMinX, 0.5f);
            rect.anchorMax = new Vector2(anchorMaxX, 0.5f);
            rect.pivot = new Vector2(pivotX, 0.5f);
            rect.anchoredPosition = new Vector2(posX, 0f);
            rect.sizeDelta = new Vector2(sizeX, 50f);
            return rect;
        }

        private static (float left, float right) Edges(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0].x, corners[2].x);
        }

        private static void AssertClose(Vector2 actual, Vector2 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance));
        }
    }
}
