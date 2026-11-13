using System;
using UnityEngine;

namespace FYP.CardContent
{
    public interface IRuntimeEnvironment
    {
        Uri GetManifestUri();
        RuntimePlatform Platform { get; }
        bool IsCarrierDataNetwork { get; }
        bool TryGetAvailableBytes(out long bytes);
    }
}
