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
        const int Warmup=90, Samples=64, MaxMeasuredFrames=600;
        const string Revision="alpha.117";
        const int ProbeWarmup=30, ProbeAttempts=48;
        static readonly string[] ProbeNames={"reference 64 draws","reference 256 draws R1","reference 256 draws R2","avatar A with reference"};
        readonly List<double> probeReferenceMs=new List<double>();
        readonly List<double> frameGpuSamples=new List<double>(),frameGpuMedians=new List<double>(),frameGpuSpreads=new List<double>();
        readonly FrameTiming[] frameTiming=new FrameTiming[1];
        bool frameTimingEnabled;
        ulong lastFrameTimestamp;
        readonly List<double> probeRates=new List<double>();
        bool probing,diagnosticOnly;
        int probeIndex,probeCameraCount,probeOriginalRate,probeEnvironmentChanges;
        const double InactivityLimit=60, PhaseLimit=300;
        const int ReferenceDraws=256, WeakReferenceDraws=64;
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
            new Block(512,"R","reference start"),new Block(512,"A","AA1"),new Block(512,"A","AA2"),
            new Block(512,"A","ABBA A1"),new Block(512,"B","ABBA B1"),new Block(512,"B","ABBA B2"),new Block(512,"A","ABBA A2"),
            new Block(512,"B","BAAB B1"),new Block(512,"A","BAAB A1"),new Block(512,"A","BAAB A2"),new Block(512,"B","BAAB B2"),new Block(512,"R","reference end"),
            new Block(1024,"R","reference start"),new Block(1024,"A","AA1"),new Block(1024,"A","AA2"),
            new Block(1024,"B","BAAB B1"),new Block(1024,"A","BAAB A1"),new Block(1024,"A","BAAB A2"),new Block(1024,"B","BAAB B2"),
            new Block(1024,"A","ABBA A1"),new Block(1024,"B","ABBA B1"),new Block(1024,"B","ABBA B2"),new Block(1024,"A","ABBA A2"),new Block(1024,"R","reference end")
        };
        readonly List<Entry> entries=new List<Entry>();
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly Dictionary<Material,Material> copies=new Dictionary<Material,Material>();
        readonly Dictionary<Material,Material> frozenOriginals=new Dictionary<Material,Material>();
        readonly List<Camera> suspendedCameras=new List<Camera>();
        readonly List<double> frameIntervals=new List<double>();
        bool pacingChanged;
        int oldTargetRate;
        double previousFrameAt;
        readonly List<double> samples=new List<double>(),medians=new List<double>(),spreads=new List<double>();
        Scene scene;
        Camera cam;
        RenderTexture rt;
        CommandBuffer begin,end;
        Material referenceMaterial;
        Mesh referenceMesh;
        Matrix4x4 referenceMatrix;
        CustomSampler referenceMarker;
        Recorder referenceRecorder;
        CustomSampler marker;
        Recorder recorder;
        GameObject root;
        bool running,profilerChanged,oldProfiler,oldArea;
        int phase,frames,lastFrame,slots,zeroNs,wrongCount,referenceInvalid,submitted;
        double deadline,lastValid;
        readonly List<double> referenceSamples=new List<double>();
        readonly List<double> referenceMedians=new List<double>();
        readonly List<double> acceptedRates=new List<double>();
        string failure,status="Play Modeでアバターを選択して開始してください。";
        internal static void Open()
        {
            var w=GetWindow<NNAvatarOptimizerGPU>("NN Avatar GPU");w.minSize=new Vector2(420,300);
            if(!w.running)w.root=Selection.activeGameObject;
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("実アバター GPU負荷比較 / "+Revision,EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("複製・検証用プロジェクトを使用。Play Mode中の静止メッシュを一時シーンに再構築します。Profilerの対象はPlaymode、Deep ProfileはOFF、Graphics JobsはOFF。基準描画64/256回の負荷差を確認します。フレームレート・カメラ設定は変更しません。Frame Timing Statsが有効ならフレーム全体のGPU時間も補助測定します。Sceneビューを閉じ、他のGPU使用アプリを停止してください。影・FX・VR・スキニングは測定外。",MessageType.Info);
            using(new EditorGUI.DisabledScope(running))
            {
                root=(GameObject)EditorGUILayout.ObjectField("アバター",root,typeof(GameObject),true);
                if(GUILayout.Button("Hierarchyの選択を使用"))root=Selection.activeGameObject;
            }
            EditorGUILayout.LabelField(status,EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(running||!root||EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("専用Windowsベンチマーク作成（Edit Mode）"))NNStandaloneBenchmarkBuilder.Build(root);
            EditorGUILayout.HelpBox("専用ベンチマークを優先してください。複製プロジェクトのEdit Modeで作成し、Unity終了後にBuild_Benchmark.cmdを実行し、成功後Run_Benchmark.cmdを実行します。旧Editor測定は参考用です。",MessageType.Info);
            if(running){if(GUILayout.Button("中断"))Stop("NN AVATAR GPU HOLD / cancelled");}
            else using(new EditorGUI.DisabledScope(!root||!EditorApplication.isPlaying||EditorApplication.isPaused))
            {
                if(GUILayout.Button("短時間診断のみ"))StartTest(true);
                if(GUILayout.Button("GPU測定開始（短時間診断付き）"))StartTest(false);
            }
        }
        static void Need(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        void StartTest(bool onlyDiagnostic)
        {
            if(!EditorUtility.DisplayDialog("NN Avatar GPU","現在の姿勢を固定した一時メッシュで測定します。元マテリアルは変更しません。カメラとフレームレートは変更せず、基準描画の負荷差を確認してから本測定します。","開始","キャンセル"))return;
            try
            {
                Need(root&&!EditorUtility.IsPersistent(root)&&root.scene.IsValid(),"select scene avatar");
                Need(EditorApplication.isPlaying&&!EditorApplication.isPaused,"unpaused Play Mode required");
                Need(GraphicsSettings.currentRenderPipeline==null&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Built-in DX11 required");
                Need(SystemInfo.supportsGpuRecorder&&!PlayerSettings.graphicsJobs,"GPU recorder unsupported or Graphics Jobs enabled");
                Need(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat),"HDR render target unsupported");
                failure=null;phase=0;slots=0;medians.Clear();spreads.Clear();referenceMedians.Clear();acceptedRates.Clear();
                probing=true;diagnosticOnly=onlyDiagnostic;probeIndex=0;probeRates.Clear();probeReferenceMs.Clear();frameGpuMedians.Clear();frameGpuSpreads.Clear();lastFrameTimestamp=0;probeOriginalRate=Application.targetFrameRate;
                frameTimingEnabled=FrameTimingManager.IsFeatureEnabled();
                Debug.Log("NN AVATAR GPU FRAME TIMING / enabled="+frameTimingEnabled+" / whole frame diagnostic, not camera scope");
                Debug.Log("NN AVATAR GPU REVISION / "+Revision+" / four workload calibration probes then optional 24 blocks / original environment / raw sample gates unchanged");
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
                    var dst=go.AddComponent<MeshRenderer>();var source=r.sharedMaterials;
                    foreach(var m in source.Where(m=>m).Distinct())
                        if(!frozenOriginals.ContainsKey(m))frozenOriginals.Add(m,new Material(m));
                    var a=source.Select(m=>m?frozenOriginals[m]:null).ToArray();
                    var b=source.Select(m=>m&&copies.TryGetValue(m,out var opt)?opt:m?frozenOriginals[m]:null).ToArray();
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
                Debug.Log("NN AVATAR GPU ENVIRONMENT / normal Game cameras="+ActiveGameCameras()+" / target="+Application.targetFrameRate+" / vsync="+QualitySettings.vSyncCount);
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
                // A small, always-present corner reference draw is identical in R/A/B.
                // It is outside the avatar bounding sphere in this orthographic view.
                // Keep the empty visibility control above, but do not time an empty interval.
                var refShader=Shader.Find("Unlit/Color");
                Need(refShader&&refShader.isSupported,"reference shader unavailable");
                referenceMaterial=new Material(refShader);referenceMaterial.SetColor("_Color",new Color(.18f,.35f,.65f,1));
                referenceMesh=new Mesh{name="NN GPU Reference Quad"};
                referenceMesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
                referenceMesh.triangles=new[]{0,1,2,0,2,3};referenceMesh.RecalculateBounds();referenceMesh.RecalculateNormals();
                float s=cam.orthographicSize;
                var referencePosition=cam.transform.position+cam.transform.forward*(radius*.4f+.1f)+
                    (cam.transform.right+cam.transform.up)*(s*.85f);
                referenceMatrix=Matrix4x4.TRS(referencePosition,cam.transform.rotation,Vector3.one*(s*.10f));
                marker=CustomSampler.Create("NN Avatar GPU Camera Interval 114",true);
                referenceMarker=CustomSampler.Create("NN Avatar GPU Reference Draw 114",true);
                referenceRecorder=referenceMarker.GetRecorder();Need(referenceRecorder.isValid,"reference GPU marker invalid");
                recorder=marker.GetRecorder();Need(recorder.isValid,"GPU marker invalid");
                // Native camera renders opaque, outline, additive and transparent passes between these events.
                // Cross-buffer GPU scope is backend-dependent: sample count, empty controls and repeat gates
                // must pass; never replace missing GPU time with CPU or wall clock time.
                begin=new CommandBuffer{name="NN Avatar GPU Begin"};BuildReference(ReferenceDraws);
                end=new CommandBuffer{name="NN Avatar GPU End"};end.EndSample(marker);
                cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);
                cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,end);
                Debug.Log("NN AVATAR GPU START / "+SystemInfo.graphicsDeviceName+" / candidates="+copies.Count+" / slots="+slots+
                    " / renderers="+entries.Count+" / active nonmesh excluded="+(active.Length-renderers.Length)+" / clips="+clips.Length+
                    " / single camera forward interval / static mesh / no shadows");
                // Verify the timed reference is actually visible and does not change A/B parity.
                foreach(int size in new[]{512,1024})
                {
                    MakeRT(size);SetMode("R");var withReference=Capture();SetMode("E");
                    cam.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,end);
                    Color[] withoutReference;
                    try{withoutReference=Capture();}
                    finally{cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha,end);}
                    int changed=withReference.Zip(withoutReference,(x,y)=>Diff(x,y)>.02f?1:0).Sum();
                    SetMode("A");var a=Capture();SetMode("B");var b=Capture();
                    float max=0;int invalid=0;
                    for(int i=0;i<a.Length;i++) {if(!Finite(a[i])||!Finite(b[i]))invalid++;else max=Mathf.Max(max,Diff(a[i],b[i]));}
                    bool ok=changed>20&&invalid==0&&max<=.001f&&failure==null;
                    Debug.Log("NN AVATAR GPU REFERENCE CONTROL "+(ok?"PASS":"HOLD")+" / "+size+" / changed="+changed+" / timed parity max="+max.ToString("F6"));
                    Need(ok,"fixed reference visibility or timed parity failed");
                }
                BeginProbe();running=true;EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=PlayChanged;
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
            foreach(var e in entries){e.Renderer.enabled=mode!="E"&&mode!="R";e.Renderer.sharedMaterials=mode=="B"?e.Optimized:e.Original;}
        }
        int ActiveGameCameras()=>Camera.allCameras.Count(x=>x&&x!=cam&&x.cameraType==CameraType.Game&&x.enabled);
        void RestoreEnvironment()
        {
            foreach(var other in suspendedCameras)if(other)other.enabled=true;
            suspendedCameras.Clear();
            if(pacingChanged){pacingChanged=false;Application.targetFrameRate=oldTargetRate;}
        }
        void BuildReference(int draws)
        {
            begin.Clear();begin.BeginSample(marker);begin.BeginSample(referenceMarker);
            for(int i=0;i<draws;i++)begin.DrawMesh(referenceMesh,referenceMatrix,referenceMaterial,0,0);
            begin.EndSample(referenceMarker);
        }
        void ResetReadings(double limit)
        {
            samples.Clear();referenceSamples.Clear();frameIntervals.Clear();frameGpuSamples.Clear();
            previousFrameAt=EditorApplication.timeSinceStartup;
            frames=zeroNs=wrongCount=referenceInvalid=submitted=0;lastFrame=Time.frameCount;
            lastValid=previousFrameAt;deadline=lastValid+limit;
        }
        void BeginProbe()
        {
            recorder.enabled=false;referenceRecorder.enabled=false;
            RestoreEnvironment();
            BuildReference(probeIndex==0?WeakReferenceDraws:ReferenceDraws);
            MakeRT(512);SetMode(probeIndex==3?"A":"R");
            probeCameraCount=ActiveGameCameras();probeEnvironmentChanges=0;
            ResetReadings(60);
            Debug.Log("NN AVATAR GPU PROBE START / "+ProbeNames[probeIndex]+" / active Game cameras="+probeCameraCount+
                " / disabled cameras="+suspendedCameras.Count+" / target="+Application.targetFrameRate+
                " / original target="+probeOriginalRate+" / attempts="+ProbeAttempts);
            recorder.enabled=true;referenceRecorder.enabled=true;
        }
        void ReportProbe()
        {
            int attempts=Math.Max(0,frames-ProbeWarmup);
            double rate=100.0*samples.Count/Math.Max(1,attempts);
            bool environmentOK=probeEnvironmentChanges==0&&ActiveGameCameras()==probeCameraCount&&
                Application.targetFrameRate==probeOriginalRate;
            bool applied=true;
            bool ok=attempts==ProbeAttempts&&rate>=70&&environmentOK;
            probeRates.Add(ok?rate:-1);probeReferenceMs.Add(referenceSamples.Count>0?Median(referenceSamples):0);
            Debug.Log("NN AVATAR GPU PROBE "+(!applied?"N/A":ok?"PASS":"HOLD")+" / "+ProbeNames[probeIndex]+
                " / valid="+samples.Count+"/"+attempts+" / rate="+rate.ToString("F2")+"% / wrong count="+wrongCount+
                " / zero ns="+zeroNs+" / reference invalid="+referenceInvalid+" / environment changes="+probeEnvironmentChanges+
                " / interval median ms="+(samples.Count>0?Median(samples).ToString("F6"):"n/a")+
                " / reference median ms="+(referenceSamples.Count>0?Median(referenceSamples).ToString("F6"):"n/a")+
                " / frame median ms="+(frameIntervals.Count>0?Median(frameIntervals).ToString("F3"):"n/a"));
            RestoreEnvironment();
            if(++probeIndex<ProbeNames.Length){BeginProbe();return;}
            probing=false;
            double weak=probeReferenceMs[0],strong=(probeReferenceMs[1]+probeReferenceMs[2])*.5;
            double scaling=weak>0?strong/weak:0;
            double repeat=Drift(probeReferenceMs[1],probeReferenceMs[2]);
            bool baselineOK=probeRates.All(x=>x>=70)&&weak>0&&strong>=.02&&scaling>=2&&repeat<=20;
            Debug.Log("NN AVATAR GPU PROBE COMPLETE "+(baselineOK?"BASELINE READY":"BASELINE HOLD")+
                " / valid rates="+string.Join(",",probeRates.Select(x=>x.ToString("F2")))+
                " / weak ms="+weak.ToString("F6")+" / strong ms="+strong.ToString("F6")+" / scaling="+scaling.ToString("F2")+
                " / strong repeat drift="+repeat.ToString("F2")+"% / require strong >=.02ms, scaling >=2, repeat <=20%; no speed conclusion");
            if(diagnosticOnly||!baselineOK){Stop("NN AVATAR GPU "+(baselineOK?"DIAGNOSTIC COMPLETE":"HOLD / calibration failed")+" / "+Revision);return;}
            phase=0;BeginPhase();
        }
        void BeginPhase()
        {
            recorder.enabled=false;referenceRecorder.enabled=false;MakeRT(Blocks[phase].Size);SetMode(Blocks[phase].Mode);
            RestoreEnvironment();ResetReadings(PhaseLimit);
            recorder.enabled=true;referenceRecorder.enabled=true;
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
                // Other Game cameras remain enabled for normal measurement.
                double now=EditorApplication.timeSinceStartup;
                int warm=probing?ProbeWarmup:Warmup;
                if(probing&&now>=deadline){ReportProbe();return;}
                Need(now<deadline&&(probing||now-lastValid<InactivityLimit)&&frames<warm+MaxMeasuredFrames,
                    "GPU sample limit / phase="+(probing?ProbeNames[probeIndex]:Blocks[phase].Label)+" / frames="+frames+" / submitted="+submitted+
                    " / valid="+samples.Count+" / zero ns="+zeroNs+" / wrong count="+wrongCount+" / reference invalid="+referenceInvalid+
                    " / interval count="+recorder.gpuSampleBlockCount+" / interval ns="+recorder.gpuElapsedNanoseconds+
                    " / reference count="+referenceRecorder.gpuSampleBlockCount+" / reference ns="+referenceRecorder.gpuElapsedNanoseconds);
                if(Time.frameCount!=lastFrame)
                {
                    lastFrame=Time.frameCount;frames++;
                    if(probing&&(ActiveGameCameras()!=probeCameraCount||Application.targetFrameRate!=probeOriginalRate))probeEnvironmentChanges++;
                    if(frames>warm)frameIntervals.Add((now-previousFrameAt)*1000);
                    if(frameTimingEnabled)
                    {
                        FrameTimingManager.CaptureFrameTimings();
                        if(FrameTimingManager.GetLatestTimings(1,frameTiming)>0)
                        {
                            var f=frameTiming[0];
                            if(f.frameStartTimestamp>lastFrameTimestamp)
                            {
                                lastFrameTimestamp=f.frameStartTimestamp;
                                if(frames>warm&&f.gpuFrameTime>0&&!double.IsNaN(f.gpuFrameTime)&&!double.IsInfinity(f.gpuFrameTime))frameGpuSamples.Add(f.gpuFrameTime);
                            }
                        }
                    }
                    previousFrameAt=now;
                    if(frames>warm)
                    {
                        long ns=recorder.gpuElapsedNanoseconds,rns=referenceRecorder.gpuElapsedNanoseconds;
                        bool intervalOK=recorder.gpuSampleBlockCount==1&&ns>0;
                        bool referenceOK=referenceRecorder.gpuSampleBlockCount==1&&rns>0;
                        if(recorder.gpuSampleBlockCount!=1)wrongCount++;
                        else if(ns<=0)zeroNs++;
                        if(!referenceOK)referenceInvalid++;
                        // Both scopes are mandatory; the inner reference must not exceed the enclosing interval.
                        if(intervalOK&&referenceOK&&rns<=ns)
                        {samples.Add(ns/1000000.0);referenceSamples.Add(rns/1000000.0);lastValid=now;}
                        else if(intervalOK&&referenceOK)referenceInvalid++;
                    }
                    else lastValid=now;
                    if(probing&&frames>=warm+ProbeAttempts){ReportProbe();return;}
                    if(!probing&&samples.Count>=Samples){Report();return;}
                    if(!probing&&frames>=warm+96&&100.0*samples.Count/Math.Max(1,frames-warm)<50)
                    {Stop("NN AVATAR GPU HOLD / early low valid rate / phase="+Blocks[phase].Label+" / valid="+samples.Count+"/"+(frames-warm)+" / wrong count="+wrongCount+" / zero ns="+zeroNs+" / reference invalid="+referenceInvalid);return;}
                    cam.Render();submitted++;
                }
                status=probing?"短時間診断 "+(probeIndex+1)+"/"+ProbeNames.Length+" / "+ProbeNames[probeIndex]+" / "+Math.Max(0,frames-warm)+"/"+ProbeAttempts+" / valid="+samples.Count:"測定 "+(phase+1)+"/"+Blocks.Length+" / "+Blocks[phase].Size+" "+Blocks[phase].Label+" / "+samples.Count+"/"+Samples+" samples / zero="+zeroNs+" / count="+wrongCount+" / ref invalid="+referenceInvalid;
                EditorApplication.QueuePlayerLoopUpdate();Repaint();
            }
            catch(Exception e){Stop("NN AVATAR GPU HOLD / "+e.Message);}
        }
        static double Median(IEnumerable<double> src){var a=src.OrderBy(x=>x).ToArray();return (a[(a.Length-1)/2]+a[a.Length/2])*.5;}
        static double Drift(double a,double b)=>100*Math.Abs(a-b)/Math.Max(.000001,(a+b)*.5);
        void Report()
        {
            var a=samples.OrderBy(x=>x).ToArray();double m=Median(a),spread=100*(a[57]-a[6])/Math.Max(.000001,m);
            medians.Add(m);spreads.Add(spread);referenceMedians.Add(Median(referenceSamples));
            double accepted=100.0*samples.Count/Math.Max(1,frames-Warmup);acceptedRates.Add(accepted);
            var fg=frameGpuSamples.OrderBy(x=>x).ToArray();
            double fm=fg.Length>=32?Median(fg):0,fs=fm>0?100*(fg[(fg.Length-1)*9/10]-fg[(fg.Length-1)/10])/fm:double.PositiveInfinity;
            frameGpuMedians.Add(fm);frameGpuSpreads.Add(fs);
            Debug.Log("NN AVATAR GPU FRAME BLOCK / "+Blocks[phase].Size+" / "+Blocks[phase].Label+" / unique valid frames="+fg.Length+" / median ms="+fm.ToString("F6")+" / spread="+fs.ToString("F2")+"% / whole frame, diagnostic only");
            Debug.Log("NN AVATAR GPU BLOCK / "+Blocks[phase].Size+" / "+Blocks[phase].Label+" / samples="+a.Length+
                " / median ms="+m.ToString("F6")+" / p10="+a[6].ToString("F6")+" / p90="+a[57].ToString("F6")+" / spread="+spread.ToString("F2")+"% / valid rate="+accepted.ToString("F2")+"% / frames="+frames+" / zero ns="+zeroNs+
                " / wrong count="+wrongCount+" / reference invalid="+referenceInvalid+" / reference median ms="+referenceMedians.Last().ToString("F6")+" / editor frame interval median ms="+Median(frameIntervals).ToString("F3"));
            if(spread>20&&Blocks[phase].Mode!="R")Debug.Log("NN AVATAR GPU VARIABILITY / "+Blocks[phase].Label+" / raw spread exceeds 20%; retained without filtering");
            if(++phase<Blocks.Length){BeginPhase();return;}
            bool valid=true,improved=true,corroborated=true;
            for(int i=0;i<2;i++)
            {
                int o=i*12;
                double aa=Drift(medians[o+1],medians[o+2]);
                var group=Blocks.Skip(o+3).Take(8).Select((block,index)=>new{block,index=o+3+index}).ToArray();
                var av=group.Where(x=>x.block.Mode=="A").Select(x=>medians[x.index]).ToArray();
                var bv=group.Where(x=>x.block.Mode=="B").Select(x=>medians[x.index]).ToArray();
                double am=av.Average(),bm=bv.Average(),baseline=(medians[o+1]+medians[o+2])*.5;
                double drift=Math.Max(Drift(av.Min(),av.Max()),Drift(bv.Min(),bv.Max()));
                double baseDrift=Drift(am,baseline);
                double reference=(medians[o]+medians[o+11])*.5,control=100*(baseline-reference)/Math.Max(.000001,baseline);
                double refRepeat=Drift(medians[o],medians[o+11]);
                var refs=referenceMedians.Skip(o).Take(12).ToArray();
                double referenceDrift=100*(refs.Max()-refs.Min())/Math.Max(.000001,Median(refs));
                double minAccepted=acceptedRates.Skip(o).Take(12).Min();
                double spreadMax=spreads.Skip(o+1).Take(10).Max();
                double gain=100*(am-bm)/am;
                double[] orderGains=new double[2];
                for(int j=0;j<2;j++)
                {
                    var order=group.Skip(j*4).Take(4).ToArray();
                    double oa=order.Where(x=>x.block.Mode=="A").Average(x=>medians[x.index]);
                    double ob=order.Where(x=>x.block.Mode=="B").Average(x=>medians[x.index]);
                    orderGains[j]=100*(oa-ob)/oa;
                }
                double orderDifference=Math.Abs(orderGains[0]-orderGains[1]);
                double noise=Math.Max(2,Math.Max(aa,Math.Max(drift,Math.Max(baseDrift,Math.Max(spreadMax,orderDifference)))));
                var failed=new List<string>();
                if(aa>10)failed.Add("AA");
                if(drift>10)failed.Add("repeat");
                if(baseDrift>10)failed.Add("baseline");
                if(spreadMax>20)failed.Add("raw spread");
                if(control<20||baseline-reference<.02)failed.Add("reference contrast");
                if(referenceDrift>20)failed.Add("inner reference drift");
                if(refRepeat>20)failed.Add("reference start/end");
                if(minAccepted<70)failed.Add("valid rate");
                if(orderDifference>10)failed.Add("order difference");
                bool ok=failed.Count==0;
                bool gainClear=ok&&gain>noise&&orderGains.All(g=>g>noise);valid&=ok;improved&=gainClear;
                Debug.Log("NN AVATAR GPU RESULT "+(ok?"MEASURED":"HOLD")+" / "+(i==0?512:1024)+" / A ms="+am.ToString("F6")+" / B ms="+bm.ToString("F6")+
                    " / reduction="+gain.ToString("F2")+"% / AA drift="+aa.ToString("F2")+"% / repeat drift="+drift.ToString("F2")+
                    "% / baseline drift="+baseDrift.ToString("F2")+"% / spread="+spreadMax.ToString("F2")+"% / fixed reference control="+control.ToString("F2")+
                    "% / reference drift="+referenceDrift.ToString("F2")+"% / min valid rate="+minAccepted.ToString("F2")+
                    "% / reference repeat="+refRepeat.ToString("F2")+"% / first order="+orderGains[0].ToString("F2")+"% / second order="+orderGains[1].ToString("F2")+
                    "% / order difference="+orderDifference.ToString("F2")+"pp / conservative noise gate="+noise.ToString("F2")+"% / improvement beyond gate="+gainClear);
                Debug.Log("NN AVATAR GPU GATES / "+(i==0?512:1024)+" / "+(ok?"PASS":string.Join(", ",failed)));
                var fgA=group.Where(x=>x.block.Mode=="A").Select(x=>frameGpuMedians[x.index]).ToArray();
                var fgB=group.Where(x=>x.block.Mode=="B").Select(x=>frameGpuMedians[x.index]).ToArray();
                bool frameAvailable=frameTimingEnabled&&frameGpuMedians.Skip(o+1).Take(10).All(x=>x>0);
                double fgGain=frameAvailable?100*(fgA.Average()-fgB.Average())/fgA.Average():0;
                double fgAA=frameAvailable?Drift(frameGpuMedians[o+1],frameGpuMedians[o+2]):double.PositiveInfinity;
                double fgRepeat=frameAvailable?Math.Max(Drift(fgA.Min(),fgA.Max()),Drift(fgB.Min(),fgB.Max())):double.PositiveInfinity;
                double fgSpread=frameGpuSpreads.Skip(o+1).Take(10).Max();
                double fgNoise=Math.Max(2,Math.Max(fgAA,Math.Max(fgRepeat,fgSpread)));
                bool frameOK=frameAvailable&&fgAA<=10&&fgRepeat<=10&&fgSpread<=20&&fgGain>fgNoise;
                corroborated&=frameOK;
                Debug.Log("NN AVATAR GPU FRAME CROSSCHECK / "+(i==0?512:1024)+" / "+(!frameAvailable?"UNAVAILABLE":frameOK?"DIRECTION SUPPORT":"INCONCLUSIVE")+
                    " / whole-frame reduction="+fgGain.ToString("F2")+"% / AA="+fgAA.ToString("F2")+"% / repeat="+fgRepeat.ToString("F2")+"% / spread="+fgSpread.ToString("F2")+"% / includes unrelated rendering; not independent hardware validation");
            }
            Stop("NN AVATAR GPU COMPLETE "+(!valid?"HOLD":improved?(corroborated?"MEASURED IMPROVEMENT / whole-frame direction support":"HOLD / camera gain lacks whole-frame corroboration"):"MEASURED NO CLEAR IMPROVEMENT")+
                " / candidates="+copies.Count+" / slots="+slots+" / static single-view forward interval; not VRChat FPS");
        }
        void Stop(string message)
        {
            running=false;EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;Application.logMessageReceived-=OnLog;
            if(recorder!=null)recorder.enabled=false;recorder=null;
            if(referenceRecorder!=null)referenceRecorder.enabled=false;referenceRecorder=null;
            if(cam){if(begin!=null)cam.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque,begin);if(end!=null)cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,end);cam.targetTexture=null;}
            if(begin!=null){begin.Release();begin=null;}if(end!=null){end.Release();end=null;}
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);scene=default;cam=null;
            if(rt){rt.Release();Object.DestroyImmediate(rt);}rt=null;
            if(referenceMaterial)Object.DestroyImmediate(referenceMaterial);referenceMaterial=null;
            if(referenceMesh)Object.DestroyImmediate(referenceMesh);referenceMesh=null;
            foreach(var m in copies.Values)if(m)Object.DestroyImmediate(m);copies.Clear();
            foreach(var m in frozenOriginals.Values)if(m)Object.DestroyImmediate(m);frozenOriginals.Clear();
            foreach(var m in meshes)if(m)Object.DestroyImmediate(m);meshes.Clear();entries.Clear();
            if(profilerChanged){profilerChanged=false;Profiler.SetAreaEnabled(ProfilerArea.GPU,oldArea);Profiler.enabled=oldProfiler;}
            RestoreEnvironment();
            status=message;Debug.Log(message);Repaint();
        }
        void PlayChanged(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode&&running)Stop("NN AVATAR GPU HOLD / exited Play Mode");}
        void OnDisable(){if(running||profilerChanged||scene.IsValid())Stop("NN AVATAR GPU HOLD / window closed");}
    }
}
#endif
