using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CatalogArtifactHashTests
    {
        [Test]
        public void Compute_uses_the_first_128_bits_of_sha256_not_the_addressables_hash_file_algorithm()
        {
            Assert.That(CatalogArtifactHash.Compute(new byte[] { 1, 2, 3, 4 }), Is.EqualTo("9f64a747e1b97f131fabb6b447296c9b"));
        }
    }
}
