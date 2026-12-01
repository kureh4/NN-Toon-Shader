// GUI methods derived from lilToon 2.4.1, Copyright (c) lilxyzw. MIT; see LICENSES/lilToon-MIT.txt.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace NekoNeko.NNToon { internal static class LilInspectorGUI {
        public static GUIStyle boxOuter         = InitializeBox(4, 4, 2);
        public static GUIStyle boxInnerHalf     = InitializeBox(4, 2, 2);
        public static GUIStyle boxInner         = InitializeBox(4, 2, 2);
        public static GUIStyle customBox        = InitializeBox(6, 4, 4);
        public static GUIStyle customToggleFont = new GUIStyle();
        public static GUIStyle wrapLabel        = new GUIStyle();
        public static GUIStyle boldLabel        = new GUIStyle();
        public static GUIStyle foldout          = new GUIStyle();
        public static GUIStyle middleButton     = new GUIStyle(){alignment = TextAnchor.MiddleCenter};

        public static GUIStyle InitializeBox(int border, int margin, int padding)
        {
            return new GUIStyle
                {
                    border = new RectOffset(border, border, border, border),
                    margin = new RectOffset(margin, margin, margin, margin),
                    padding = new RectOffset(padding, padding, padding, padding),
                    overflow = new RectOffset(0, 0, 0, 0)
                };
        }

        public static bool Foldout(string title, bool display)
        {
            return Foldout(title, "", display);
        }

        public static bool Foldout(string title, string help, bool display)
        {
            var rect = GUILayoutUtility.GetRect(16f, 20f, foldout);
            // Do not extend the header outside its GUILayout allocation.
            rect = EditorGUI.IndentedRect(rect);
            GUI.Box(rect, new GUIContent(title, help), foldout);

            var e = Event.current;

            var toggleRect = new Rect(rect.x + 4f, rect.y + 2f, 13f, 13f);
            if(e.type == EventType.Repaint) {
                EditorStyles.foldout.Draw(toggleRect, false, false, display, false);
            }

            if(e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition)) {
                display = !display;
                e.Use();
            }

            return display;
        }

        // Unlike EditorGUILayout.Foldout, this reserves the entire arrow and label
        // inside the current box. Unity's default inspector foldout can hang left.
        public static bool ContainedFoldout(string title, bool display)
        {
            Rect row = EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight));
            const float inset = 5f;
            row.xMin = Mathf.Min(row.xMax, row.xMin + inset);
            row.xMax = Mathf.Max(row.xMin, row.xMax - 2f);
            if(row.width < 16f) return display;
            Rect arrow = new Rect(row.x, row.y + (row.height - 13f) * 0.5f, 13f, 13f);
            Rect label = new Rect(row.x + 16f, row.y, Mathf.Max(0f, row.width - 16f), row.height);
            if(Event.current.type == EventType.Repaint)
                EditorStyles.foldout.Draw(arrow, false, false, display, false);
            GUI.Label(label, title, EditorStyles.label);
            if(Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
            {
                display = !display;
                GUI.changed = true;
                Event.current.Use();
            }
            return display;
        }

        public static void DrawLine()
        {
            EditorGUI.DrawRect(EditorGUI.IndentedRect(EditorGUILayout.GetControlRect(false, 1)), new Color(0.5f,0.5f,0.5f,0.35f));
        }

        public static void InitializeGUIStyles()
        {
            wrapLabel = new GUIStyle(GUI.skin.label){wordWrap = true};
            boldLabel = new GUIStyle(GUI.skin.label){fontStyle = FontStyle.Bold};
            foldout = new GUIStyle("ShurikenModuleTitle")
            {
                font = EditorStyles.label.font,
                fontSize = EditorStyles.label.fontSize,
                fontStyle = EditorStyles.label.fontStyle,
                border = new RectOffset(15, 7, 4, 4),
                contentOffset = new Vector2(20f, -2f),
                fixedHeight = 22
            };
            if(EditorGUIUtility.isProSkin)
            {
                boxOuter.normal.background      = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_outer_dark.png");
                boxInnerHalf.normal.background  = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_inner_half_dark.png");
                boxInner.normal.background      = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_inner_dark.png");
                customBox.normal.background     = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_custom_box_dark.png");
                customToggleFont = EditorStyles.label;
            }
            else
            {
                boxOuter.normal.background      = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_outer_light.png");
                boxInnerHalf.normal.background  = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_inner_half_light.png");
                boxInner.normal.background      = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_box_inner_light.png");
                customBox.normal.background     = AssetDatabase.LoadAssetAtPath<Texture2D>(Alpha.Root + "/Editor/LilUI/gui_custom_box_light.png");
                customToggleFont = new GUIStyle();
                customToggleFont.normal.textColor = Color.white;
                customToggleFont.contentOffset = new Vector2(2f,0f);
            }
        }

        public static Rect TexturePropertySingleLine(MaterialEditor materialEditor, GUIContent content, MaterialProperty tex)
        {
            if(Event.current.alt) content = new GUIContent(tex.name);
            return materialEditor.TexturePropertySingleLine(content, tex);
        }

        public static Rect TexturePropertySingleLine(MaterialEditor materialEditor, GUIContent content, MaterialProperty tex, MaterialProperty prop)
        {
            if(Event.current.alt)
            {
                if(prop == null) content = new GUIContent(tex.name);
                else             content = new GUIContent(tex.name + ", " + prop.name);
            }
            return materialEditor.TexturePropertySingleLine(content, tex, prop);
        }


}}
#endif
