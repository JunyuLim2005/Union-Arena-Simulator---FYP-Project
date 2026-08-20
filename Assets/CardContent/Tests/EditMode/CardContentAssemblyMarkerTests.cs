using System.Linq;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentAssemblyMarkerTests
    {
        [Test]
        public void RuntimeMarker_is_accessible_and_references_addressables_dependencies()
        {
            var runtimeAssembly = CardContentAssemblyMarker.RuntimeAssembly;
            var referenceNames = runtimeAssembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name)
                .ToArray();

            Assert.That(runtimeAssembly.GetName().Name, Is.EqualTo("FYP.CardContent.Runtime"));
            Assert.That(CardContentAssemblyMarker.AddressablesApiType.FullName, Is.EqualTo("UnityEngine.AddressableAssets.Addressables"));
            Assert.That(CardContentAssemblyMarker.ResourceManagerApiType.FullName, Is.EqualTo("UnityEngine.ResourceManagement.ResourceManager"));
            Assert.That(referenceNames, Does.Contain("Unity.Addressables"));
            Assert.That(referenceNames, Does.Contain("Unity.ResourceManager"));
        }
    }
}
