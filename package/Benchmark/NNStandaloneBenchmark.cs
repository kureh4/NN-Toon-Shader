using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    // Exists only on the explicitly generated local benchmark scene; no auto-install or avatar component.
    public sealed class NNStandaloneBenchmark:MonoBehaviour
    {
        [Serializable] public sealed class Item{public MeshRenderer renderer;public Material[] original,optimized;}
        public Camera cameraToMeasure;
        public Item[] items;
        public int candidateCount,slotCount;
        const int Warmup=120,Attempts=128;
        readonly FrameTiming[] timing=new FrameTiming[1];
        readonly List<string> lines=new List<string>();
        ulong lastStamp;
        bool finished,failed;
        static string F(double n)=>n.ToString("F6",CultureInfo.InvariantCulture);
        void Log(string s){lines.Add(s);Debug.Log(s);}
        void Fail(string s){failed=true;Log("NN PLAYER HOLD / "+s);}
        void OnError(string msg,string stack,LogType type)
        {if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)failed=true;}
        IEnumerator Start()
        {
#if UNITY_EDITOR
            yield break;
#else
            Application.logMessageReceived+=OnError;
            Log("NN PLAYER START / alpha.116 / "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType+" / candidates="+candidateCount+" / slots="+slotCount+" / renderers="+(items==null?0:items.Length));
            if(!cameraToMeasure||items==null||items.Length==0||candidateCount<=0||slotCount<=0||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||GraphicsSettings.currentRenderPipeline!=null||!FrameTimingManager.IsFeatureEnabled())
            {Fail("unsupported player or invalid scene");Finish();yield break;}
            if(UnityEngine.XR.XRSettings.enabled){Fail("XR active; disable VR for this benchmark");Finish();yield break;}
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Application.runInBackground=false;
            cameraToMeasure.enabled=false;
            foreach(int size in new[]{512,1024})
            {
                bool parity=false;
                try{parity=Parity(size);}catch(Exception ex){Fail("parity exception "+ex.Message);}
                if(!parity||failed){Fail("player parity failed");Finish();yield break;}
            }
            cameraToMeasure.enabled=true;
            bool allValid=true,allImproved=true;
            foreach(int size in new[]{512,1024})
            {
                Screen.SetResolution(size,size,FullScreenMode.Windowed);
                for(int w=0;w<60;w++)yield return null;
                if(Screen.width!=size||Screen.height!=size){Fail("window size mismatch "+Screen.width+"x"+Screen.height);Finish();yield break;}
                string[] modes=size==512?new[]{"R","A","A","A","B","B","A","B","A","A","B","R"}:new[]{"R","A","A","B","A","A","B","A","B","B","A","R"};
                var med=new List<double>();var spreads=new List<double>();var rates=new List<double>();
                for(int phase=0;phase<modes.Length;phase++)
                {
                    Set(modes[phase]);
                    var values=new List<double>();
                    for(int i=0;i<Warmup+Attempts;i++)
                    {
                        yield return new WaitForEndOfFrame();
                        if(failed||!Application.isFocused||Screen.width!=size||Screen.height!=size||Camera.allCameras.Length!=1||Camera.allCameras[0]!=cameraToMeasure)
                        {Fail("environment changed, focus lost, camera count or rendering error");Finish();yield break;}
                        FrameTimingManager.CaptureFrameTimings();
                        if(FrameTimingManager.GetLatestTimings(1,timing)==0)continue;
                        var t=timing[0];
                        if(t.frameStartTimestamp<=lastStamp)continue;
                        lastStamp=t.frameStartTimestamp;
                        if(i>=Warmup&&t.gpuFrameTime>0&&!double.IsNaN(t.gpuFrameTime)&&!double.IsInfinity(t.gpuFrameTime))values.Add(t.gpuFrameTime);
                    }
                    double rate=100.0*values.Count/Attempts;
                    if(values.Count<90){Fail("too few unique GPU samples / "+size+" / block="+phase+" / "+values.Count);Finish();yield break;}
                    double[] a=values.OrderBy(x=>x).ToArray();double m=Median(a),spread=100*(a[(a.Length-1)*9/10]-a[(a.Length-1)/10])/m;
                    med.Add(m);spreads.Add(spread);rates.Add(rate);
                    Log("NN PLAYER BLOCK / "+size+" / "+phase+" / "+modes[phase]+" / valid="+values.Count+"/"+Attempts+" / median ms="+F(m)+" / p10-p90 spread="+F(spread)+"%");
                    lines.Add("RAW "+size+" "+phase+" "+string.Join(",",values.Select(F)));
                }
                var aValues=Enumerable.Range(3,8).Where(i=>modes[i]=="A").Select(i=>med[i]).ToArray();
                var bValues=Enumerable.Range(3,8).Where(i=>modes[i]=="B").Select(i=>med[i]).ToArray();
                double am=aValues.Average(),bm=bValues.Average(),gain=100*(am-bm)/am;
                double aa=Drift(med[1],med[2]),repeat=Math.Max(Drift(aValues.Min(),aValues.Max()),Drift(bValues.Min(),bValues.Max()));
                double baseDrift=Drift(am,(med[1]+med[2])*.5),refDrift=Drift(med[0],med[11]),refMs=(med[0]+med[11])*.5;
                double spreadMax=spreads.Skip(1).Take(10).Max(),contrast=100*(am-refMs)/am;
                double[] order=new double[2];
                for(int j=0;j<2;j++){var ix=Enumerable.Range(3+4*j,4);double oa=ix.Where(i=>modes[i]=="A").Average(i=>med[i]),ob=ix.Where(i=>modes[i]=="B").Average(i=>med[i]);order[j]=100*(oa-ob)/oa;}
                double orderDiff=Math.Abs(order[0]-order[1]),noise=Math.Max(2,Math.Max(spreadMax,Math.Max(aa,Math.Max(repeat,Math.Max(baseDrift,orderDiff)))));
                bool valid=aa<=10&&repeat<=10&&baseDrift<=10&&refDrift<=20&&spreadMax<=20&&contrast>=20&&am-refMs>=.02&&orderDiff<=10&&rates.Min()>=70;
                bool improved=valid&&gain>noise&&order.All(x=>x>noise);
                allValid&=valid;allImproved&=improved;
                Log("NN PLAYER RESULT "+(valid?"MEASURED":"HOLD")+" / "+size+" / A ms="+F(am)+" / B ms="+F(bm)+" / reduction="+F(gain)+"% / AA="+F(aa)+" / repeat="+F(repeat)+" / baseline="+F(baseDrift)+" / spread="+F(spreadMax)+" / reference drift="+F(refDrift)+" / contrast="+F(contrast)+" / order1="+F(order[0])+" / order2="+F(order[1])+" / noise="+F(noise)+" / min valid="+F(rates.Min())+" / improvement="+improved);
            }
            Log("NN PLAYER COMPLETE "+(!allValid?"HOLD":allImproved?"MEASURED IMPROVEMENT":"MEASURED NO CLEAR IMPROVEMENT")+" / isolated snapshot whole-frame GPU time; not VRChat FPS");
            Finish();
#endif
        }
        void Set(string mode){foreach(var i in items){i.renderer.enabled=mode!="R";i.renderer.sharedMaterials=mode=="B"?i.optimized:i.original;}}
        static double Median(double[] a)=>(a[(a.Length-1)/2]+a[a.Length/2])*.5;
        static double Drift(double a,double b)=>100*Math.Abs(a-b)/Math.Max(.000001,(a+b)*.5);
        static float Diff(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        static bool Finite(Color c)=>new[]{c.r,c.g,c.b,c.a}.All(x=>!float.IsNaN(x)&&!float.IsInfinity(x));
        bool Parity(int size)
        {
            foreach(var m in items.SelectMany(i=>i.original.Concat(i.optimized)).Where(m=>m).Distinct())
                if(!m.shader||!m.shader.isSupported)return false;
            var prev=RenderTexture.active;var old=cameraToMeasure.targetTexture;
            var rt=new RenderTexture(size,size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var read=new Texture2D(size,size,TextureFormat.RGBAFloat,false,true);
            try
            {
                if(!rt.Create())return false;
                cameraToMeasure.targetTexture=rt;
                Color[] Capture(string mode){Set(mode);cameraToMeasure.Render();RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,size,size),0,0);read.Apply(false,false);return read.GetPixels();}
                Capture("A");Capture("B");
                var a=Capture("A");var b=Capture("B");var e=Capture("R");var repeat=Capture("A");
                float max=0,rep=0;int visible=0,invalid=0,pink=0;
                for(int i=0;i<a.Length;i++)
                {
                    if(!Finite(a[i])||!Finite(b[i])||!Finite(e[i])||!Finite(repeat[i])){invalid++;continue;}
                    max=Mathf.Max(max,Diff(a[i],b[i]));rep=Mathf.Max(rep,Diff(a[i],repeat[i]));
                    if(Diff(a[i],e[i])>.02f)visible++;
                    if((a[i].r>.95f&&a[i].b>.95f&&a[i].g<.05f)||(b[i].r>.95f&&b[i].b>.95f&&b[i].g<.05f))pink++;
                }
                bool ok=invalid==0&&pink==0&&visible>500&&max<=.001f&&rep<=.001f&&!failed;
                Log("NN PLAYER PARITY "+(ok?"PASS":"HOLD")+" / "+size+" / max="+F(max)+" / repeat="+F(rep)+" / visible="+visible+" / invalid="+invalid+" / pink="+pink);
                return ok;
            }
            finally{cameraToMeasure.targetTexture=old;RenderTexture.active=prev;rt.Release();Destroy(rt);Destroy(read);}
        }
        void Finish()
        {
            if(finished)return;finished=true;Application.logMessageReceived-=OnError;
            try{File.WriteAllLines(Path.Combine(Path.GetDirectoryName(Application.dataPath),"NN_Benchmark_Result.txt"),lines);}
            catch(Exception ex){Debug.LogError("NN PLAYER result write failed "+ex.Message);}
            Application.Quit(failed?1:0);
        }
        void OnDestroy(){Application.logMessageReceived-=OnError;}
    }
}
