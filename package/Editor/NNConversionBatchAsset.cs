#if UNITY_EDITOR
using UnityEngine;

namespace NekoNeko.NNToon
{
    // Persistent mapping for explicit restoration. Original assets are never modified.
    public sealed class NNConversionBatchAsset : ScriptableObject
    {
        public Material source;
        public Material generated;
        public string sourceHash;
        public string generatedHash;
    }
}
#endif
