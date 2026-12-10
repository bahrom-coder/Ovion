using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion.Editor
{
    /// <summary>
    /// Makes the code-built UI editable: in Play mode (under OVION_Bootstrap ▸ UI) and in Edit mode (under
    /// ◆ Design Preview ▸ UI), every change you make to a UI object (move / resize in the Scene view, Rect Transform, colour, font size, or switching
    /// it off) is written to Resources/OVION/Design/UIDesign.asset, which the game re-applies on every start.
    /// </summary>
    [InitializeOnLoad]
    public static class UIDesignRecorder
    {
        public static bool Enabled
        {
            get => EditorPrefs.GetBool("Ovion.UIDesignRecorder", true);
            set => EditorPrefs.SetBool("Ovion.UIDesignRecorder", value);
        }

        private enum Part { Rect, Color, Text, Active }

        private struct Pending
        {
            public RectTransform target;
            public UIDesignApplier applier;
            public Part part;
        }

        private static readonly List<Pending> Queue = new List<Pending>();

        static UIDesignRecorder()
        {
            Undo.postprocessModifications += OnModifications;
        }

        private static UndoPropertyModification[] OnModifications(UndoPropertyModification[] mods)
        {
            // Works in Play mode and on the Edit-mode Design Preview: both have a UIDesignApplier on the UI root.
            if (!Enabled) return mods;
            foreach (var m in mods)
            {
                var obj = m.currentValue != null ? m.currentValue.target : null;
                if (obj == null) continue;
                string prop = m.currentValue.propertyPath ?? string.Empty;
                Transform t = obj is Component c ? c.transform : obj is GameObject go ? go.transform : null;
                if (!(t is RectTransform rt)) continue;
                // Only what the designer is editing: the selected object. UI code also changes rects and
                // colours while it builds (sliders, layout), and those must not be recorded.
                if (DesignPreview.Building || !Selection.Contains(t.gameObject)) continue;
                var applier = t.GetComponentInParent<UIDesignApplier>(true);
                if (applier == null || applier.transform == t) continue;

                Part part;
                if (obj is GameObject) { if (prop != "m_IsActive") continue; part = Part.Active; }
                else if (obj is RectTransform) part = Part.Rect;
                else if (obj is Graphic && prop.StartsWith("m_Color")) part = Part.Color;
                else if (obj is Text && prop.StartsWith("m_FontData")) part = Part.Text;
                else continue;
                Queue.Add(new Pending { target = rt, applier = applier, part = part });
            }
            if (Queue.Count > 0)
            {
                // The new values are applied after this callback, so read them on the next editor tick.
                EditorApplication.delayCall -= Flush;
                EditorApplication.delayCall += Flush;
            }
            return mods;
        }

        private static void Flush()
        {
            if (Queue.Count == 0) return;
            var design = EnsureAsset();
            var saved = new HashSet<string>();
            foreach (var p in Queue)
            {
                if (p.target == null || p.applier == null) continue;
                string path = UIDesign.PathOf(p.target, p.applier.transform);
                if (string.IsNullOrEmpty(path)) continue;
                var e = design.GetOrAdd(path, p.target);
                switch (p.part)
                {
                    case Part.Rect: UIDesign.CaptureRect(e, p.target); break;
                    case Part.Color: UIDesign.CaptureColor(e, p.target.GetComponent<Graphic>()); break;
                    case Part.Text: UIDesign.CaptureText(e, p.target.GetComponent<Text>()); break;
                    case Part.Active: e.hidden = !p.target.gameObject.activeSelf; break;
                }
                if (p.applier.Design != design) p.applier.Initialize(design);
                p.applier.MarkApplied(e, p.target);
                saved.Add(path);
            }
            Queue.Clear();
            if (saved.Count == 0) return;
            EditorUtility.SetDirty(design);
            AssetDatabase.SaveAssetIfDirty(design);
            Debug.Log("[OVION] UI design saved (kept after Play): " + string.Join(", ", saved));
        }

        private static UIDesign EnsureAsset()
        {
            string path = DesignTools.AssetPath(DesignAssets.UIDesignPath, ".asset");
            var design = AssetDatabase.LoadAssetAtPath<UIDesign>(path);
            if (design != null) return design;
            DesignTools.EnsureFolder(DesignTools.ResourcesDir);
            design = ScriptableObject.CreateInstance<UIDesign>();
            AssetDatabase.CreateAsset(design, path);
            DesignAssets.Reload();
            return design;
        }
    }
}
