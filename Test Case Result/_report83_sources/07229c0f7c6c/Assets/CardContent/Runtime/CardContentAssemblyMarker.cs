using System;
using System.Reflection;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement;

namespace FYP.CardContent
{
    public static class CardContentAssemblyMarker
    {
        public static Assembly RuntimeAssembly
        {
            get { return typeof(CardContentAssemblyMarker).Assembly; }
        }

        public static Type AddressablesApiType
        {
            get { return typeof(Addressables); }
        }

        public static Type ResourceManagerApiType
        {
            get { return typeof(ResourceManager); }
        }
    }
}
