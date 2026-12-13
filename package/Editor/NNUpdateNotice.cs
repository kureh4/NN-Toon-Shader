// NN - Toon Shader: editor-only VPM version notifications.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace NekoNeko.NNToon
{
    [InitializeOnLoad]
    internal static class NNUpdateNotice
    {
        // These describe the source code incorporated in NN, NOT installed dependencies.
        internal const string LilSourceVersion = "2.4.1";
        internal const string PoiSourceVersion = "10.0.31";
        private const string Preference = "NNToon.Update.Auto";
        private const string CachePrefix = "NNToon.Update.v1.";
        private const long CacheSeconds = 6 * 60 * 60;
        private sealed class Feed
        {
            public string Name, Id, Url, Changelog, Source, Latest, Error;
            public bool AllowPrerelease;
            public UnityWebRequest Request;
            public long LastSuccess;
            public bool Checking => Request != null;
            public Feed(string name, string id, string url, string changelog, string source, bool allowPrerelease)
            {
                Name=name; Id=id; Url=url; Changelog=changelog; Source=source; AllowPrerelease=allowPrerelease;
                Latest=EditorPrefs.GetString(CachePrefix+id+".latest","");
                long.TryParse(EditorPrefs.GetString(CachePrefix+id+".time","0"),out LastSuccess);
            }
        }
        private static readonly Feed[] Feeds =
        {
            new Feed("NN - Toon Shader","jp.nekoneko.nntoon","https://kureh4.github.io/NN-Toon-Shader/index.json","https://kureh4.github.io/NN-Toon-Shader/changelog.html","",true),
            new Feed("lilToon","jp.lilxyzw.liltoon","https://lilxyzw.github.io/vpm-repos/vpm.json","https://github.com/lilxyzw/lilToon/releases",LilSourceVersion,false),
            new Feed("Poiyomi Toon","com.poiyomi.toon","https://poiyomi.github.io/vpm/index.json","https://www.poiyomi.com/changelog",PoiSourceVersion,false)
        };
        private static bool Auto { get => EditorPrefs.GetBool(Preference,true); set => EditorPrefs.SetBool(Preference,value); }
        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        private static Dictionary<string,string> installed = new Dictionary<string,string>();
        private static bool started;
        static NNUpdateNotice()
        {
            EditorApplication.delayCall += Startup;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.quitting += Cancel;
        }
        private static void RefreshInstalled()
        {
            try { installed = PackageInfo.GetAllRegisteredPackages().GroupBy(p=>p.name).ToDictionary(g=>g.Key,g=>g.First().version); }
            catch { installed = new Dictionary<string,string>(); }
        }
        private static void Startup()
        {
            RefreshInstalled();
            if(Auto) Check(false);
        }
        private static void Check(bool force)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            RefreshInstalled();
            foreach(var f in Feeds)
            {
                if(f.Checking || (!force && f.LastSuccess>0 && Now-f.LastSuccess>=0 && Now-f.LastSuccess<CacheSeconds)) continue;
                f.Error=null;
                try
                {
                    f.Request=UnityWebRequest.Get(f.Url);
                    f.Request.timeout=20;
                    f.Request.SendWebRequest();
                }
                catch(Exception e)
                {
                    f.Error=e.Message;
                    f.Request?.Dispose();
                    f.Request=null;
                }
            }
            if(!started && Feeds.Any(f=>f.Checking))
            {
                started=true;
                EditorApplication.update+=Tick;
            }
        }
        private static void Cancel()
        {
            EditorApplication.update-=Tick;
            started=false;
            foreach(var f in Feeds) if(f.Request!=null){f.Request.Abort();f.Request.Dispose();f.Request=null;}
        }
        private static void Tick()
        {
            bool changed=false;
            foreach(var f in Feeds)
            {
                var req=f.Request;
                if(req==null||!req.isDone)continue;
                try
                {
                    if(req.result!=UnityWebRequest.Result.Success)throw new Exception(req.error);
                    string next=LatestVersion(req.downloadHandler.text,f.Id,f.AllowPrerelease);
                    if(string.IsNullOrEmpty(next))throw new FormatException("No matching VPM version");
                    f.Latest=next;f.LastSuccess=Now;f.Error=null;
                    EditorPrefs.SetString(CachePrefix+f.Id+".latest",next);
                    EditorPrefs.SetString(CachePrefix+f.Id+".time",f.LastSuccess.ToString());
                }
                catch(Exception e){f.Error=e.Message;}
                finally {req.Dispose();f.Request=null;changed=true;}
            }
            if(!Feeds.Any(f=>f.Checking)){EditorApplication.update-=Tick;started=false;}
            if(changed) UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
        // Locate an object-valued JSON member and its balanced braces; account for strings and escapes.
        internal static string ObjectMember(string json,string key)
        {
            var match=Regex.Match(json,"\""+Regex.Escape(key)+"\"\\s*:\\s*\\{");
            if(!match.Success)return null;
            int begin=match.Index+match.Length-1, depth=0;
            bool quoted=false,escaped=false;
            for(int i=begin;i<json.Length;i++)
            {
                char ch=json[i];
                if(quoted){if(escaped)escaped=false;else if(ch=='\\')escaped=true;else if(ch=='"')quoted=false;continue;}
                if(ch=='"'){quoted=true;continue;}
                if(ch=='{')depth++;
                else if(ch=='}'&&--depth==0)return json.Substring(begin,i-begin+1);
            }
            return null;
        }
        private static readonly Regex SemVer=new Regex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$");
        internal static int Compare(string a,string b)
        {
            var x=SemVer.Match(a??"");var y=SemVer.Match(b??"");
            if(!x.Success||!y.Success)return 0;
            for(int i=1;i<=3;i++){int c=CompareDigits(x.Groups[i].Value,y.Groups[i].Value);if(c!=0)return c;}
            string p=x.Groups[4].Value,q=y.Groups[4].Value;
            if(p==q)return 0;if(p=="")return 1;if(q=="")return -1;
            var pa=p.Split('.');var qa=q.Split('.');
            for(int i=0;i<Math.Min(pa.Length,qa.Length);i++)
            {
                bool pn=pa[i].All(c=>c>='0'&&c<='9'),qn=qa[i].All(c=>c>='0'&&c<='9');
                int c=pn&&qn?CompareDigits(pa[i],qa[i]):pn!=qn?(pn?-1:1):string.CompareOrdinal(pa[i],qa[i]);
                if(c!=0)return c;
            }
            return pa.Length.CompareTo(qa.Length);
        }
        private static int CompareDigits(string a,string b)
        {
            a=a.TrimStart('0');b=b.TrimStart('0');
            return a.Length==b.Length?string.CompareOrdinal(a,b):a.Length.CompareTo(b.Length);
        }
        internal static string LatestVersion(string json,string id,bool prerelease)
        {
            string packages=ObjectMember(json,"packages");
            string package=packages==null?null:ObjectMember(packages,id);
            string versions=package==null?null:ObjectMember(package,"versions");
            if(versions==null)return null;
            string best=null;
            foreach(Match entry in Regex.Matches(versions,"\"([^\"\\\\]+)\"\\s*:\\s*\\{"))
            {
                string v=entry.Groups[1].Value;
                var m=SemVer.Match(v);
                if(!m.Success||(!prerelease&&m.Groups[4].Success))continue;
                if(best==null||Compare(v,best)>0)best=v;
            }
            return best;
        }
        internal static string PackageVersion => installed.TryGetValue("jp.nekoneko.nntoon",out string v)?v:"0.2.0-alpha.102";
        private static string Local(Feed f)
        {
            if(f.Source!="")return f.Source;
            return PackageVersion;
        }
        private static bool UpdateAvailable(Feed f) => f.Error==null && f.LastSuccess>0 && Now-f.LastSuccess>=0 && Now-f.LastSuccess<CacheSeconds && Compare(f.Latest,Local(f))>0;
        internal static void Draw(bool japanese)
        {
            string T(string ja,string en)=>japanese?ja:en;
            var available=Feeds.Where(UpdateAvailable).ToArray();
            if(available.Length==0)return;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(T("新しいバージョンがあります","Updates available"),EditorStyles.boldLabel);
            foreach(var f in available)
            {
                EditorGUILayout.LabelField(f.Name+"  "+Local(f)+" → "+f.Latest,EditorStyles.wordWrappedLabel);
                if(GUILayout.Button(T("変更履歴を確認","View changelog")))Application.OpenURL(f.Changelog);
            }
            if(available.Any(f=>f.Source!=""))
                EditorGUILayout.LabelField(T("上流の更新です。NNの描画コードは自動更新されません。","Upstream updates do not automatically update NN."),EditorStyles.wordWrappedMiniLabel);
            if(available.Any(f=>f.Source==""))
                EditorGUILayout.LabelField(T("NN本体はVCCから更新できます。","Update NN itself through VCC."),EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/更新情報")]
        private static void Open() => EditorWindow.GetWindow<UpdateWindow>(true,"NN - 更新情報");
        private sealed class UpdateWindow:EditorWindow
        {
            private void OnEnable(){RefreshInstalled();}
            private void OnGUI()
            {
                bool ja=EditorPrefs.GetBool("NNToon.UI.Japanese",true);
                string T(string jp,string en)=>ja?jp:en;
                bool next=EditorGUILayout.ToggleLeft(T("起動時に更新を確認","Check for updates at startup"),Auto);
                if(next!=Auto){Auto=next;if(Auto)Check(false);}
                foreach(var f in Feeds)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.LabelField(f.Name,EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(f.Source==""?T("NNのバージョン","NN version"):T("NNの移植元","NN source"),Local(f));
                    if(f.Source!="")EditorGUILayout.LabelField(T("別途導入済み","Installed separately"),installed.TryGetValue(f.Id,out string v)?v:T("未導入","Not installed"));
                    string status=f.Checking?T("確認中","Checking"):f.Error!=null?T("取得失敗","Check failed"):string.IsNullOrEmpty(f.Latest)?T("未確認","Not checked"):UpdateAvailable(f)?T("更新あり","Update available"):Now-f.LastSuccess>=CacheSeconds?T("古い取得情報","Stale result"):T("更新なし","No update");
                    EditorGUILayout.LabelField(T("公式配布の最新","Latest official"),string.IsNullOrEmpty(f.Latest)?"—":f.Latest);
                    EditorGUILayout.LabelField(status);
                    if(f.Error!=null)EditorGUILayout.HelpBox(f.Error,MessageType.Warning);
                    if(GUILayout.Button(T("変更履歴","Changelog")))Application.OpenURL(f.Changelog);
                    EditorGUILayout.EndVertical();
                }
                using(new EditorGUI.DisabledScope(Feeds.Any(f=>f.Checking)))
                    if(GUILayout.Button(T("今すぐ更新を確認","Check now")))Check(true);
                EditorGUILayout.LabelField(T("上流の更新通知は情報のみです。NNの更新はVCCで行ってください。","Upstream notices are informational. Update NN through VCC."),EditorStyles.wordWrappedMiniLabel);
            }
            private void OnInspectorUpdate(){if(Feeds.Any(f=>f.Checking))Repaint();}
        }
    }
}
#endif
