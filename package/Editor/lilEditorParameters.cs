#if UNITY_EDITOR
using UnityEditor;

namespace NNToon
{
    public class lilEditorParameters : ScriptableSingleton<lilEditorParameters>
    {
        public bool forceOptimize;
        public string modifiedShaders;
        public string versionInfo;
    }
}
#endif