using System;

namespace FYP.CardContent
{
    public interface IRuntimeEnvironment
    {
        Uri GetManifestUri();
        bool IsCarrierDataNetwork { get; }
        bool TryGetAvailableBytes(out long bytes);
    }
}
