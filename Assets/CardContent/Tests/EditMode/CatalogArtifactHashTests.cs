using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CatalogArtifactHashTests
    {
        [Test]
        public void Compute_uses_the_first_128_bits_of_sha256_not_the_addressables_hash_file_algorithm()
        {
            Assert.That(CatalogArtifactHash.Compute(new byte[] { 1, 2, 3, 4 }), Is.EqualTo("9f64a747e1b97f131fabb6b447296c9b"));
        }

        [TestCase(RuntimePlatform.WindowsEditor, RuntimePlatform.WindowsPlayer)]
        [TestCase(RuntimePlatform.WindowsPlayer, RuntimePlatform.WindowsPlayer)]
        [TestCase(RuntimePlatform.Android, RuntimePlatform.Android)]
        public void NormalizePlatform_maps_supported_runtime_platforms(RuntimePlatform input, RuntimePlatform expected)
        {
            Assert.That(UnityRuntimeEnvironment.NormalizePlatform(input), Is.EqualTo(expected));
        }

        [Test]
        public void NormalizePlatform_rejects_unsupported_runtime_platforms()
        {
            Assert.That(() => UnityRuntimeEnvironment.NormalizePlatform(RuntimePlatform.OSXPlayer), Throws.TypeOf<System.PlatformNotSupportedException>());
        }

        [TestCase(RuntimePlatform.WindowsEditor, "content-manifest-windows.json")]
        [TestCase(RuntimePlatform.WindowsPlayer, "content-manifest-windows.json")]
        [TestCase(RuntimePlatform.Android, "content-manifest-android.json")]
        public void GetManifestUri_maps_each_supported_platform_to_its_release_artifact(RuntimePlatform platform, string expectedFile)
        {
            Assert.That(
                UnityRuntimeEnvironment.GetManifestUri(platform).AbsoluteUri,
                Is.EqualTo("https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/" + expectedFile));
        }

        [Test]
        public void GetManifestUri_rejects_unsupported_platforms()
        {
            Assert.That(() => UnityRuntimeEnvironment.GetManifestUri(RuntimePlatform.LinuxPlayer), Throws.TypeOf<System.PlatformNotSupportedException>());
        }

        [Test]
        public void StorageRootPath_preserves_the_injected_cards_directory()
        {
            string cardsPath = System.IO.Path.GetFullPath("D:/Games/FYP/Cards");

            var environment = new UnityRuntimeEnvironment(cardsPath);

            Assert.That(environment.StorageRootPath, Is.EqualTo(cardsPath));
        }
    }
}
