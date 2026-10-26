using System;
using System.Collections.Generic;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent
{
    internal interface IActiveCatalogLocationResolver
    {
        void Activate(IResourceLocator locator);
        void Deactivate(IResourceLocator locator);
        bool TryLocate(object key, Type type,
            out IResourceLocation location);
    }

    internal sealed class ActiveCatalogLocationResolver :
        IActiveCatalogLocationResolver
    {
        private readonly object gate = new object();
        private IResourceLocator activeLocator;
        private long version;

        internal long Version
        {
            get
            {
                lock (gate)
                {
                    return version;
                }
            }
        }

        public void Activate(IResourceLocator locator)
        {
            if (locator == null)
                throw new ArgumentNullException(nameof(locator));

            lock (gate)
            {
                if (ReferenceEquals(activeLocator, locator))
                    return;
                activeLocator = locator;
                version++;
            }
        }

        public void Deactivate(IResourceLocator locator)
        {
            if (locator == null)
                return;

            lock (gate)
            {
                if (ReferenceEquals(activeLocator, locator))
                {
                    activeLocator = null;
                    version++;
                }
            }
        }

        public bool TryLocate(object key, Type type,
            out IResourceLocation location)
        {
            lock (gate)
            {
                location = null;
                if (activeLocator == null ||
                    !activeLocator.Locate(key, type,
                        out IList<IResourceLocation> locations) ||
                    locations == null)
                {
                    return false;
                }

                foreach (IResourceLocation candidate in locations)
                {
                    if (candidate == null) continue;
                    location = candidate;
                    return true;
                }

                return false;
            }
        }
    }
}
