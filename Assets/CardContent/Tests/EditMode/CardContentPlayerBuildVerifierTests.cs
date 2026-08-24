using System.Linq;
using FYP.CardContent.Editor;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentPlayerBuildVerifierTests
    {
        [Test]
        public void FindForbiddenEntries_reports_card_sources_and_remote_bundles_from_every_report_surface()
        {
            string[] forbidden = CardContentPlayerBuildVerifier.FindForbiddenEntries(
                new[]
                {
                    "Assets/Resources/UA-Cards/images/legacy.png",
                    "Assets/RemoteContent/UA-Cards/images/remote.png",
                    "Assets/Resources/UA-Cards/ua_cards_unity.json"
                },
                new[]
                {
                    "archive:/CAB/sharedassets0.assets",
                    "archive:/CAB/windows-cards-uapr_assets_all_deadbeef.bundle"
                },
                new[]
                {
                    @"Build\CardContentVerification\Windows\Game_Data\StreamingAssets\aa\catalog.json",
                    @"Build\CardContentVerification\Windows\Game_Data\StreamingAssets\aa\cards-ua44bt.bundle"
                }).ToArray();

            Assert.That(forbidden, Is.EqualTo(new[]
            {
                "buildFilePath:Build/CardContentVerification/Windows/Game_Data/StreamingAssets/aa/cards-ua44bt.bundle",
                "packedContentPath:archive:/CAB/windows-cards-uapr_assets_all_deadbeef.bundle",
                "sourceAssetPath:Assets/RemoteContent/UA-Cards/images/remote.png",
                "sourceAssetPath:Assets/Resources/UA-Cards/images/legacy.png"
            }));
        }
    }
}
