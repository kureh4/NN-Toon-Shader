#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Whole-camera geometry interval, not CPU timing, not a VRChat FPS benchmark.
    internal sealed class NNAvatarOptimizerGPU : EditorWindow
    {
        const int Warmup=60, Samples=64;
        sealed class Entry
        {
            public MeshRenderer Renderer;
            public Material[] Original, Optimized;
        }
        struct Block
        {
            public int Size; public string Mode, Label;
            public Block(int size,string mode,string label){Size=size;Mode=mode;Label=label;}
        }
        static readonly Block[] Blocks={
            new Block(512,"E","empty"),new Block(512,"A","AA1"),new Block(512,"A","AA2"),
            new Block(512,"A","ABBA A1"),new Block(512,"B","ABBA B1"),new Block(512,"B","ABBA B2"),new Block(512,"A","ABBA A2"),
            new Block(1024,"E","empty"),new Block(1024,"A","AA1"),new Block(1024,"A","AA2"),
            new Block(1024,"B","BAAB B1"),new Block(1024,"A","BAAB A1"),new Block(1024,"A","BAAB A2"),new Block(1024,"B","BAAB B2")
        };
        readonly List<Entry> entries=new List<Entry>();
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
        readonly List<double> samples=new List<double>(),medians=new List<double>(),spreads=new List<double>();
        Scene scene;
        Camera cam;
        RenderTexture rt;
        CommandBuffer begin,end;
        CustomSampler marker;
        Recorder recorder;
        GameObject root;
        bool running,profilerChanged,oldProfiler,oldArea;
        int phase,frames,lastFrame,slots;
        double deadline;
        string failure,status="Play Modeでアバターを選択して開始してください。";
        internal static void Open()
        {
            var w=GetWindow<NNAvatarOptimizerGPU>("NN Avatar GPU");w.minSize=new Vector2(420,300);
            if(!w.running)w.root=Selection.activeGameObject;
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("実アバター GPU負荷比較",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("複製・検証用プロジェクトを使用。Play Mode中の静止メッシュを一時シーンに再構築します。Profilerの対象はPlaymode、Deep ProfileはOFF、Graphics JobsはOFF。影・FX・VR・スキニングは測定外。",MessageType.Info);
            using(new EditorGUI.DisabledScope(running))
            {
                root=(GameObject)EditorGUILayout.ObjectField("アバター",root,typeof(GameObject),true);
                if(GUILayout.Button("Hierarchyの選択を使用"))root=Selection.activeGameObject;
            }
            EditorGUILayout.LabelField(status,EditorStyles.wordWrappedLabel);
            if(running){if(GUILayout.Button("中断"))Stop("NN AVATAR GPU HOLD / cancelled");}
            else using(new EditorGUI.DisabledScope(!root||!EditorApplication.isPlaying||EditorApplication.isPaused))
                if(GUILayout.Button("GPU測定開始"))StartTest();
        }
        static void Need(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        void StartTest()
        {
            if(!EditorUtility.DisplayDialog("NN Avatar GPU","現在の姿勢を固定した一時メッシュで測定します。元マテリアル・Renderer・アバターは変更しません。","開始","キャンセル"))return;
            try
            {
                Need(root&&!EditorUtility.IsPersistent(root)&&root.scene.IsValid(),"select scene avatar");
                Need(EditorApplication.isPlaying&&!EditorApplication.isPaused,"unpaused Play Mode required");
                Need(GraphicsSettings.currentRenderPipeline==null&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Built-in DX11 required");
                Need(SystemInfo.supportsGpuRecorder&&!PlayerSettings.graphicsJobs,"GPU recorder unsupported or Graphics Jobs enabled");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat),"HDR render target unsupported");
                failure=null;phase=0;slots=0;medians.Clear();spreads.Clear();
                Application.logMessageReceived+=OnLog;
                var all=root.GetComponentsInChildren<Renderer>(true);
                var active=all.Where(r=>r.enabled&&r.gameObject.activeInHierarchy).ToArray();
                var renderers=active.Where(r=>r is MeshRenderer||r is SkinnedMeshRenderer).ToArray();
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                Need(renderers.Length>0,"no active mesh");
                Need(!renderers.Any(r=>r.HasPropertyBlock()),"active mesh uses property block; snapshot comparison held");
                foreach(var m in renderers.SelectMany(r=>r.sharedMaterials).Where(NNOptimizerPlanner.SupportsSource).Distinct())
                {
                    bool profile=NNOptimizerPlanner.CanStrip(m,clips,true);
                    if(!profile&&!NNOptimizerPlanner.CanStrip(m,clips,false))
                    {Debug.Log("NN AVATAR GPU KEEP / "+m.name+" / not eligible");continue;}
                    copies.Add(m,NNOptimizerPlanner.BuildCopy(m,profile));
                    Debug.Log("NN AVATAR GPU MATERIAL / "+m.name+" / "+m.shader.name+" -> "+copies[m].shader.name);
                }
                Need(copies.Count>0,"no eligible materials");
                scene=EditorSceneManager.NewPreviewScene();
                var transforms=new Dictionary<Transform,Transform>();Bounds bounds=new Bounds();bool hasBounds=false;
                foreach(var r in renderers)
                {
                    Mesh mesh=null;
                    if(r is SkinnedMeshRenderer skin)
                    {
                        Need(skin.sharedMesh!=null,"missing skinned mesh "+r.name);
                        mesh=new Mesh();meshes.Add(mesh);skin.BakeMesh(mesh,false);
                    }
                    else {var mf=r.GetComponent<MeshFilter>();if(mf)mesh=mf.sharedMesh;}
                    Need(mesh&&mesh.vertexCount>0,"missing geometry "+r.name);
                    var go=new GameObject("NN GPU Mesh "+r.name);SceneManager.MoveGameObjectToScene(go,scene);
                    go.transform.SetParent(NNAvatarOptimizerParity.GeometryTransform(r.transform,scene,transforms),false);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var dst=go.AddComponent<MeshRenderer>();var a=r.sharedMaterials;
                    var b=a.Select(m=>m&&copies.TryGetValue(m,out var opt)?opt:m).ToArray();
                    slots+=a.Zip(b,(x,y)=>x!=y?1:0).Sum();
                    dst.sharedMaterials=a;dst.sortingLayerID=r.sortingLayerID;dst.sortingOrder=r.sortingOrder;
                    dst.lightProbeUsage=LightProbeUsage.Off;dst.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    dst.shadowCastingMode=ShadowCastingMode.Off;dst.receiveShadows=false;
                    entries.Add(new Entry{Renderer=dst,Original=a,Optimized=b});
                    if(!hasBounds){bounds=dst.bounds;hasBounds=true;}else bounds.Encapsulate(dst.bounds);
                }
                Need(slots>0&&hasBounds,"no optimized slots");
                var goCam=new GameObject("NN GPU Camera",typeof(Camera));SceneManager.MoveGameObjectToScene(goCam,scene);
                cam=goCam.GetComponent<Camera>();cam.scene=scene;cam.enabled=false;
                float radius=Mathf.Max(.1f,bounds.extents.magnitude);
                cam.orthographic=true;cam.orthographicSize=radius*1.12f;cam.aspect=1;
                cam.nearClipPlane=.01f;cam.farClipPlane=radius*8+1;
                cam.transform.position=bounds.center+root.transform.forward*(radius*3+.1f);
                cam.transform.LookAt(bounds.center,Vector3.up);
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.035f,.045f,.06f,1);
                cam.renderingPath=RenderingPath.Forward;cam.allowHDR=true;cam.allowMSAA=false;cam.allowDynamicResolution=false;
                cam.useOcclusionCulling=false;
                for(int i=0;i<2;i++)
                {
                    var go=new GameObject("NN GPU Light",typeof(Light));SceneManager.MoveGameObjectToScene(go,scene);
                    var l=go.GetComponent<Light>();l.type=LightType.Directional;l.intensity=i==0?.8f:.15f;l.renderMode=LightRenderMode.ForcePixel;l.shadows=LightShadows.None;
                    go.transform.rotation=Quaternion.Euler(i==0?30:15,i==0?-40:140,0);
                }
                // Warm both shaders and check full-frame parity before enabling timing.
                foreach(int size in new[]{512,1024})
                {
                    MakeRT(size);
                    SetMode("A");var a=Capture();
                    SetMode("B");var b=Capture();
                    SetMode("E");var e=Capture();
                    SetMode("A");var repeat=Capture();
                    float max=0,rep=0;int visible=0,invalid=0;
                    for(int i=0;i<a.Length;i++)
                    {
                        if(!Finite(a[i])||!Finite(b[i])||!Finite(e[i])||!Finite(repeat[i])){invalid++;continue;}
                        max=Mathf.Max(max,Diff(a[i],b[i]));rep=Mathf.Max(rep,Diff(a[i],repeat[i]));
                        if(Diff(a[i],e[i])>.02f)visible++;
                    }
                    bool ok=invalid==0&&visible>500&&max<=.001f&&rep<=.001f&&failure==null;
                    Debug.Log("NN AVATAR GPU PARITY "+(ok?"PASS":"HOLD")+" / "+size+" / max="+max.ToString("F6")+" / repeat="+rep.ToString("F6")+" / visible="+visible+" / invalid="+invalid);
                    Need(ok,"preflight parity/visibility failed");
                }
                oldProfiler=Profiler.enabled;oldArea=Profiler.GetAreaEnabled(ProfilerArea.GPU);profilerChanged=true;
                Profiler.SetAreaEnabled(ProfilerArea.GPU,true);Profiler.enabled=true;
                marker=CustomSampler.Create("NN Avatar GPU Camera Interval",true);
                recorder=marker.GetRecorder();Need(recorder.isValid,"GPU marker invalid");
                // Native camera renders opaque, outline, additive and transparent passes between these events.
                // Cross-buffer GPU scope is backend-dependent: sample count, empty controls and repeat gates
                // must pass; never replace missing GPU time with CPU or wall clock time.
                begin=new CommandBuffer{name="NN Avatar GPU Begin"};begin.BeginSample(marker);
                end=new CommandBuffer{name="NN Avatar GPU End"};end.EndSample(marker);
                cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);
                cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,end);
                Debug.Log("NN AVATAR GPU START / "+SystemInfo.graphicsDeviceName+" / candidates="+copies.Count+" / slots="+slots+
                    " / renderers="+entries.Count+" / active nonmesh excluded="+(active.Length-renderers.Length)+" / clips="+clips.Length+
                    " / single camera forward interval / static mesh / no shadows");
                BeginPhase();running=true;EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;
            }
            catch(Exception ex){Stop("NN AVATAR GPU HOLD / "+ex.Message);}
        }
        static float Diff(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        static bool Finite(Color c)=>!float.IsNaN(c.r)&&!float.IsInfinity(c.r)&&!float.IsNaN(c.g)&&!float.IsInfinity(c.g)&&!float.IsNaN(c.b)&&!float.IsInfinity(c.b)&&!float.IsNaN(c.a)&&!float.IsInfinity(c.a);
        Color[] Capture()
        {
            var prev=RenderTexture.active;bool old=ShaderUtil.allowAsyncCompilation;Texture2D t=null;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;cam.Render();RenderTexture.active=rt;
                t=new Texture2D(rt.width,rt.height,TextureFormat.RGBAFloat,false,true);
                t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);t.Apply(false,false);return t.GetPixels();
            }
            finally{ShaderUtil.allowAsyncCompilation=old;RenderTexture.active=prev;if(t)Object.DestroyImmediate(t);}
        }
        void MakeRT(int size)
        {
            if(rt&&rt.width==size)return;
            if(rt){cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);}
            rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            rt.antiAliasing=1;rt.useMipMap=false;Need(rt.Create(),"RT creation failed");cam.targetTexture=rt;
        }
        void SetMode(string mode)
        {
            foreach(var e in entries){e.Renderer.enabled=mode!="E";e.Renderer.sharedMaterials=mode=="B"?e.Optimized:e.Original;}
        }
        void BeginPhase()
        {
            recorder.enabled=false;MakeRT(Blocks[phase].Size);SetMode(Blocks[phase].Mode);
            samples.Clear();frames=0;lastFrame=Time.frameCount;deadline=EditorApplication.timeSinceStartup+90;
            recorder.enabled=true;
        }
        void OnLog(string msg,string stack,LogType type)
        {
            if(failure==null&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert||
                msg.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0||msg.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0))failure=msg;
        }
        void Tick()
        {
            if(!running)return;
            try
            {
                Need(failure==null,failure);
                Need(EditorApplication.isPlaying&&!EditorApplication.isPaused&&Profiler.enabled&&Profiler.GetAreaEnabled(ProfilerArea.GPU),"Play/GPU profiling stopped");
                Need(EditorApplication.timeSinceStartup<deadline,"GPU sample timeout / phase="+Blocks[phase].Label+" / count="+recorder.gpuSampleBlockCount+" / ns="+recorder.gpuElapsedNanoseconds+" / samples="+samples.Count);
                if(Time.frameCount!=lastFrame)
                {
                    lastFrame=Time.frameCount;frames++;
                    if(frames>Warmup&&recorder.gpuSampleBlockCount==1&&recorder.gpuElapsedNanoseconds>0)
                        samples.Add(recorder.gpuElapsedNanoseconds/1000000.0);
                    if(samples.Count>=Samples){Report();return;}
                    cam.Render();
                }
                status="測定 "+(phase+1)+"/"+Blocks.Length+" / "+Blocks[phase].Size+" "+Blocks[phase].Label+" / "+samples.Count+"/"+Samples+" samples";
                EditorApplication.QueuePlayerLoopUpdate();Repaint();
            }
            catch(Exception e){Stop("NN AVATAR GPU HOLD / "+e.Message);}
        }
        static double Median(IEnumerable<double> src){var a=src.OrderBy(x=>x).ToArray();return (a[(a.Length-1)/2]+a[a.Length/2])*.5;}
        static double Drift(double a,double b)=>100*Math.Abs(a-b)/Math.Max(.000001,(a+b)*.5);
        void Report()
        {
            var a=samples.OrderBy(x=>x).ToArray();double m=Median(a),spread=100*(a[57]-a[6])/Math.Max(.000001,m);
            medians.Add(m);spreads.Add(spread);
            Debug.Log("NN AVATAR GPU BLOCK / "+Blocks[phase].Size+" / "+Blocks[phase].Label+" / samples="+a.Length+
                " / median ms="+m.ToString("F6")+" / p10="+a[6].ToString("F6")+" / p90="+a[57].ToString("F6")+" / spread="+spread.ToString("F2")+"%");
            if(++phase<Blocks.Length){BeginPhase();return;}
            bool valid=true,improved=true;
            for(int i=0;i<2;i++)
            {
                int o=i*7;double aa=Drift(medians[o+1],medians[o+2]);
                double a1=medians[o+(i==0?3:4)],a2=medians[o+(i==0?6:5)];
                double b1=medians[o+(i==0?4:3)],b2=medians[o+(i==0?5:6)];
                double am=(a1+a2)*.5,bm=(b1+b2)*.5;
                double baseline=(medians[o+1]+medians[o+2])*.5;
                double drift=Math.Max(Drift(a1,a2),Drift(b1,b2)),baseDrift=Drift(am,baseline);
                double empty=medians[o],control=100*(baseline-empty)/Math.Max(.000001,baseline);
                double spreadMax=spreads.Skip(o+1).Take(6).Max();
                double gain=100*(am-bm)/am;
                double noise=Math.Max(2,Math.Max(aa,Math.Max(drift,Math.Max(baseDrift,spreadMax))));
                bool ok=aa<=10&&drift<=10&&baseDrift<=10&&spreadMax<=20&&control>=20&&baseline-empty>=.02;
                bool gainClear=ok&&gain>noise;valid&=ok;improved&=gainClear;
                Debug.Log("NN AVATAR GPU RESULT "+(ok?"MEASURED":"HOLD")+" / "+(i==0?512:1024)+" / A ms="+am.ToString("F6")+" / B ms="+bm.ToString("F6")+
                    " / reduction="+gain.ToString("F2")+"% / AA drift="+aa.ToString("F2")+"% / repeat drift="+drift.ToString("F2")+
                    "% / baseline drift="+baseDrift.ToString("F2")+"% / spread="+spreadMax.ToString("F2")+"% / empty control="+control.ToString("F2")+
                    "% / conservative noise gate="+noise.ToString("F2")+"% / improvement beyond gate="+gainClear);
            }
            Stop("NN AVATAR GPU COMPLETE "+(!valid?"HOLD":improved?"MEASURED IMPROVEMENT":"MEASURED NO CLEAR IMPROVEMENT")+
                " / candidates="+copies.Count+" / slots="+slots+" / static single-view forward interval; not VRChat FPS");
        }
        void Stop(string message)
        {
            running=false;EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;Application.logMessageReceived-=OnLog;
            if(recorder!=null)recorder.enabled=false;recorder=null;
            if(cam){if(begin!=null)cam.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);if(end!=null)cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,end);cam.targetTexture=null;}
            if(begin!=null){begin.Release();begin=null;}if(end!=null){end.Release();end=null;}
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);scene=default;cam=null;
            if(rt){rt.Release();Object.DestroyImmediate(rt);}rt=null;
            foreach(var m in copies.Values)if(m)Object.DestroyImmediate(m);copies.Clear();
            foreach(var m in meshes)if(m)Object.DestroyImmediate(m);meshes.Clear();entries.Clear();
            if(profilerChanged){profilerChanged=false;Profiler.SetAreaEnabled(ProfilerArea.GPU,oldArea);Profiler.enabled=oldProfiler;}
            status=message;Debug.Log(message);Repaint();
        }
        void PlayChanged(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode&&running)Stop("NN AVATAR GPU HOLD / exited Play Mode");}
        void OnDisable(){if(running||profilerChanged||scene.IsValid())Stop("NN AVATAR GPU HOLD / window closed");}
    }
}
#endif
