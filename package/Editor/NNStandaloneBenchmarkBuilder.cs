#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    internal static class NNStandaloneBenchmarkBuilder
    {
        static void Need(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        internal static void Build(GameObject root)
        {
            if(!EditorUtility.DisplayDialog("NN Standalone Benchmark alpha.115","複製・検証用プロジェクトで実行してください。Edit Modeの現在姿勢を静止メッシュ化し、専用シーンとWindows実行ファイルをローカルに作成します。元アバターへの適用・アップロードは行いません。通常のUnityビルド処理と他パッケージのビルドコールバックは実行されます。","作成","キャンセル"))return;
            Scene scene=default,activeScene=SceneManager.GetActiveScene();
            string folder=null,output=null;
            bool changed=false,oldTiming=PlayerSettings.enableFrameTimingStats;
            try
            {
                Need(root&&!EditorUtility.IsPersistent(root)&&root.scene.IsValid(),"select scene avatar");
                Need(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling,"Edit Mode only");
                Need(EditorUserBuildSettings.activeBuildTarget==BuildTarget.StandaloneWindows64,"Windows x64 build target required");
                Need(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64),"Windows build support missing");
                Need(GraphicsSettings.currentRenderPipeline==null,"Built-in pipeline required");
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"DX11 Editor required");
                for(int i=0;i<SceneManager.sceneCount;i++)Need(!SceneManager.GetSceneAt(i).isDirty,"save existing scenes first");
                var renderers=root.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&(r is MeshRenderer||r is SkinnedMeshRenderer)).ToArray();
                Need(renderers.Length>0&&!renderers.Any(r=>r.HasPropertyBlock()),"no mesh or property blocks present");
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true).Where(x=>x.runtimeAnimatorController).SelectMany(x=>x.runtimeAnimatorController.animationClips)).Where(x=>x).Distinct().ToArray();
                var source=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
                foreach(var m in source)
                {
                    Need(EditorUtility.IsPersistent(m)&&!EditorUtility.IsDirty(m),"save source material: "+m.name);
                    foreach(var n in m.GetTexturePropertyNames())
                    {
                        var t=m.GetTexture(n);
                        Need(!t||EditorUtility.IsPersistent(t)&&!EditorUtility.IsDirty(t),"nonpersistent or dirty texture: "+m.name+" / "+n);
                    }
                }
                string parent=EditorUtility.OpenFolderPanel("専用ベンチマークの保存先（Assets外）",Path.GetDirectoryName(Application.dataPath),"");
                if(string.IsNullOrEmpty(parent))return;
                string assetRoot=Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                string fullParent=Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                Need(!fullParent.Equals(assetRoot,StringComparison.OrdinalIgnoreCase)&&!fullParent.StartsWith(assetRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"choose outside Assets");
                string id=Guid.NewGuid().ToString("N").Substring(0,12);
                folder="Assets/NN_StandaloneBenchmark_"+id;
                output=Path.Combine(fullParent,"NN_Benchmark_"+id);
                Directory.CreateDirectory(output);
                AssetDatabase.CreateFolder("Assets","NN_StandaloneBenchmark_"+id);
                var originals=new Dictionary<Material,Material>();
                var optimized=new Dictionary<Material,Material>();
                int materialIndex=0;
                foreach(var m in source)
                {
                    var a=new Material(m);
                    AssetDatabase.CreateAsset(a,folder+"/A_"+materialIndex+".mat");originals.Add(m,a);
                    if(NNOptimizerPlanner.SupportsSource(m))
                    {
                        bool profile=NNOptimizerPlanner.CanStrip(m,clips,true);
                        if(profile||NNOptimizerPlanner.CanStrip(m,clips,false))
                        {
                            var b=NNOptimizerPlanner.BuildCopy(m,profile);
                            AssetDatabase.CreateAsset(b,folder+"/B_"+materialIndex+".mat");optimized.Add(m,b);
                        }
                    }
                    materialIndex++;
                }
                Need(optimized.Count>0,"no eligible materials");
                scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var map=new Dictionary<Transform,Transform>();
                var items=new List<NNStandaloneBenchmark.Item>();
                Bounds bounds=new Bounds();bool hasBounds=false;int slots=0;
                foreach(var r in renderers)
                {
                    Mesh mesh;
                    if(r is SkinnedMeshRenderer skin)
                    {Need(skin.sharedMesh,"missing mesh");mesh=new Mesh();skin.BakeMesh(mesh,false);}
                    else
                    {var f=r.GetComponent<MeshFilter>();Need(f&&f.sharedMesh,"missing mesh");mesh=Object.Instantiate(f.sharedMesh);}
                    Need(mesh.vertexCount>0,"empty mesh");
                    AssetDatabase.CreateAsset(mesh,folder+"/Mesh_"+items.Count+".asset");
                    var go=new GameObject("NN Mesh "+items.Count);SceneManager.MoveGameObjectToScene(go,scene);
                    go.transform.SetParent(NNAvatarOptimizerParity.GeometryTransform(r.transform,scene,map),false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var dst=go.AddComponent<MeshRenderer>();var src=r.sharedMaterials;
                    var a=src.Select(m=>m?originals[m]:null).ToArray();
                    var b=src.Select(m=>m&&optimized.TryGetValue(m,out var v)?v:m?originals[m]:null).ToArray();
                    slots+=a.Zip(b,(x,y)=>x!=y?1:0).Sum();
                    dst.sharedMaterials=a;dst.sortingLayerID=r.sortingLayerID;dst.sortingOrder=r.sortingOrder;
                    dst.lightProbeUsage=LightProbeUsage.Off;dst.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    dst.shadowCastingMode=ShadowCastingMode.Off;dst.receiveShadows=false;
                    items.Add(new NNStandaloneBenchmark.Item{renderer=dst,original=a,optimized=b});
                    if(!hasBounds){bounds=dst.bounds;hasBounds=true;}else bounds.Encapsulate(dst.bounds);
                }
                Need(hasBounds&&slots>0,"no candidate slots");
                var cg=new GameObject("NN Benchmark Camera",typeof(Camera));SceneManager.MoveGameObjectToScene(cg,scene);
                var cam=cg.GetComponent<Camera>();float radius=Mathf.Max(.1f,bounds.extents.magnitude);
                cam.orthographic=true;cam.orthographicSize=radius*1.12f;cam.aspect=1;
                cam.nearClipPlane=.01f;cam.farClipPlane=radius*8+1;
                cam.transform.position=bounds.center+root.transform.forward*(radius*3+.1f);cam.transform.LookAt(bounds.center,Vector3.up);
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.035f,.045f,.06f,1);
                cam.renderingPath=RenderingPath.Forward;cam.allowHDR=true;cam.allowMSAA=false;cam.allowDynamicResolution=false;cam.useOcclusionCulling=false;
                cam.stereoTargetEye=StereoTargetEyeMask.None;
                for(int i=0;i<2;i++)
                {
                    var go=new GameObject("NN Light "+i,typeof(Light));SceneManager.MoveGameObjectToScene(go,scene);
                    var l=go.GetComponent<Light>();l.type=LightType.Directional;l.intensity=i==0?.8f:.15f;l.renderMode=LightRenderMode.ForcePixel;l.shadows=LightShadows.None;
                    go.transform.rotation=Quaternion.Euler(i==0?30:15,i==0?-40:140,0);
                }
                var runner=cg.AddComponent<NNStandaloneBenchmark>();runner.cameraToMeasure=cam;runner.items=items.ToArray();runner.candidateCount=optimized.Count;runner.slotCount=slots;
                string scenePath=folder+"/Benchmark.unity";
                Need(EditorSceneManager.SaveScene(scene,scenePath),"snapshot save failed");
                AssetDatabase.SaveAssets();
                if(activeScene.IsValid())SceneManager.SetActiveScene(activeScene);
                EditorSceneManager.CloseScene(scene,true);scene=default;
                PlayerSettings.enableFrameTimingStats=true;changed=true;
                string exe=Path.Combine(output,"NN_Benchmark.exe");
                Debug.Log("NN STANDALONE BUILD START / alpha.115 / candidates="+optimized.Count+" / slots="+slots+" / renderers="+items.Count+" / scene="+scenePath);
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scenePath},locationPathName=exe,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
                Need(report!=null&&report.summary.result==BuildResult.Succeeded&&File.Exists(exe),"standalone build failed; inspect Editor.log");
                File.WriteAllText(Path.Combine(output,"Run_Benchmark.cmd"),"@echo off\r\ncd /d \"%~dp0\"\r\nstart \"\" /wait \"%~dp0NN_Benchmark.exe\" -force-d3d11 -screen-fullscreen 0 -logFile \"%~dp0NN_Player.log\"\r\n");
                Debug.Log("NN STANDALONE BUILD PASS / "+output+" / snapshot assets retained at "+folder+" / player not yet tested");
                EditorUtility.RevealInFinder(output);
                EditorUtility.DisplayDialog("NN Standalone Benchmark","作成完了。Unityを終了してから Run_Benchmark.cmd を実行し、NN_Player.log と NN_Benchmark_Result.txt を送ってください。","OK");
            }
            catch(Exception e){Debug.LogError("NN STANDALONE BUILD HOLD / "+e+" / snapshot="+folder+" / output="+output);}
            finally
            {
                if(changed)PlayerSettings.enableFrameTimingStats=oldTiming;
                if(activeScene.IsValid()&&activeScene.isLoaded)SceneManager.SetActiveScene(activeScene);
                if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}
#endif
