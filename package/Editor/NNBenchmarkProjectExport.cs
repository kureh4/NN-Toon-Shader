#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace NekoNeko.NNToon
{
    // Only data and shader sources are exported. Never export source project packages, DLLs or scripts wholesale.
    internal static class NNBenchmarkProjectExport
    {
        const string NN="jp.nekoneko.nntoon";
        static readonly HashSet<string> shaderExt=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".shader",".hlsl",".cginc",".glslinc",".compute",".hlsli",".lilblock",".lilinternal"};
        static readonly HashSet<string> dataExt=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".unity",".mat",".asset",".png",".jpg",".jpeg",".tga",".psd",".psb",".dds",".exr",".hdr",".bmp",".tif",".tiff",".gif",".iff",".pict",".ktx",".ktx2",".fbx",".obj",".blend",".dae"};
        static readonly HashSet<string> builtin=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {"Resources/unity_builtin_extra","Library/unity default resources","Library/unity editor resources"};
        // Permit only ordinary imported image data from SDK packages, never the package itself.
        static readonly HashSet<string> imageExt=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {".png",".jpg",".jpeg",".tga",".psd",".psb",".dds",".exr",".hdr",".bmp",".tif",".tiff",".gif",".iff",".pict",".ktx",".ktx2"};
        static bool ExternalImage(string path)
        {
            return imageExt.Contains(Path.GetExtension(path))&&
                AssetImporter.GetAtPath(path) is TextureImporter&&
                typeof(Texture).IsAssignableFrom(AssetDatabase.GetMainAssetTypeAtPath(path)??typeof(object));
        }
        [Serializable] sealed class Settings
        {
            public string scene;
            public int colorSpace,pixelLights,anisotropic,maximumLOD;
            public float lodBias;
            public int renderers,candidates,slots;
        }
        static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        static string Norm(string p)=>p.Replace('\\','/');
        static string PackageName(string p)=>p.StartsWith("Packages/",StringComparison.Ordinal)?p.Split('/')[1]:null;
        static bool AllowedPackage(string p)=>p==NN||p=="jp.lilxyzw.liltoon"||p=="com.poiyomi.toon"||p=="com.llealloo.audiolink"||p=="com.poiyomi.thryeditor";
        static string SourcePath(string path)
        {
            if(path.StartsWith("Assets/",StringComparison.Ordinal))return Path.GetFullPath(path);
            string pkg=PackageName(path);
            Need(pkg!=null,"unsupported asset path: "+path);
            var info=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            Need(info!=null,"unresolved package: "+path);
            return Path.Combine(info.resolvedPath,path.Substring(("Packages/"+pkg+"/").Length));
        }
        static void Write(string path,string contents)
        {Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,contents,new UTF8Encoding(false));}
        static void Copy(string source,string destination)
        {Need(File.Exists(source),"missing file "+source);Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(source,destination,false);}
        internal static void Export(string scene,string output,int renderers,int candidates,int slots)
        {
            string project=Path.Combine(output,"Project");
            Directory.CreateDirectory(project);
            var assets=new HashSet<string>(StringComparer.Ordinal);
            var packages=new HashSet<string>(StringComparer.Ordinal){NN};
            var queue=new Queue<string>();
            var origin=new Dictionary<string,string>(StringComparer.Ordinal);
            var relocated=new Dictionary<string,string>(StringComparer.Ordinal);
            Action<string,string> add=(p,parent)=>{
                if(!string.IsNullOrEmpty(p)&&!builtin.Contains(p)&&assets.Add(p))
                {queue.Enqueue(p);origin[p]=parent;}
            };
            Action<string> enqueue=p=>add(p,"explicit shader/source scan");
            add(scene,"snapshot scene");
            string runner="Packages/"+NN+"/Benchmark/NNStandaloneBenchmark.cs";
            string asm="Packages/"+NN+"/Benchmark/NNToon.Benchmark.asmdef";
            enqueue(runner);enqueue(asm);
            var scanned=new HashSet<string>(StringComparer.Ordinal);
            // Shader UsePass and conditional includes are not always represented by GetDependencies.
            // Preserve shader source paths for each used allowlisted shader package.
            while(queue.Count>0||packages.Any(p=>!scanned.Contains(p)))
            {
                while(queue.Count>0)
                {
                    string path=queue.Dequeue();
                    string pkg=PackageName(path);
                    if(pkg!=null)
                    {
                        if(!AllowedPackage(pkg))
                        {
                            Need(ExternalImage(path),"dependency requires non-allowlisted package: "+path+" / referenced by "+origin[path]);
                            // Keep the GUID and TextureImporter settings, but do not create an SDK package.
                            // Do not follow executable or custom serialized dependencies from this exception.
                            var unexpected=AssetDatabase.GetDependencies(path,false).Where(p=>p!=path&&!builtin.Contains(p)).ToArray();
                            Need(unexpected.Length==0,"external image has other dependencies: "+path+" / "+string.Join(",",unexpected));
                            string guid=AssetDatabase.AssetPathToGUID(path);
                            Need(!string.IsNullOrEmpty(guid),"external image missing GUID: "+path);
                            relocated.Add(path,"Assets/NNBenchmarkExternalImages/"+guid+Path.GetExtension(path));
                            Debug.Log("NN ISOLATED IMAGE ONLY / "+path+" -> "+relocated[path]+" / referenced by "+origin[path]);
                            continue;
                        }
                        packages.Add(pkg);
                    }
                    else Need(path.StartsWith("Assets/",StringComparison.Ordinal),"unsupported dependency: "+path);
                    string ext=Path.GetExtension(path);
                    bool knownCode=path==runner||path==asm;
                    Need(knownCode||shaderExt.Contains(ext)||dataExt.Contains(ext),"unsupported executable or asset dependency: "+path);
                    if(ext.Equals(".asset",StringComparison.OrdinalIgnoreCase))
                    {
                        var type=AssetDatabase.GetMainAssetTypeAtPath(path);
                        Need(type!=null&&(typeof(Texture).IsAssignableFrom(type)||typeof(Mesh).IsAssignableFrom(type)||typeof(Material).IsAssignableFrom(type)),"unsupported serialized asset: "+path+" / "+type);
                    }
                    if(!knownCode)
                        foreach(var dep in AssetDatabase.GetDependencies(path,false))add(dep,path);
                    string src=SourcePath(path);
                    Need(File.Exists(src),"missing dependency file: "+path);
                    if(shaderExt.Contains(ext))
                    {
                        // Resolve literal local includes, including those not imported as assets.
                        foreach(Match match in Regex.Matches(File.ReadAllText(src),"(?m)^\\s*#\\s*include(?:_with_pragmas)?\\s*[\"<]([^\">]+)[\">]"))
                        {
                            string inc=Norm(match.Groups[1].Value);
                            if(inc.StartsWith("Packages/",StringComparison.Ordinal)||inc.StartsWith("Assets/",StringComparison.Ordinal))
                            {
                                // External conditional integrations may be absent in the clean project.
                                // Only import permitted package sources; never silently import VRChat SDK.
                                string ip=PackageName(inc);
                                if(ip!=null&&!AllowedPackage(ip))continue;
                                if(AssetDatabase.AssetPathToGUID(inc)!=""||File.Exists(inc))enqueue(inc);
                            }
                            else
                            {
                                string physical=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(src),inc));
                                if(!File.Exists(physical))continue; // Unity built-in or conditional include
                                string baseDir=pkg==null?Path.GetFullPath("Assets"):Path.GetFullPath(UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path).resolvedPath);
                                string prefix=baseDir.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
                                Need(physical.StartsWith(prefix,StringComparison.OrdinalIgnoreCase),"include escapes asset/package root: "+path);
                                enqueue((pkg==null?"Assets/":"Packages/"+pkg+"/")+Norm(physical.Substring(prefix.Length)));
                            }
                        }
                    }
                }
                foreach(var pkg in packages.Where(x=>!scanned.Contains(x)).ToArray())
                {
                    scanned.Add(pkg);
                    var info=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/"+pkg+"/package.json");
                    Need(info!=null,"package missing: "+pkg);
                    string baseDir=Path.GetFullPath(info.resolvedPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
                    foreach(string src in Directory.EnumerateFiles(baseDir,"*",SearchOption.AllDirectories))
                    {
                        if(!shaderExt.Contains(Path.GetExtension(src)))continue;
                        string rel=Norm(src.Substring(baseDir.Length));
                        // The NN package's Editor test shaders are not part of the player.
                        if(pkg==NN&&(rel.StartsWith("Editor/")||rel.StartsWith("External/Editor/")))continue;
                        enqueue("Packages/"+pkg+"/"+rel);
                    }
                }
            }
            // Do not copy asset dependencies that could execute importer/runtime user code.
            // Every asset retains the original GUID through its .meta file.
            foreach(string path in assets.OrderBy(x=>x,StringComparer.Ordinal))
            {
                string src=SourcePath(path),dst=Path.Combine(project,relocated.TryGetValue(path,out var target)?target:path);
                Copy(src,dst);
                if(File.Exists(src+".meta"))Copy(src+".meta",dst+".meta");
                else Need(shaderExt.Contains(Path.GetExtension(path))&&string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)),"missing required meta: "+path);
            }
            foreach(string pkg in packages)
                Write(Path.Combine(project,"Packages",pkg,"package.json"),
                    "{\"name\":\""+pkg+"\",\"version\":\"1.0.0\",\"displayName\":\"NN local shader snapshot\",\"unity\":\"2022.3\",\"dependencies\":{}}");
            // Built-in modules only. Embedded data packages have no external dependencies.
            Write(Path.Combine(project,"Packages","manifest.json"),"{\"dependencies\":{\"com.unity.modules.animation\":\"1.0.0\",\"com.unity.modules.audio\":\"1.0.0\",\"com.unity.modules.physics\":\"1.0.0\",\"com.unity.modules.imageconversion\":\"1.0.0\",\"com.unity.modules.jsonserialize\":\"1.0.0\",\"com.unity.modules.xr\":\"1.0.0\",\"com.unity.modules.vr\":\"1.0.0\",\"com.unity.modules.ui\":\"1.0.0\",\"com.unity.modules.imgui\":\"1.0.0\"}}");
            Copy(Path.GetFullPath("ProjectSettings/ProjectVersion.txt"),Path.Combine(project,"ProjectSettings","ProjectVersion.txt"));
            if(File.Exists("ProjectSettings/TagManager.asset"))Copy(Path.GetFullPath("ProjectSettings/TagManager.asset"),Path.Combine(project,"ProjectSettings","TagManager.asset"));
            var cfg=new Settings{scene=scene,colorSpace=(int)PlayerSettings.colorSpace,pixelLights=QualitySettings.pixelLightCount,
                anisotropic=(int)QualitySettings.anisotropicFiltering,maximumLOD=QualitySettings.maximumLODLevel,lodBias=QualitySettings.lodBias,
                renderers=renderers,candidates=candidates,slots=slots};
            Write(Path.Combine(project,"ProjectSettings","NNBenchmark.json"),JsonUtility.ToJson(cfg,true));
            string template=SourcePath("Packages/"+NN+"/Editor/NNIsolatedBuildTemplate.txt");
            Copy(template,Path.Combine(project,"Assets","NNBenchmarkBuild","Editor","NNIsolatedBuild.cs"));
            // Explicit reference is required because the benchmark runtime asmdef is autoReferenced=false.
            Write(Path.Combine(project,"Assets","NNBenchmarkBuild","Editor","NNBenchmark.Build.Editor.asmdef"),
                "{\"name\":\"NNBenchmark.Build.Editor\",\"references\":[\"NNToon.Benchmark\"],\"includePlatforms\":[\"Editor\"],\"autoReferenced\":false}");
            string player=Path.Combine(output,"Player");Directory.CreateDirectory(player);
            string editor=EditorApplication.applicationPath.Replace("%","%%");
            Write(Path.Combine(output,"Build_Benchmark.cmd"),
                "@echo off\r\ncd /d \"%~dp0\"\r\nif exist \"%~dp0NN_Build_OK.txt\" del \"%~dp0NN_Build_OK.txt\"\r\n"+
                "\""+editor+"\" -batchmode -quit -projectPath \"%~dp0Project\" -buildTarget Win64 -force-d3d11 -executeMethod NNIsolatedBuild.Run -logFile \"%~dp0NN_Build.log\"\r\n"+
                "if errorlevel 1 goto fail\r\nif not exist \"%~dp0NN_Build_OK.txt\" goto fail\r\nif not exist \"%~dp0Player\\NN_Benchmark.exe\" goto fail\r\necho BUILD OK. Run Run_Benchmark.cmd next.\r\npause\r\nexit /b 0\r\n:fail\r\necho BUILD HOLD. Send NN_Build.log.\r\npause\r\nexit /b 1\r\n");
            Write(Path.Combine(output,"Run_Benchmark.cmd"),
                "@echo off\r\ncd /d \"%~dp0Player\"\r\nif not exist \"%~dp0NN_Build_OK.txt\" (echo Build_Benchmark.cmd first. & pause & exit /b 1)\r\nif not exist \"%~dp0Player\\NN_Benchmark.exe\" (echo Player missing. & pause & exit /b 1)\r\nstart \"\" /wait \"%~dp0Player\\NN_Benchmark.exe\" -force-d3d11 -screen-fullscreen 0 -logFile \"%~dp0Player\\NN_Player.log\"\r\n");
            Write(Path.Combine(output,"NN_ExportManifest.txt"),"alpha.118 / local data only\r\n"+string.Join("\r\n",assets.OrderBy(x=>x,StringComparer.Ordinal).Select(p=>relocated.TryGetValue(p,out var target)?p+" -> "+target:p)));
            Debug.Log("NN ISOLATED EXPORT / assets="+assets.Count+" / shader packages="+string.Join(",",packages)+" / external images="+relocated.Count+" / no SDK DLLs or source scripts / project="+project);
        }
    }
}
#endif
