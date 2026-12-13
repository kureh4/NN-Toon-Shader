#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Preview scene contains geometry only. No source components, scripts or assets are cloned or modified.
    internal static class NNAvatarOptimizerParity
    {
        sealed class Entry
        {
            public MeshRenderer Preview;
            public Material[] Originals;
        }
        static Material Candidate(Material m)
        {
            string n=m.shader.name;
            if(n=="Hidden/NNToonOutline")
                return NNOutlineOptimizerCandidate.Copy(m,Shader.Find("Hidden/NNToonOptimizerOutlineCandidate"));
            if(n=="Hidden/NNToonTransparent")
                return NNTransparentOptimizerCandidate.Copy(m,Shader.Find("Hidden/NNToonOptimizerTransparentCandidate"),0);
            if(n=="Hidden/NNToonTwoPassTransparentOutline")
                return NNTransparentOptimizerCandidate.Copy(m,Shader.Find("Hidden/NNToonOptimizerTwoPassTransparentOutlineCandidate"),1);
            if(n==NNGlobalMaskArrayBuilder.OriginalShader)
            {
                string e=NNOptimizerPlanner.StaticStateError(m,true);
                if(e!=null)throw new InvalidOperationException(e);
                return NNGlobalMaskArrayBuilder.CopyTyped(m,Shader.Find(NNOptimizerPlanner.UnusedShader));
            }
            return null;
        }
        static bool Supported(Material m)
        {
            if(!m||!m.shader)return false;
            string n=m.shader.name;
            return n=="Hidden/NNToonOutline"||n=="Hidden/NNToonTransparent"||n=="Hidden/NNToonTwoPassTransparentOutline"||n==NNGlobalMaskArrayBuilder.OriginalShader;
        }
        internal static Transform GeometryTransform(Transform source,Scene scene,Dictionary<Transform,Transform> transforms)
        {
            if(transforms.TryGetValue(source,out var existing))return existing;
            var go=new GameObject("NN Geometry "+source.name);
            SceneManager.MoveGameObjectToScene(go,scene);
            var t=go.transform;transforms.Add(source,t);
            if(source.parent)t.SetParent(GeometryTransform(source.parent,scene,transforms),false);
            t.localPosition=source.localPosition;t.localRotation=source.localRotation;t.localScale=source.localScale;
            return t;
        }
        static Color[] Render(Camera cam,RenderTexture rt,Texture2D readback)
        {
            var previous=RenderTexture.active;
            bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;cam.Render();
                RenderTexture.active=rt;
                readback.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);readback.Apply(false,false);
                return readback.GetPixels();
            }
            finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;}
        }
        static float Diff(Color x,Color y)=>Mathf.Max(Mathf.Abs(x.r-y.r),Mathf.Abs(x.g-y.g),Mathf.Abs(x.b-y.b),Mathf.Abs(x.a-y.a));
        static bool Finite(Color c)=>!float.IsNaN(c.r)&&!float.IsInfinity(c.r)&&!float.IsNaN(c.g)&&!float.IsInfinity(c.g)&&
            !float.IsNaN(c.b)&&!float.IsInfinity(c.b)&&!float.IsNaN(c.a)&&!float.IsInfinity(c.a);
        static bool Compare(Color[] a,Color[] b,Color[] repeat,string label,int errors,bool requireVisible=true)
        {
            float max=0,rep=0;double sum=0;int invalid=0,visible=0,changed=0;
            for(int i=0;i<a.Length;i++)
            {
                if(!Finite(a[i])||!Finite(b[i])||!Finite(repeat[i])){invalid++;continue;}
                float d=Diff(a[i],b[i]);max=Mathf.Max(max,d);sum+=d;rep=Mathf.Max(rep,Diff(a[i],repeat[i]));
                if(d>.001f)changed++;
                if(Diff(a[i],a[0])>.02f)visible++;
            }
            bool ok=invalid==0&&(!requireVisible||visible>500)&&max<=.001f&&rep<=.001f&&errors==0;
            Debug.Log("NN AVATAR PARITY "+(ok?"PASS":"HOLD")+" / "+label+" / max="+max.ToString("F6")+
                " / mean="+(sum/a.Length).ToString("F6")+" / repeat="+rep.ToString("F6")+" / changed="+changed+
                " / visible="+visible+" / invalid="+invalid+" / errors="+errors);
            return ok;
        }
        static void Apply(List<Entry> entries,Dictionary<Material,Material> candidates,Material only=null)
        {
            foreach(var e in entries)e.Preview.sharedMaterials=e.Originals.Select(m=>m&&(only==null||m==only)&&candidates.TryGetValue(m,out var copy)?copy:m).ToArray();
        }
        static void Restore(List<Entry> entries)
        {
            foreach(var e in entries)e.Preview.sharedMaterials=e.Originals;
        }
        internal static void Run()=>RunInternal(false);
        internal static void RunShadow()=>RunInternal(true);
        static void RunInternal(bool shadows)
        {
            var root=Selection.activeGameObject;
            if(!root||EditorUtility.IsPersistent(root)||EditorApplication.isPlayingOrWillChangePlaymode||
                GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)
            {Debug.LogWarning("NN AVATAR PARITY HOLD / select scene avatar in Edit Mode / Built-in DX11");return;}
            if(!EditorUtility.DisplayDialog("NN 実アバター描画比較","選択アバターの現在のメッシュを一時プレビューに再構築します。元アバターは変更しません。透明・アウトラインを含む静止状態の比較です。","比較開始","キャンセル"))return;
            Scene scene=default;
            Material groundMaterial=null;Light shadowLight=null;
            var oldShadows=QualitySettings.shadows;float oldDistance=QualitySettings.shadowDistance;
            var meshes=new List<Mesh>();var candidates=new Dictionary<Material,Material>();var entries=new List<Entry>();
            var errors=new List<string>();RenderTexture rt=null;Texture2D readback=null;
            Application.LogCallback callback=(msg,trace,type)=>{if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception||
                msg.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0||msg.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0)errors.Add(msg);};
            Application.logMessageReceived+=callback;
            try
            {
                var all=root.GetComponentsInChildren<Renderer>(true);
                var renderers=all.Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&(r is MeshRenderer||r is SkinnedMeshRenderer)).ToArray();
                var excluded=all.Except(renderers).ToArray();
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
                int held=0;
                foreach(var m in mats.Where(Supported))
                {
                    try
                    {
                        if(renderers.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock()))throw new InvalidOperationException("property block");
                        var risks=NNOptimizerPlanner.ClipRisks(m,clips,false,true);
                        if(risks.Count>0)throw new InvalidOperationException("animation risks="+risks.Count);
                        var copy=Candidate(m);
                        if(!copy)throw new InvalidOperationException("no candidate");
                        candidates.Add(m,copy);
                        Debug.Log("NN AVATAR MATERIAL READY / "+m.name+" / "+m.shader.name+" -> "+copy.shader.name);
                    }
                    catch(Exception e){held++;Debug.Log("NN AVATAR MATERIAL HOLD / "+m.name+" / "+e.Message);}
                }
                if(candidates.Count==0)throw new InvalidOperationException("no eligible material");
                scene=EditorSceneManager.NewPreviewScene();
                var transforms=new Dictionary<Transform,Transform>();Bounds bounds=new Bounds();bool haveBounds=false;
                int omitted=0;
                foreach(var r in renderers)
                {
                    if(r.HasPropertyBlock()){omitted++;continue;}
                    Mesh mesh=null;
                    if(r is SkinnedMeshRenderer skin)
                    {
                        if(!skin.sharedMesh){omitted++;continue;}
                        mesh=new Mesh();meshes.Add(mesh);skin.BakeMesh(mesh,false);
                    }
                    else
                    {
                        var mf=r.GetComponent<MeshFilter>();if(mf)mesh=mf.sharedMesh;
                    }
                    if(!mesh||mesh.vertexCount==0){omitted++;continue;}
                    var go=new GameObject("NN Mesh "+r.name);
                    SceneManager.MoveGameObjectToScene(go,scene);go.transform.SetParent(GeometryTransform(r.transform,scene,transforms),false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var dst=go.AddComponent<MeshRenderer>();
                    dst.sharedMaterials=r.sharedMaterials;dst.sortingLayerID=r.sortingLayerID;dst.sortingOrder=r.sortingOrder;
                    dst.lightProbeUsage=LightProbeUsage.Off;dst.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    dst.shadowCastingMode=shadows?r.shadowCastingMode:ShadowCastingMode.Off;dst.receiveShadows=shadows&&r.receiveShadows;
                    entries.Add(new Entry{Preview=dst,Originals=r.sharedMaterials});
                    if(!haveBounds){bounds=dst.bounds;haveBounds=true;}else bounds.Encapsulate(dst.bounds);
                }
                if(!haveBounds||entries.Count==0)throw new InvalidOperationException("no renderable mesh");
                var used=new HashSet<Material>(entries.SelectMany(e=>e.Originals).Where(m=>m));
                foreach(var m in candidates.Keys.Where(m=>!used.Contains(m)).ToArray()){Object.DestroyImmediate(candidates[m]);candidates.Remove(m);held++;}
                if(candidates.Count==0)throw new InvalidOperationException("no candidate in preview");
                var camGO=new GameObject("NN Avatar Camera",typeof(Camera));SceneManager.MoveGameObjectToScene(camGO,scene);
                var cam=camGO.GetComponent<Camera>();cam.scene=scene;cam.enabled=false;cam.orthographic=true;cam.aspect=1;
                float radius=Mathf.Max(.1f,bounds.extents.magnitude);
                cam.orthographicSize=radius*1.12f;cam.nearClipPlane=.01f;cam.farClipPlane=radius*8+1;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.035f,.045f,.06f,1);
                cam.renderingPath=RenderingPath.Forward;cam.allowHDR=true;cam.allowMSAA=false;
                if(shadows)
                {
                    QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowDistance=radius*8+1;
                    var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);SceneManager.MoveGameObjectToScene(ground,scene);
                    ground.transform.position=new Vector3(bounds.center.x,bounds.min.y-.02f,bounds.center.z);
                    ground.transform.localScale=Vector3.one*(radius*.35f);
                    var standard=Shader.Find("Standard");if(!standard||!standard.isSupported)throw new InvalidOperationException("ground shader unavailable");
                    groundMaterial=new Material(standard);groundMaterial.color=new Color(.5f,.5f,.5f,1);
                    var gr=ground.GetComponent<Renderer>();gr.sharedMaterial=groundMaterial;gr.receiveShadows=true;gr.shadowCastingMode=ShadowCastingMode.Off;
                }
                for(int i=0;i<2;i++)
                {
                    var go=new GameObject("NN Avatar Light",typeof(Light));SceneManager.MoveGameObjectToScene(go,scene);
                    var l=go.GetComponent<Light>();l.type=LightType.Directional;l.intensity=i==0?.8f:.15f;l.renderMode=LightRenderMode.ForcePixel;l.shadows=LightShadows.None;
                    go.transform.rotation=Quaternion.Euler(i==0?(shadows?55:30):15,i==0?-40:140,0);
                    if(shadows&&i==0){shadowLight=l;l.shadows=LightShadows.Hard;l.shadowStrength=1;}
                }
                rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                rt.antiAliasing=1;rt.useMipMap=false;if(!rt.Create())throw new InvalidOperationException("HDR RT unavailable");
                cam.targetTexture=rt;readback=new Texture2D(512,512,TextureFormat.RGBAFloat,false,true);
                int passed=0,total=0,shadowControls=0;
                foreach(float yaw in new[]{0f,90f,180f,270f})
                {
                    var dir=Quaternion.Euler(0,yaw,0)*root.transform.forward;
                    cam.transform.position=bounds.center+dir*(radius*3+0.1f)+(shadows?Vector3.up*radius*.8f:Vector3.zero);cam.transform.LookAt(bounds.center,Vector3.up);
                    Restore(entries);
                    var original=Render(cam,rt,readback);var repeat=Render(cam,rt,readback);
                    if(shadows)
                    {
                        shadowLight.shadows=LightShadows.None;var off=Render(cam,rt,readback);shadowLight.shadows=LightShadows.Hard;
                        int effect=original.Zip(off,(a,b)=>Diff(a,b)>.01f?1:0).Sum();
                        if(effect>20)shadowControls++;
                        Debug.Log("NN AVATAR SHADOW CONTROL / yaw="+yaw+" / changed="+effect);
                    }
                    Apply(entries,candidates);var optimized=Render(cam,rt,readback);
                    total++;if(Compare(original,optimized,repeat,"all / yaw="+yaw,errors.Count))passed++;
                    Restore(entries);
                }
                // Per-material isolation: only that material's slots are drawn, using the same avatar geometry.
                // Use a temporary single-subject capture by disabling other renderer objects; mixed slots remain
                // visible, but only one candidate is substituted per comparison.
                if(!shadows)foreach(var pair in candidates)
                {
                    int local=0,visibleViews=0;
                    foreach(float yaw in new[]{0f,90f,180f,270f})
                    {
                        var dir=Quaternion.Euler(0,yaw,0)*root.transform.forward;
                        cam.transform.position=bounds.center+dir*(radius*3+.1f);cam.transform.LookAt(bounds.center,Vector3.up);
                        foreach(var e in entries)e.Preview.enabled=e.Originals.Contains(pair.Key);
                        Restore(entries);var original=Render(cam,rt,readback);var repeat=Render(cam,rt,readback);
                        Apply(entries,candidates,pair.Key);var optimized=Render(cam,rt,readback);
                        // Per-view visibility is evidence only; some real materials face away.
                        if(original.Count(p=>Diff(p,original[0])>.02f)>20)visibleViews++;
                        total++;if(Compare(original,optimized,repeat,pair.Key.name+" / yaw="+yaw,errors.Count,false)){passed++;local++;}
                        Restore(entries);
                    }
                    if(visibleViews==0){held++;Debug.Log("NN AVATAR MATERIAL HOLD / "+pair.Key.name+" / no visible geometry in tested views");}
                    Debug.Log("NN AVATAR MATERIAL VIEWS / "+pair.Key.name+" / "+local+"/4 / visible renderer views="+visibleViews+" / mixed material slots may occlude target");
                    foreach(var e in entries)e.Preview.enabled=true;
                }
                Debug.Log((shadows?"NN AVATAR SHADOW PARITY COMPLETE ":"NN AVATAR PARITY COMPLETE ")+(passed==total&&held==0&&omitted==0&&errors.Count==0&&(!shadows||shadowControls==4)?"PASS":"HOLD")+
                    " / views="+passed+"/"+total+" / candidates="+candidates.Count+" / held="+held+" / preview renderers="+entries.Count+
                    " / inactive or non-mesh excluded="+excluded.Length+" / unsupported active mesh omitted="+omitted+
                    " / clips="+clips.Length+" / errors="+errors.Count+" / shadow controls="+shadowControls+"/4 / static snapshot only; "+(shadows?"combined hard shadow scene":"no shadows")+"; no META, probes, FX, runtime or build parity / no source edits");
            }
            catch(Exception e){Debug.LogError("NN AVATAR PARITY HOLD / "+e);}
            finally
            {
                Application.logMessageReceived-=callback;
                if(shadows){QualitySettings.shadows=oldShadows;QualitySettings.shadowDistance=oldDistance;}
                if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
                if(rt){rt.Release();Object.DestroyImmediate(rt);}
                if(readback)Object.DestroyImmediate(readback);
                if(groundMaterial)Object.DestroyImmediate(groundMaterial);
                foreach(var m in candidates.Values)if(m)Object.DestroyImmediate(m);
                foreach(var m in meshes)if(m)Object.DestroyImmediate(m);
            }
        }
    }
}
#endif
