using UnityEngine;

namespace FYP.CardContent
{
    public interface IActiveManifestStore
    {
        CardContentManifest Load(RuntimePlatform platform);
        void Save(CardContentManifest manifest, RuntimePlatform platform);
        void Clear();
    }
}
