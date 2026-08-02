using System.Linq;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class DomainAssemblyBoundaryTests
    {
        [Test]
        public void MatchCoreDoesNotReferenceUnityOrNetcode()
        {
            var names = typeof(MatchCoreAssemblyMarker).Assembly
                .GetReferencedAssemblies().Select(x => x.Name).ToArray();
            Assert.That(names, Has.None.EqualTo("UnityEngine"));
            Assert.That(names, Has.None.EqualTo("Unity.Netcode.Runtime"));
        }
    }
}
