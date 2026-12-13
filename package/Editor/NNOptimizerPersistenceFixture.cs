#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace NekoNeko.NNToon
{
    // Persistent test assets are separate from production batch assets.
    internal static class NNOptimizerPersistenceFixture
    {
        const string Prefix="Assets/NN_OptimizerValidation_";
        static string Key=>"NN.Optimizer109."+Application.dataPath;
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static NNOptimizerStaticAsset[] Records(string folder)
        {
            return AssetDatabase.FindAssets("t:NNOptimizerStaticAsset",new[]{folder})
                .Select(g=>AssetDatabase.LoadAssetAtPath<NNOptimizerStaticAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a=>a&&a.source&&a.generated).OrderBy(a=>AssetDatabase.GetAssetPath(a)).ToArray();
        }
        static void ValidateCopy(NNOptimizerStaticAsset info)
        {
            Require(info&&info.IsCurrent()&&!EditorUtility.IsDirty(info.generated),"stale record");
            Material expected=null;
            try
            {
                expected=NNOptimizerPlanner.BuildCopy(info.source,info.unusedProfile);
                Require(NNOptimizerAuditWindow.SameMaterialValues(expected,info.generated),"serialized material mismatch "+info.source.name);
            }
            finally{if(expected)Object.DestroyImmediate(expected);}
        }
        static int VerifyPrefab(string folder,int expectedCount,bool undo)
        {
            Require(expectedCount>0,"empty expected records");
            var infos=Records(folder);
            Require(infos.Length==expectedCount,"record count mismatch");
            foreach(var info in infos)ValidateCopy(info);
            var map=infos.ToDictionary(i=>i.source,i=>i.generated);
            var reverse=infos.ToDictionary(i=>i.generated,i=>i.source);
            string path=folder+"/SlotFixture.prefab";
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var root=PrefabUtility.LoadPrefabContents(path);
            int slots=0;int group=-1;
            try
            {
                var renderers=root.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r=>r.name).ToArray();
                Require(renderers.Length==expectedCount,"prefab renderer count");
                foreach(var r in renderers)
                {
                    var a=r.sharedMaterials;
                    Require(a.Length==2&&a[0]&&map.TryGetValue(a[0],out var expected)&&a[1]==expected,"persistent prefab reference mismatch");
                }
                var originals=renderers.ToDictionary(r=>r,r=>r.sharedMaterials);
                if(undo)
                {
                    Undo.IncrementCurrentGroup();group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("NN validation temporary slots");
                    foreach(var r in renderers)
                    {
                        Undo.RegisterCompleteObjectUndo(r,"NN validation temporary slots");
                        var a=r.sharedMaterials;slots+=NNOptimizerAuditWindow.MapSlots(a,map);r.sharedMaterials=a;
                        Require(a.All(m=>m==originals[r][1]),"apply mismatch");
                    }
                    Undo.FlushUndoRecordObjects();
                    // Revert only the isolated group, never execute an arbitrary previous user Undo.
                    Undo.RevertAllDownToGroup(group);group=-1;
                    Require(renderers.All(r=>r.sharedMaterials.SequenceEqual(originals[r])),"Undo group revert mismatch");
                }
                foreach(var r in renderers)
                {
                    var a=r.sharedMaterials;
                    int applied=NNOptimizerAuditWindow.MapSlots(a,map);r.sharedMaterials=a;
                    Require(applied==1&&r.sharedMaterials.All(m=>m==originals[r][1]),"apply readback mismatch");
                    a=r.sharedMaterials;
                    Require(NNOptimizerAuditWindow.MapSlots(a,reverse)==2,"restore count mismatch");
                    r.sharedMaterials=a;
                    Require(r.sharedMaterials.All(m=>m==originals[r][0]),"restore readback mismatch");
                    // Restore the saved fixture layout, not a user avatar.
                    r.sharedMaterials=originals[r];
                }
                return undo?slots:expectedCount;
            }
            finally
            {
                if(group>=0)Undo.RevertAllDownToGroup(group);
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        static void ChangeControl(NNOptimizerStaticAsset sample,string folder)
        {
            string path=folder+"/ChangeControl.mat", output=folder+"/ChangeControl_Opt.mat";
            var clone=new Material(sample.source);NNOptimizerStaticAsset info=null;
            try
            {
                AssetDatabase.CreateAsset(clone,path);AssetDatabase.SaveAssetIfDirty(clone);
                info=NNOptimizerPlanner.SaveStaticCopy(clone,output,sample.unusedProfile);
                Require(info.IsCurrent(),"change control baseline");
                var col=clone.GetColor("_Color");col.r+=.125f;clone.SetColor("_Color",col);EditorUtility.SetDirty(clone);
                Require(!info.IsCurrent(),"dirty source not detected");
                AssetDatabase.SaveAssetIfDirty(clone);
                Require(!info.IsCurrent(),"saved source hash change not detected");
                Debug.Log("NN OPTIMIZER CHANGE CONTROL PASS / dirty and saved source change detected / disposable clone");
            }
            finally
            {
                if(info){var p=AssetDatabase.GetAssetPath(info);if(!string.IsNullOrEmpty(p))AssetDatabase.DeleteAsset(p);}
                if(AssetDatabase.LoadAssetAtPath<Material>(output))AssetDatabase.DeleteAsset(output);
                if(AssetDatabase.LoadAssetAtPath<Material>(path))AssetDatabase.DeleteAsset(path);
                else if(clone)Object.DestroyImmediate(clone);
            }
        }
        internal static void Run()
        {
            var root=Selection.activeGameObject;
            if(!root||EditorUtility.IsPersistent(root)||EditorApplication.isPlayingOrWillChangePlaymode)
            {Debug.LogWarning("NN OPTIMIZER PERSISTENCE HOLD / select scene avatar in Edit Mode");return;}
            if(!EditorUtility.DisplayDialog("NN 保存検証","検証用フォルダにコピー・Prefabを保存します。元アバターや元マテリアルは変更しません。再起動検証のためテスト資産は残します。","実行","キャンセル"))return;
            string folder=null;Scene scene=default;
            try
            {
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(NNOptimizerPlanner.SupportsSource).Distinct().OrderBy(m=>m.name).ToArray();
                string guid=AssetDatabase.CreateFolder("Assets","NN_OptimizerValidation_"+Guid.NewGuid().ToString("N"));
                Require(!string.IsNullOrEmpty(guid),"folder creation failed");folder=AssetDatabase.GUIDToAssetPath(guid);
                var infos=new List<NNOptimizerStaticAsset>();int held=0;
                foreach(var m in mats)
                {
                    bool profile=NNOptimizerPlanner.CanStrip(m,clips,true);
                    if((!profile&&!NNOptimizerPlanner.CanStrip(m,clips,false))||!EditorUtility.IsPersistent(m)||EditorUtility.IsDirty(m)||
                        renderers.Any(r=>r.HasPropertyBlock()&&r.sharedMaterials.Contains(m)))
                    {held++;Debug.Log("NN OPTIMIZER PERSISTENCE HOLD MATERIAL / "+m.name);continue;}
                    var info=NNOptimizerPlanner.SaveStaticCopy(m,folder+"/"+infos.Count.ToString("D3")+"_NNOpt.mat",profile);
                    ValidateCopy(info);infos.Add(info);
                }
                Require(infos.Count>0,"no saved copies");
                ChangeControl(infos[0],folder);
                scene=EditorSceneManager.NewPreviewScene();
                var parent=new GameObject("NN Slot Fixture");SceneManager.MoveGameObjectToScene(parent,scene);
                for(int i=0;i<infos.Count;i++)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);SceneManager.MoveGameObjectToScene(go,scene);
                    go.name="Slot_"+i.ToString("D3");go.transform.SetParent(parent.transform,false);
                    var collider=go.GetComponent<Collider>();if(collider)Object.DestroyImmediate(collider);
                    go.GetComponent<MeshRenderer>().sharedMaterials=new[]{infos[i].source,infos[i].generated};
                }
                var prefab=PrefabUtility.SaveAsPrefabAsset(parent,folder+"/SlotFixture.prefab");
                Require(prefab,"prefab save failed");
                EditorSceneManager.ClosePreviewScene(scene);scene=default;
                foreach(var info in infos)
                {
                    AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(info.generated),ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(info),ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                }
                int count=VerifyPrefab(folder,infos.Count,true);
                EditorPrefs.SetString(Key,folder);EditorPrefs.SetInt(Key+".count",infos.Count);
                SessionState.SetString(Key,folder);
                Debug.Log("NN OPTIMIZER PERSISTENCE "+(held==0?"PASS":"HOLD")+" / saved="+infos.Count+" / held="+held+" / reload="+count+
                    " / isolated apply and Undo group revert="+count+" / restore PASS / clips="+clips.Length+
                    " / folder="+folder+" / restart verification pending / actual avatar unchanged");
            }
            catch(Exception e){Debug.LogError("NN OPTIMIZER PERSISTENCE HOLD / "+e+" / retained test folder="+folder);}
            finally{if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);}
        }
        internal static void VerifyRestart()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            string folder=EditorPrefs.GetString(Key,"");int expected=EditorPrefs.GetInt(Key+".count",0);
            try
            {
                Require(folder.StartsWith(Prefix,StringComparison.Ordinal)&&AssetDatabase.IsValidFolder(folder),"no saved fixture");
                Require(SessionState.GetString(Key,"")!=folder,"same Unity session; restart Unity first");
                int count=VerifyPrefab(folder,expected,false);
                Debug.Log("NN OPTIMIZER RESTART PASS / saved copies and prefab references="+count+" / restoration PASS / folder="+folder+" / test assets retained; no original edits");
            }
            catch(Exception e){Debug.LogWarning("NN OPTIMIZER RESTART HOLD / "+e.Message);}
        }
    }
}
#endif
