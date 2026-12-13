#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    internal sealed class NNScalarMaskPerformanceWindow : EditorWindow
    {
        const string Menu="ねこねこツール/NN - Toon Shader/開発専用/";
        const string BasePass="Hidden/NNToon_ltspass_opaque";
        const string PackedPass="Hidden/NNToon_ltspass_opaque_scalar_mask_candidate";
        const int Draws=8, Warmup=30, Samples=48, Size=512;
        static readonly string[] MaskNames=NNScalarMaskPackingCandidate.Properties;

        static void RequireDX11()
        {
            if(GraphicsSettings.currentRenderPipeline!=null || SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("Built-in DX11 required");
        }

        static ShaderData.VariantCompileInfo Compile(string name,string passName,string[] keywords)
        {
            var shader=Shader.Find(name);
            if(!shader || !shader.isSupported)throw new InvalidOperationException("Shader unsupported: "+name);
            var data=ShaderUtil.GetShaderData(shader);
            var sub=data.GetSubshader(0);
            for(int i=0;i<sub.PassCount;i++)
            {
                var pass=sub.GetPass(i);
                if(!string.Equals(pass.Name,passName,StringComparison.OrdinalIgnoreCase))continue;
                var info=pass.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment,keywords,
                    UnityEditor.Rendering.ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,Graphics.activeTier);
                if(!info.Success || info.ShaderData==null || info.ShaderData.Length==0 || info.TextureBindings==null || info.TextureBindings.Length==0)
                    throw new InvalidOperationException("No compiled fragment bindings: "+name+" / "+passName+" / "+
                        string.Join(" | ",info.Messages==null?Array.Empty<string>():info.Messages.Select(x=>x.message)));
                return info;
            }
            throw new InvalidOperationException("Pass missing: "+name+" / "+passName);
        }

        [MenuItem(Menu+"マスク統合 参照枠検証")]
        static void BindingAudit()
        {
            if(!EditorUtility.DisplayDialog("NN scalar mask","DX11の指定バリアントをコンパイルして参照枠を比較します。検証用プロジェクトで実行してください。","実行","キャンセル"))return;
            try
            {
                RequireDX11();
                int passed=0;
                foreach(string pass in new[]{"FORWARD","FORWARD_ADD"})
                {
                    var keywords=new[]{"DIRECTIONAL"};
                    var a=Compile(BasePass,pass,keywords);
                    var b=Compile(PackedPass,pass,keywords);
                    var an=a.TextureBindings.Select(t=>t.Name).ToArray();
                    var bn=b.TextureBindings.Select(t=>t.Name).ToArray();
                    int ac=a.TextureBindings.Select(t=>t.Index).Distinct().Count(),bc=b.TextureBindings.Select(t=>t.Index).Distinct().Count();
                    int am=MaskNames.Count(n=>an.Contains(n)),bm=MaskNames.Count(n=>bn.Contains(n));
                    bool packed=bn.Contains("_NNPackedScalarMasks");
                    bool originalPacked=an.Contains("_NNPackedScalarMasks");
                    var otherA=an.Where(n=>!MaskNames.Contains(n)&&n!="_NNPackedScalarMasks").OrderBy(n=>n).ToArray();
                    var otherB=bn.Where(n=>!MaskNames.Contains(n)&&n!="_NNPackedScalarMasks").OrderBy(n=>n).ToArray();
                    bool ok=am==4&&bm==0&&packed&&!originalPacked&&ac-bc==3&&otherA.SequenceEqual(otherB);
                    if(ok)passed++;
                    Debug.Log("SCALAR MASK BINDINGS "+(ok?"PASS":"HOLD")+" / "+pass+" / DIRECTIONAL / "+Graphics.activeTier+
                        " / fragment slots "+ac+" -> "+bc+" / native masks "+am+" -> "+bm+" / packed="+packed+
                        " / other bindings unchanged="+otherA.SequenceEqual(otherB)+" / bytecode "+a.ShaderData.Length+" -> "+b.ShaderData.Length);
                    Debug.Log("BINDINGS A: "+string.Join(", ",a.TextureBindings.Select(t=>t.Name+"@"+t.Index))+
                        "\nBINDINGS B: "+string.Join(", ",b.TextureBindings.Select(t=>t.Name+"@"+t.Index)));
                }
                Debug.Log("SCALAR MASK BINDINGS "+(passed==2?"PASS":"HOLD")+" "+passed+"/2 / selected D3D fragment variants only");
            }
            catch(Exception e){Debug.LogError("SCALAR MASK BINDINGS HOLD: "+e);}
        }

        [MenuItem(Menu+"マスク統合 GPU負荷検証")]
        static void Open()
        {
            GetWindow<NNScalarMaskPerformanceWindow>("NN Mask GPU");
        }

        Scene scene;
        Camera camera;
        RenderTexture rt;
        Material original,candidate;
        Texture2D packed;
        Texture2D[] masks;
        CommandBuffer commands;
        CustomSampler markerA,markerB;
        Recorder recA,recB;
        bool running,profilerChanged,oldProfilerEnabled,oldGpuArea;
        int frames,lastFrame,phase;
        Mesh benchmarkMesh;
        Matrix4x4 benchmarkMatrix;
        int passA,passB;
        readonly List<double> reductions=new List<double>();
        static readonly string[] PhaseNames={"AA control 512 ABBA","AB 512 ABBA","AB 512 BAAB","AB 1024 ABBA"};
        double deadline;
        string status="空の検証用シーンでPlay Modeに入り、検証開始を押してください。";
        readonly List<double> samplesA=new List<double>(),samplesB=new List<double>();
        string failure;

        void OnGUI()
        {
            EditorGUILayout.LabelField("Scalar mask GPU / DX11",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("空の検証用シーンでPlay Modeに入ってください。Profilerの対象はPlaymode、Deep ProfileはOFF。GPU記録は検証中のみ自動有効化します。実アバターFPSではありません。",MessageType.Info);
            EditorGUILayout.LabelField(status,EditorStyles.wordWrappedLabel);
            if(running)
            {
                if(GUILayout.Button("中断"))Stop("SCALAR MASK GPU HOLD / cancelled");
                if(rt)GUILayout.Label(rt,GUILayout.Width(256),GUILayout.Height(256));
            }
            else
            {
                if(!EditorApplication.isPlaying)EditorGUILayout.HelpBox("Unity上部のPlay (▶) を押してから開始してください。",MessageType.Warning);
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying || EditorApplication.isPaused))
                    if(GUILayout.Button("検証開始"))StartTest();
            }
        }

        void StartTest()
        {
            if(!EditorUtility.DisplayDialog("NN GPU test","複製・検証用プロジェクトで実行してください。シーンやアセットは変更しません。","開始","キャンセル"))return;
            try
            {
                RequireDX11();
                if(!SystemInfo.supportsGpuRecorder)throw new InvalidOperationException("GPU Recorder unsupported");
                if(!EditorApplication.isPlaying || EditorApplication.isPaused)throw new InvalidOperationException("Unpaused Play Mode required");
                if(PlayerSettings.graphicsJobs)throw new InvalidOperationException("GPU profiling unsupported with Graphics Jobs enabled");
                oldProfilerEnabled=Profiler.enabled;oldGpuArea=Profiler.GetAreaEnabled(ProfilerArea.GPU);profilerChanged=true;
                Profiler.SetAreaEnabled(ProfilerArea.GPU,true);Profiler.enabled=true;
                samplesA.Clear();samplesB.Clear();reductions.Clear();phase=0;frames=0;lastFrame=-1;failure=null;
                Application.logMessageReceived+=OnLog;
                scene=EditorSceneManager.NewPreviewScene();
                var camGO=new GameObject("NN Mask GPU Camera",typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGO,scene);
                camera=camGO.GetComponent<Camera>();camera.scene=scene;camera.enabled=false;
                camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=.7f;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.04f,.04f,1);
                camera.renderingPath=RenderingPath.Forward;camera.allowHDR=true;camera.allowMSAA=false;camera.aspect=1;
                var lightGO=new GameObject("NN GPU Light",typeof(Light));SceneManager.MoveGameObjectToScene(lightGO,scene);
                var light=lightGO.GetComponent<Light>();light.type=LightType.Directional;light.intensity=.8f;light.renderMode=LightRenderMode.ForcePixel;light.shadows=LightShadows.None;
                lightGO.transform.rotation=Quaternion.Euler(35,-35,0);
                var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);SceneManager.MoveGameObjectToScene(sphere,scene);
                var renderer=sphere.GetComponent<Renderer>();renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var shader=Shader.Find(NNGlobalMaskArrayBuilder.OriginalShader);var target=Shader.Find(NNScalarMaskPackingCandidate.CandidateShader);
                if(!shader||!target||!shader.isSupported||!target.isSupported)throw new InvalidOperationException("Shader unsupported");
                masks=new Texture2D[4];
                for(int ch=0;ch<4;ch++)
                {
                    var t=new Texture2D(256,256,TextureFormat.RGBA32,false,true);masks[ch]=t;
                    t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Repeat;
                    var px=new Color32[256*256];
                    for(int y=0;y<256;y++)for(int x=0;x<256;x++)
                        px[y*256+x]=new Color32((byte)(20+(x*(ch+3)*7+y*(7-ch)*3+ch*43)%190),0,0,255);
                    t.SetPixelData(px,0);t.Apply(false,false);
                }
                packed=NNScalarMaskPackingCandidate.Pack(masks);
                original=new Material(shader);
                original.SetTexture("_MainTex",Texture2D.whiteTexture);original.SetColor("_Color",new Color(.25f,.45f,.65f,1));
                original.SetVector("_MainTexHSVG",new Vector4(.3f,.7f,.75f,1));
                foreach(string n in new[]{"_UseMain2ndTex","_UseMain3rdTex","_UseRimShade"})NNScalarMaskPackingCandidate.SetToggle(original,n,1);
                NNScalarMaskPackingCandidate.SetToggle(original,"_UseShadow",0);
                NNScalarMaskPackingCandidate.SetToggle(original,"_ZTest",(int)CompareFunction.Always);
                NNScalarMaskPackingCandidate.SetToggle(original,"_ZWrite",0);
                original.SetTexture("_Main2ndTex",Texture2D.whiteTexture);original.SetTexture("_Main3rdTex",Texture2D.whiteTexture);
                original.SetColor("_Color2nd",new Color(.8f,.15f,.3f,.7f));original.SetColor("_Color3rd",new Color(.1f,.85f,.25f,.6f));
                original.SetColor("_RimShadeColor",new Color(.1f,.2f,.4f,1));original.SetFloat("_RimShadeBorder",.15f);original.SetFloat("_RimShadeBlur",.6f);
                for(int ch=0;ch<4;ch++)original.SetTexture(MaskNames[ch],masks[ch]);
                candidate=NNGlobalMaskArrayBuilder.CopyTyped(original,target);candidate.SetTexture("_NNPackedScalarMasks",packed);
                renderer.sharedMaterial=original;
                passA=original.FindPass("FORWARD");passB=candidate.FindPass("FORWARD");
                if(passA<0||passB<0)throw new InvalidOperationException("FORWARD pass missing");
                benchmarkMesh=sphere.GetComponent<MeshFilter>().sharedMesh;benchmarkMatrix=sphere.transform.localToWorldMatrix;
                BeginPhase();
                running=true;EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlayModeChange;
            }
            catch(Exception e){Stop("SCALAR MASK GPU HOLD / "+e.Message);}
        }

        void BeginPhase()
        {
                if(recA!=null)recA.enabled=false;if(recB!=null)recB.enabled=false;
                if(commands!=null){camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque,commands);commands.Release();commands=null;}
                if(rt){camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);rt=null;}
                samplesA.Clear();samplesB.Clear();frames=0;lastFrame=-1;
                int size=phase==3?1024:Size;
                rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                rt.antiAliasing=1;rt.useMipMap=false;if(!rt.Create())throw new InvalidOperationException("RT creation failed");camera.targetTexture=rt;
                markerA=CustomSampler.Create("NN Scalar Mask A phase "+phase,true);markerB=CustomSampler.Create("NN Scalar Mask B phase "+phase,true);
                recA=markerA.GetRecorder();recB=markerB.GetRecorder();
                if(!recA.isValid||!recB.isValid)throw new InvalidOperationException("GPU markers invalid");
                commands=new CommandBuffer{name="NN Mask ABBA paired synthetic draws"};
                var bmat=phase==0?original:candidate;int bp=phase==0?passA:passB;
                if(phase==2){AddGroup(markerB,benchmarkMesh,benchmarkMatrix,bmat,bp);AddGroup(markerA,benchmarkMesh,benchmarkMatrix,original,passA);AddGroup(markerA,benchmarkMesh,benchmarkMatrix,original,passA);AddGroup(markerB,benchmarkMesh,benchmarkMatrix,bmat,bp);}
                else{AddGroup(markerA,benchmarkMesh,benchmarkMatrix,original,passA);AddGroup(markerB,benchmarkMesh,benchmarkMatrix,bmat,bp);AddGroup(markerB,benchmarkMesh,benchmarkMatrix,bmat,bp);AddGroup(markerA,benchmarkMesh,benchmarkMatrix,original,passA);}
                camera.AddCommandBuffer(CameraEvent.AfterForwardOpaque,commands);
                bool oldAsync=ShaderUtil.allowAsyncCompilation;
                try{ShaderUtil.allowAsyncCompilation=false;camera.Render();}
                finally{ShaderUtil.allowAsyncCompilation=oldAsync;}
                if(failure!=null)throw new InvalidOperationException(failure);
                recA.enabled=true;recB.enabled=true;
                deadline=EditorApplication.timeSinceStartup+45;
                status="Warmup / "+PhaseNames[phase]+" / "+SystemInfo.graphicsDeviceName;
        }

        void AddGroup(CustomSampler marker,Mesh mesh,Matrix4x4 matrix,Material material,int pass)
        {
            commands.BeginSample(marker);
            for(int i=0;i<Draws;i++)commands.DrawMesh(mesh,matrix,material,0,pass);
            commands.EndSample(marker);
        }

        void OnLog(string message,string trace,LogType type)
        {
            if(failure==null&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert||
               message.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0))failure=message;
        }

        void Tick()
        {
            if(!running)return;
            try
            {
                if(failure!=null)throw new InvalidOperationException(failure);
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||!Profiler.enabled||!Profiler.GetAreaEnabled(ProfilerArea.GPU))throw new InvalidOperationException("Play Mode paused/stopped or GPU recording changed");
                if(EditorApplication.timeSinceStartup>deadline){Stop("SCALAR MASK GPU HOLD / insufficient valid paired samples "+samplesA.Count+" / frames="+frames+" / GPU area="+Profiler.GetAreaEnabled(ProfilerArea.GPU)+" / last block counts="+recA.gpuSampleBlockCount+","+recB.gpuSampleBlockCount+" / last ns="+recA.gpuElapsedNanoseconds+","+recB.gpuElapsedNanoseconds+" / check Profiler target Playmode");return;}
                int frame=Time.frameCount;
                if(frame!=lastFrame)
                {
                    lastFrame=frame;
                    frames++;
                    if(frames>Warmup&&recA.gpuSampleBlockCount==2&&recB.gpuSampleBlockCount==2)
                    {
                        long a=recA.gpuElapsedNanoseconds,b=recB.gpuElapsedNanoseconds;
                        if(a>0&&b>0){samplesA.Add(a/(2.0*Draws*1000000));samplesB.Add(b/(2.0*Draws*1000000));}
                    }
                    if(samplesA.Count>=Samples){Report();return;}
                    camera.Render();
                }
                status="Phase "+(phase+1)+"/4 "+PhaseNames[phase]+" / frame "+frames+" / valid paired samples "+samplesA.Count+"/"+Samples;
                EditorApplication.QueuePlayerLoopUpdate();Repaint();
            }
            catch(Exception e){Stop("SCALAR MASK GPU HOLD / "+e.Message);}
        }

        static double Median(IEnumerable<double> values)
        {
            var v=values.OrderBy(x=>x).ToArray();int n=v.Length;return (v[(n-1)/2]+v[n/2])*.5;
        }
        void Report()
        {
            double a=Median(samplesA),b=Median(samplesB);
            double paired=Median(samplesA.Zip(samplesB,(x,y)=>100*(x-y)/x));
            reductions.Add(paired);
            Debug.Log("SCALAR MASK GPU PHASE "+PhaseNames[phase]+" / samples="+samplesA.Count+" / "+SystemInfo.graphicsDeviceName+
                " / DX11 synthetic FORWARD / "+Draws+" draws per block / median ms per draw A="+a.ToString("F6")+
                " B="+b.ToString("F6")+" / paired median reduction="+paired.ToString("F2")+"% / A range="+samplesA.Min().ToString("F6")+".."+samplesA.Max().ToString("F6")+
                " / B range="+samplesB.Min().ToString("F6")+".."+samplesB.Max().ToString("F6")+" / not VRChat FPS");
            if(++phase<PhaseNames.Length){BeginPhase();return;}
            bool control=Math.Abs(reductions[0])<=10;
            bool order=Math.Abs(reductions[1]-reductions[2])<=10;
            bool positive=reductions.Skip(1).All(x=>x>0);
            Stop("SCALAR MASK GPU REPEAT "+(control&&order&&positive?"PASS":"HOLD")+" / AA bias="+reductions[0].ToString("F2")+"% / 512 ABBA="+reductions[1].ToString("F2")+"% / 512 BAAB="+reductions[2].ToString("F2")+"% / 1024 ABBA="+reductions[3].ToString("F2")+"% / AA within 10pp="+control+" / order within 10pp="+order+" / all improvements="+positive+" / synthetic only");
        }

        void Stop(string message)
        {
            running=false;EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=OnPlayModeChange;Application.logMessageReceived-=OnLog;
            if(recA!=null)recA.enabled=false;if(recB!=null)recB.enabled=false;recA=recB=null;
            if(camera){if(commands!=null)camera.RemoveCommandBuffer(CameraEvent.AfterForwardOpaque,commands);camera.targetTexture=null;}
            if(commands!=null){commands.Release();commands=null;}
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);scene=default(Scene);camera=null;
            if(rt){rt.Release();Object.DestroyImmediate(rt);}rt=null;
            foreach(var m in new[]{original,candidate})if(m)Object.DestroyImmediate(m);original=candidate=null;
            if(masks!=null)foreach(var t in masks)if(t)Object.DestroyImmediate(t);masks=null;
            if(packed)Object.DestroyImmediate(packed);packed=null;
            if(profilerChanged){profilerChanged=false;Profiler.SetAreaEnabled(ProfilerArea.GPU,oldGpuArea);Profiler.enabled=oldProfilerEnabled;}
            status=message;Debug.Log(message);Repaint();
        }
        void OnPlayModeChange(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode && running)Stop("SCALAR MASK GPU HOLD / exited Play Mode");}
        void OnDisable(){if(running||scene.IsValid()||profilerChanged)Stop("SCALAR MASK GPU HOLD / window closed");}
    }
}
#endif
