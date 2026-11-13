using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEditor;
#endif

namespace FYP.CardContent
{
    internal sealed class AddressableSpriteLoader : IAddressableSpriteLoader
    {
        private readonly IActiveCatalogLocationResolver resolver;
        private readonly Func<IResourceLocation, SpriteLoadOperation>
            loadOperationFactory;

        internal long CacheVersion =>
            (resolver as ActiveCatalogLocationResolver)?.Version ?? 0;

#if UNITY_EDITOR
        private readonly Func<bool> editorRuntimeDataExists;
#endif

        internal AddressableSpriteLoader()
            : this(new ActiveCatalogLocationResolver(), CreateLoadOperation
#if UNITY_EDITOR
                , EditorRuntimeDataExists
#endif
            )
        {
        }

        internal AddressableSpriteLoader(
            IActiveCatalogLocationResolver resolver)
            : this(resolver, CreateLoadOperation
#if UNITY_EDITOR
                , EditorRuntimeDataExists
#endif
            )
        {
        }

#if UNITY_EDITOR
        internal AddressableSpriteLoader(
            IActiveCatalogLocationResolver resolver,
            Func<IResourceLocation, SpriteLoadOperation> loadOperationFactory,
            Func<bool> editorRuntimeDataExists)
#else
        internal AddressableSpriteLoader(
            IActiveCatalogLocationResolver resolver,
            Func<IResourceLocation, SpriteLoadOperation> loadOperationFactory)
#endif
        {
            this.resolver = resolver ??
                throw new ArgumentNullException(nameof(resolver));
            this.loadOperationFactory = loadOperationFactory ??
                throw new ArgumentNullException(
                    nameof(loadOperationFactory));
#if UNITY_EDITOR
            this.editorRuntimeDataExists = editorRuntimeDataExists ??
                throw new ArgumentNullException(
                    nameof(editorRuntimeDataExists));
#endif
        }

        public async Task<SpriteHandle> LoadAsync(string address)
        {
#if UNITY_EDITOR
            if (!editorRuntimeDataExists())
            {
                throw new InvalidOperationException(
                    "No built Addressables runtime data is available.");
            }
#endif

            if (!resolver.TryLocate(address, typeof(Sprite),
                    out IResourceLocation location))
            {
                throw new InvalidOperationException(
                    "The active catalog has no sprite address '" +
                    address + "'.");
            }

            SpriteLoadOperation operation =
                loadOperationFactory(location);
            try
            {
                Sprite sprite = await operation.Task;
                if (!operation.Succeeded || sprite == null)
                {
                    throw operation.OperationException ??
                          new InvalidOperationException(
                              "Addressables returned no sprite for '" +
                              address + "'.");
                }

                return new SpriteHandle(sprite, operation.Release);
            }
            catch
            {
                operation.Release();
                throw;
            }
        }

        public void Release(SpriteHandle handle)
        {
            if (handle == null)
            {
                throw new ArgumentNullException(nameof(handle));
            }

            handle.Release();
        }

        private static SpriteLoadOperation CreateLoadOperation(
            IResourceLocation location)
        {
            AsyncOperationHandle<Sprite> operation =
                Addressables.LoadAssetAsync<Sprite>(location);
            return new SpriteLoadOperation(
                operation.Task,
                () => operation.Status ==
                      AsyncOperationStatus.Succeeded,
                () => operation.OperationException,
                () =>
                {
                    if (operation.IsValid())
                    {
                        Addressables.Release(operation);
                    }
                });
        }

#if UNITY_EDITOR
        private static bool EditorRuntimeDataExists()
        {
            string runtimeDataPath = PlayerPrefs.GetString(
                Addressables.kAddressablesRuntimeDataPath,
                Addressables.RuntimePath + "/settings.json");
            return EditorRuntimeDataExists(runtimeDataPath);
        }

        internal static bool EditorRuntimeDataExists(
            string runtimeDataPath)
        {
            if (runtimeDataPath.StartsWith(
                "GUID:", StringComparison.Ordinal))
            {
                return IsAddressableSettingsGuid(
                    runtimeDataPath.Substring("GUID:".Length));
            }

            string resolvedPath =
                Addressables.ResolveInternalId(runtimeDataPath);
            if (Uri.TryCreate(
                resolvedPath, UriKind.Absolute, out Uri uri))
            {
                return !uri.IsFile || File.Exists(uri.LocalPath);
            }

            return File.Exists(resolvedPath);
        }

        private static bool IsAddressableSettingsGuid(string guid)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            Type settingsType = Assembly
                .Load("Unity.Addressables.Editor")
                .GetType(
                    "UnityEditor.AddressableAssets.Settings." +
                    "AddressableAssetSettings");
            return settingsType != null &&
                   AssetDatabase.LoadAssetAtPath(
                       assetPath, settingsType) != null;
        }
#endif
    }

    internal sealed class SpriteLoadOperation
    {
        private Action release;
        private readonly Func<bool> succeeded;
        private readonly Func<Exception> operationException;

        internal SpriteLoadOperation(
            Task<Sprite> task,
            Func<bool> succeeded,
            Func<Exception> operationException,
            Action release)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
            this.succeeded = succeeded ??
                throw new ArgumentNullException(nameof(succeeded));
            this.operationException = operationException ??
                throw new ArgumentNullException(
                    nameof(operationException));
            this.release = release ??
                throw new ArgumentNullException(nameof(release));
        }

        internal Task<Sprite> Task { get; }

        internal bool Succeeded => succeeded();

        internal Exception OperationException => operationException();

        internal void Release()
        {
            Interlocked.Exchange(ref release, null)?.Invoke();
        }
    }
}
