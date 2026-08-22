using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FYP.CardContent
{
    internal sealed class AddressableSpriteLoader : IAddressableSpriteLoader
    {
        private readonly object initializationGate = new object();
        private readonly IAddressablesSpriteRuntime runtime;
        private Task initializationTask;

        internal AddressableSpriteLoader()
            : this(new UnityAddressablesSpriteRuntime())
        {
        }

        internal AddressableSpriteLoader(IAddressablesSpriteRuntime runtime)
        {
            this.runtime = runtime ??
                throw new ArgumentNullException(nameof(runtime));
        }

        public async Task<SpriteHandle> LoadAsync(string address)
        {
            await EnsureInitializedAsync();

            if (!runtime.ContainsSprite(address))
            {
                throw new InvalidOperationException(
                    $"No active card content catalog contains '{address}'.");
            }

            AddressablesOperation<Sprite> operation =
                runtime.LoadSprite(address);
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

        private Task EnsureInitializedAsync()
        {
            lock (initializationGate)
            {
                if (initializationTask == null ||
                    initializationTask.IsFaulted ||
                    initializationTask.IsCanceled)
                {
                    initializationTask = InitializeAndReleaseAsync();
                }

                return initializationTask;
            }
        }

        private async Task InitializeAndReleaseAsync()
        {
            AddressablesOperation<IResourceLocator> initialization =
                runtime.Initialize();
            try
            {
                await initialization.Task;
                if (!initialization.Succeeded)
                {
                    throw initialization.OperationException ??
                          new InvalidOperationException(
                              "Addressables initialization failed.");
                }
            }
            finally
            {
                initialization.Release();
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
    }

    internal interface IAddressablesSpriteRuntime
    {
        AddressablesOperation<IResourceLocator> Initialize();

        bool ContainsSprite(string address);

        AddressablesOperation<Sprite> LoadSprite(string address);
    }

    internal sealed class AddressablesOperation<T>
    {
        private Action release;
        private readonly Func<bool> succeeded;
        private readonly Func<Exception> operationException;

        internal AddressablesOperation(
            Task<T> task,
            Func<bool> succeeded,
            Func<Exception> operationException,
            Action release)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
            this.succeeded = succeeded ??
                throw new ArgumentNullException(nameof(succeeded));
            this.operationException = operationException ??
                throw new ArgumentNullException(nameof(operationException));
            this.release = release ??
                throw new ArgumentNullException(nameof(release));
        }

        internal Task<T> Task { get; }

        internal bool Succeeded => succeeded();

        internal Exception OperationException => operationException();

        internal void Release()
        {
            Interlocked.Exchange(ref release, null)?.Invoke();
        }
    }

    internal sealed class UnityAddressablesSpriteRuntime :
        IAddressablesSpriteRuntime
    {
        private static readonly Action<AsyncOperationHandle, Exception>
            SuppressInitializationException = (_, _) => { };

        public AddressablesOperation<IResourceLocator> Initialize()
        {
#if UNITY_EDITOR
            if (!EditorRuntimeDataExists())
            {
                var exception = new InvalidOperationException(
                    "No built Addressables runtime data is available.");
                return new AddressablesOperation<IResourceLocator>(
                    Task.FromException<IResourceLocator>(exception),
                    () => false,
                    () => exception,
                    () => { });
            }
#endif

            Action<AsyncOperationHandle, Exception> previousHandler =
                ResourceManager.ExceptionHandler;
            ResourceManager.ExceptionHandler =
                SuppressInitializationException;
            AsyncOperationHandle<IResourceLocator> operation;
            try
            {
                operation = Addressables.InitializeAsync(
                    autoReleaseHandle: false);
            }
            catch
            {
                ResourceManager.ExceptionHandler = previousHandler;
                throw;
            }

            Action<AsyncOperationHandle, Exception> restoredHandler =
                previousHandler ?? Addressables.LogException;
            return Wrap(operation, () =>
            {
                if (ReferenceEquals(ResourceManager.ExceptionHandler,
                    SuppressInitializationException))
                {
                    ResourceManager.ExceptionHandler = restoredHandler;
                }
            });
        }

#if UNITY_EDITOR
        private static bool EditorRuntimeDataExists()
        {
            string runtimeDataPath = PlayerPrefs.GetString(
                Addressables.kAddressablesRuntimeDataPath,
                Addressables.RuntimePath + "/settings.json");
            if (runtimeDataPath.StartsWith("GUID:",
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string resolvedPath = Addressables.ResolveInternalId(
                runtimeDataPath);
            if (Uri.TryCreate(resolvedPath, UriKind.Absolute,
                out Uri uri))
            {
                if (!uri.IsFile)
                {
                    return true;
                }

                resolvedPath = uri.LocalPath;
            }

            return File.Exists(resolvedPath);
        }
#endif

        public bool ContainsSprite(string address)
        {
            return Addressables.ResourceLocators.Any(locator =>
                locator.Locate(address, typeof(Sprite), out _));
        }

        public AddressablesOperation<Sprite> LoadSprite(string address)
        {
            return Wrap(Addressables.LoadAssetAsync<Sprite>(address));
        }

        private static AddressablesOperation<T> Wrap<T>(
            AsyncOperationHandle<T> operation,
            Action afterRelease = null)
        {
            return new AddressablesOperation<T>(
                operation.Task,
                () => operation.Status == AsyncOperationStatus.Succeeded,
                () => operation.OperationException,
                () =>
                {
                    try
                    {
                        if (operation.IsValid())
                        {
                            Addressables.Release(operation);
                        }
                    }
                    finally
                    {
                        afterRelease?.Invoke();
                    }
                });
        }
    }
}
