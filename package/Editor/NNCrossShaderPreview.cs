#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    // Deliberately separate from the existing NN migration tool.
    // Only base color/texture/UV on opaque materials; never modifies renderer or source.
    internal sealed class NNCrossShaderPreview : EditorWindow
    {
        private const string Root = "Assets/NN_CrossShaderPreview";
        private const string Lil = "lilToon";
        private const string Poi = ".poiyomi/Poiyomi Toon";
        private const string NN = "NN/NNToon Shader";
        private static readonly string[] Names = { "lilToon", "Poiyomi", "NN - Toon Shader" };
        private static readonly string[] Shaders = { Lil, Poi, NN };
        private GameObject avatar;
        private Material material;
        private int destination;
        private bool confirmed;
        private string report = "";
        private Vector2 scroll;

        [MenuItem("ねこねこツール/NN - Toon Shader/双方向変換（比較用）")]
        private static void Open()
        {
            var w = GetWindow<NNCrossShaderPreview>("NN Cross Converter");
            w.avatar = Selection.activeGameObject;
            w.material = Selection.activeObject as Material;
            w.confirmed = false;
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("独立した試験機能です。Opaqueの基本色・メインテクスチャ・UVだけをコピーします。影・発光・描画設定等は未変換。アバターへの自動適用は行いません。既存のNN変換ツールは別メニューです。", MessageType.Warning);
            EditorGUI.BeginChangeCheck();
            avatar = (GameObject)EditorGUILayout.ObjectField("アバター", avatar, typeof(GameObject), true);
            material = (Material)EditorGUILayout.ObjectField("個別マテリアル", material, typeof(Material), false);
            destination = EditorGUILayout.Popup("変換先", destination, Names);
            if (EditorGUI.EndChangeCheck()) confirmed = false;
            confirmed = EditorGUILayout.ToggleLeft("不完全な比較用コピーであることを確認", confirmed);
            using (new EditorGUI.DisabledScope(!confirmed || (!avatar && !material)))
                if (GUILayout.Button("双方向変換コピーを生成（Opaque）")) Generate();
            if (GUILayout.Button("Poiyomi検証用マテリアルを生成")) Fixture();
            if (GUILayout.Button("6経路の基本値セルフテスト")) SelfTest();
            if (string.IsNullOrEmpty(report)) return;
            if (GUILayout.Button("結果をコピー")) EditorGUIUtility.systemCopyBuffer = report;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static Shader Resolve(string name)
        {
            var shader = Shader.Find(name);
            if (!shader || !shader.isSupported) throw new InvalidOperationException("シェーダー未導入または非対応: " + name);
            return shader;
        }

        private static void RequireOpaque(Material m)
        {
            if (!m || !m.shader || !Shaders.Contains(m.shader.name))
                throw new InvalidOperationException("登録済みの通常Opaqueのみ対応（Locked・特殊・最適化版は保留）");
            if (m.shader.name == Poi)
            {
                int i = m.shader.FindPropertyIndex("_Mode");
                if (i < 0) throw new InvalidOperationException("Poiyomi _Modeなし");
                var t = m.shader.GetPropertyType(i);
                if (t != ShaderPropertyType.Int && t != ShaderPropertyType.Float && t != ShaderPropertyType.Range)
                    throw new InvalidOperationException("Poiyomi _Mode型不一致");
                float mode = t == ShaderPropertyType.Int ? m.GetInteger("_Mode") : m.GetFloat("_Mode");
                if (mode != 0) throw new InvalidOperationException("Poiyomi Opaque以外は保留");
            }
            if (m.GetTag("RenderType", false) != "Opaque" || m.renderQueue > (int)RenderQueue.GeometryLast)
                throw new InvalidOperationException("Opaqueの描画設定ではありません");
            int ci = m.shader.FindPropertyIndex("_Color"), ti = m.shader.FindPropertyIndex("_MainTex");
            if (ci < 0 || ti < 0 || m.shader.GetPropertyType(ci) != ShaderPropertyType.Color ||
                m.shader.GetPropertyType(ti) != ShaderPropertyType.Texture ||
                m.shader.GetPropertyTextureDimension(ti) != TextureDimension.Tex2D)
                throw new InvalidOperationException("基本プロパティ型不一致");
        }

        private static Material ConvertBase(Material source, Shader target)
        {
            RequireOpaque(source);
            var copy = new Material(target);
            try
            {
                RequireOpaque(copy); // Do not fake a Poiyomi preset by only setting _Mode.
                copy.SetColor("_Color", source.GetColor("_Color"));
                copy.SetTexture("_MainTex", source.GetTexture("_MainTex"));
                copy.SetTextureScale("_MainTex", source.GetTextureScale("_MainTex"));
                copy.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));
                if (copy.GetColor("_Color") != source.GetColor("_Color") ||
                    copy.GetTexture("_MainTex") != source.GetTexture("_MainTex") ||
                    copy.GetTextureScale("_MainTex") != source.GetTextureScale("_MainTex") ||
                    copy.GetTextureOffset("_MainTex") != source.GetTextureOffset("_MainTex"))
                    throw new InvalidOperationException("基本値の読み戻し不一致");
                return copy;
            }
            catch { DestroyImmediate(copy); throw; }
        }

        private static string NewFolder(string label)
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "NN_CrossShaderPreview");
            string guid = AssetDatabase.CreateFolder(Root, label + "_" + Guid.NewGuid().ToString("N"));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("保存フォルダ作成失敗");
            return AssetDatabase.GUIDToAssetPath(guid);
        }
        private static string Safe(string name)
        {
            string result = string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));
            return result.Length > 60 ? result.Substring(0, 60) : result;
        }
        private void Finish(StringBuilder log) { report = log.ToString(); Debug.Log(report); }

        private void Generate()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.43 / PARTIAL ONLY\n");
            int generated = 0, held = 0, same = 0;
            try
            {
                var dst = Resolve(Shaders[destination]);
                var sources = new HashSet<Material>();
                if (material) sources.Add(material);
                if (avatar)
                    foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials) if (m) sources.Add(m);
                string folder = null;
                foreach (var source in sources.OrderBy(m => m.name))
                {
                    Material copy = null; string saved = null;
                    try
                    {
                        if (source.shader == dst) { same++; log.AppendLine("SAME: " + source.name); continue; }
                        if (!EditorUtility.IsPersistent(source) || EditorUtility.IsDirty(source))
                            throw new InvalidOperationException("元マテリアルを保存してください");
                        copy = ConvertBase(source, dst);
                        if (folder == null) folder = NewFolder("Partial_NotForApply");
                        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Safe(source.name) + "_PARTIAL.mat");
                        AssetDatabase.CreateAsset(copy, path); saved = path;
                        AssetDatabase.SaveAssetIfDirty(copy);
                        generated++;
                        log.AppendLine("PARTIAL: " + source.name + " / " + source.shader.name + " -> " + dst.name + " / " + path);
                        log.AppendLine("  Basic values PASS; all other source properties not certified: " +
                            Enumerable.Range(0, source.shader.GetPropertyCount()).Select(i => source.shader.GetPropertyName(i))
                            .Distinct().Count(p => p != "_Color" && p != "_MainTex"));
                    }
                    catch (Exception e) { if (saved != null) AssetDatabase.DeleteAsset(saved); held++; log.AppendLine("KEEP: " + source.name + " / " + e.Message); }
                    finally { if (copy && !EditorUtility.IsPersistent(copy)) DestroyImmediate(copy); }
                }
            }
            catch (Exception e) { log.AppendLine("BLOCK: " + e.Message); }
            log.AppendLine("Partial copies: " + generated + " / Held: " + held + " / Same: " + same);
            log.AppendLine("元マテリアル・Renderer・AnimationClip未変更。全機能変換・描画一致・自動適用は未対応。");
            Finish(log);
        }

        private void Fixture()
        {
            var log = new StringBuilder("NN Poiyomi fixture / alpha.43\n");
            Material m = null; Texture2D tex = null; string folder = null;
            try
            {
                m = new Material(Resolve(Poi)); RequireOpaque(m);
                folder = NewFolder("PoiyomiFixture");
                tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                tex.name = "NN_TestPattern";
                var pixels = new Color[64];
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                    pixels[y * 8 + x] = (x + y) % 2 == 0 ? Color.white : new Color(.2f, .6f, .9f, 1);
                tex.SetPixels(pixels); tex.Apply();
                AssetDatabase.CreateAsset(tex, folder + "/TestPattern.asset");
                m.SetColor("_Color", new Color(.72f, .43f, .91f, 1));
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_MainTex", new Vector2(1.25f, .75f));
                m.SetTextureOffset("_MainTex", new Vector2(.125f, .25f));
                AssetDatabase.CreateAsset(m, folder + "/Poiyomi_Opaque_Test.mat");
                AssetDatabase.SaveAssetIfDirty(tex); AssetDatabase.SaveAssetIfDirty(m);
                material = m; avatar = null; confirmed = false;
                Selection.activeObject = m;
                log.AppendLine("GENERATED: " + folder + "/Poiyomi_Opaque_Test.mat");
                log.AppendLine("既存のマテリアル変換（試験版）でもこの素材を選択してalpha.42相当のPoiyomi検証が可能。");
            }
            catch (Exception e) { if (folder != null) AssetDatabase.DeleteAsset(folder); log.AppendLine("BLOCK: " + e.Message); }
            finally
            {
                if (m && !EditorUtility.IsPersistent(m)) DestroyImmediate(m);
                if (tex && !EditorUtility.IsPersistent(tex)) DestroyImmediate(tex);
            }
            Finish(log);
        }

        private void SelfTest()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.43 / self-test\n");
            int passed = 0, held = 0;
            var tex = new Texture2D(2, 2);
            try
            {
                foreach (string src in Shaders)
                    foreach (string dst in Shaders)
                    {
                        if (src == dst) continue;
                        Material source = null, copy = null;
                        try
                        {
                            source = new Material(Resolve(src)); RequireOpaque(source);
                            source.SetColor("_Color", new Color(.3f, .6f, .9f, 1));
                            source.SetTexture("_MainTex", tex);
                            source.SetTextureScale("_MainTex", new Vector2(2, 3));
                            source.SetTextureOffset("_MainTex", new Vector2(.2f, .4f));
                            copy = ConvertBase(source, Resolve(dst));
                            passed++; log.AppendLine("PASS: " + src + " -> " + dst);
                        }
                        catch (Exception e) { held++; log.AppendLine("HOLD: " + src + " -> " + dst + " / " + e.Message); }
                        finally { if (copy) DestroyImmediate(copy); if (source) DestroyImmediate(source); }
                    }
            }
            finally { DestroyImmediate(tex); }
            log.AppendLine("PASS: " + passed + " / HOLD: " + held + " / Total: 6");
            log.AppendLine("基本値のテストのみ。描画、機能全体、アニメーションの等価性は未検証。");
            Finish(log);
        }
    }
}
#endif
