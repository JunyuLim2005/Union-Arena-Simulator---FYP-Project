using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class CardArtBinderTests
    {
        private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = createdObjects.Count - 1; index >= 0; index--)
            {
                if (createdObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[index]);
                }
            }

            createdObjects.Clear();
        }

        [UnityTest]
        public IEnumerator Bind_cancels_the_old_request_and_late_result_cannot_replace_the_new_sprite()
        {
            Sprite placeholder = CreateSprite(Color.gray);
            Sprite oldSprite = CreateSprite(Color.red);
            Sprite newSprite = CreateSprite(Color.green);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) = CreateBinder(provider, placeholder);

            binder.Bind(image, "cards/old");
            Assert.That(image.sprite, Is.SameAs(placeholder));
            binder.Bind(image, "cards/new");
            Assert.That(image.sprite, Is.SameAs(placeholder));
            Assert.That(loader.LoadCount("cards/old"), Is.EqualTo(1));
            Assert.That(loader.LoadCount("cards/new"), Is.EqualTo(1));

            loader.Succeed("cards/new", newSprite);
            yield return WaitUntil(() => image.sprite == newSprite);

            loader.Succeed("cards/old", oldSprite);
            yield return WaitUntil(() => loader.ReleaseCount == 1);
            Assert.That(image.sprite, Is.SameAs(newSprite));

            host.SetActive(false);
            Assert.That(loader.ReleaseCount, Is.EqualTo(2));
            Assert.That(image.sprite, Is.SameAs(newSprite));
        }

        [UnityTest]
        public IEnumerator Bind_with_empty_or_dash_address_only_shows_placeholder()
        {
            Sprite placeholder = CreateSprite(Color.gray);
            Sprite initial = CreateSprite(Color.blue);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject _, Image image, CardArtBinder binder) = CreateBinder(provider, placeholder);
            image.sprite = initial;

            binder.Bind(image, string.Empty);
            Assert.That(image.sprite, Is.SameAs(placeholder));
            binder.Bind(image, "-");
            Assert.That(image.sprite, Is.SameAs(placeholder));
            Assert.That(loader.TotalLoadCount, Is.Zero);

            yield return null;
        }

        [UnityTest]
        public IEnumerator Bind_without_configured_placeholder_keeps_the_serialized_image_sprite()
        {
            Sprite serializedSprite = CreateSprite(Color.magenta);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject _, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);
            image.sprite = serializedSprite;

            binder.Bind(image, "cards/pending");

            Assert.That(image.sprite, Is.SameAs(serializedSprite));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Disable_then_enable_releases_and_reacquires_the_same_address()
        {
            Sprite firstSprite = CreateSprite(Color.red);
            Sprite secondSprite = CreateSprite(Color.green);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            binder.Bind(image, "cards/reused");
            loader.Succeed("cards/reused", firstSprite);
            yield return WaitUntil(() => image.sprite == firstSprite);

            host.SetActive(false);
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            host.SetActive(true);

            Assert.That(loader.LoadCount("cards/reused"), Is.EqualTo(2));
            loader.Succeed("cards/reused", secondSprite, requestIndex: 1);
            yield return WaitUntil(() => image.sprite == secondSprite);
        }

        [UnityTest]
        public IEnumerator Disable_then_enable_ignores_the_late_disabled_request()
        {
            Sprite oldSprite = CreateSprite(Color.red);
            Sprite newSprite = CreateSprite(Color.green);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            binder.Bind(image, "cards/late");
            host.SetActive(false);
            yield return null;
            host.SetActive(true);

            Assert.That(loader.LoadCount("cards/late"), Is.EqualTo(2));
            loader.Succeed("cards/late", newSprite, requestIndex: 1);
            yield return WaitUntil(() => image.sprite == newSprite);

            loader.Succeed("cards/late", oldSprite);
            yield return WaitUntil(() => loader.ReleaseCount == 1);
            Assert.That(image.sprite, Is.SameAs(newSprite));
        }

        [UnityTest]
        public IEnumerator Disable_then_enable_does_not_rebind_empty_or_dash_address()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            binder.Bind(image, "cards/old");
            binder.Bind(image, string.Empty);
            host.SetActive(false);
            host.SetActive(true);
            binder.Bind(image, "-");
            host.SetActive(false);
            host.SetActive(true);

            Assert.That(loader.TotalLoadCount, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnDestroy_cancels_and_releases_the_current_lease()
        {
            Sprite placeholder = CreateSprite(Color.gray);
            Sprite loaded = CreateSprite(Color.yellow);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) = CreateBinder(provider, placeholder);

            binder.Bind(image, "cards/alpha");
            loader.Succeed("cards/alpha", loaded);
            yield return WaitUntil(() => image.sprite == loaded);

            createdObjects.Remove(host);
            UnityEngine.Object.Destroy(host);
            yield return null;

            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.TotalLoadCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Bind_same_loaded_address_keeps_the_existing_lease()
        {
            Sprite loaded = CreateSprite(Color.cyan);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject host, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            binder.Bind(image, "cards/reused");
            loader.Succeed("cards/reused", loaded);
            yield return WaitUntil(() => image.sprite == loaded);

            binder.Bind(image, "cards/reused");

            Assert.That(image.sprite, Is.SameAs(loaded));
            Assert.That(loader.LoadCount("cards/reused"), Is.EqualTo(1));
            Assert.That(loader.ReleaseCount, Is.Zero);
            host.SetActive(false);
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Bind_same_in_flight_address_keeps_the_existing_request()
        {
            Sprite loaded = CreateSprite(Color.cyan);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject _, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            binder.Bind(image, "cards/pending");
            object firstRequest = GetField(binder, "bindCancellation");
            binder.Bind(image, "cards/pending");

            Assert.That(
                GetField(binder, "bindCancellation"),
                Is.SameAs(firstRequest));
            Assert.That(loader.LoadCount("cards/pending"), Is.EqualTo(1));
            loader.Succeed("cards/pending", loaded);
            yield return WaitUntil(() => image.sprite == loaded);
        }

        [UnityTest]
        public IEnumerator Bind_same_address_retries_after_the_previous_load_failed()
        {
            Sprite loaded = CreateSprite(Color.cyan);
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            (GameObject _, Image image, CardArtBinder binder) =
                CreateBinder(provider, placeholder: null);

            LogAssert.Expect(
                LogType.Warning,
                new Regex("Failed to load card art 'cards/retry': load failed"));
            binder.Bind(image, "cards/retry");
            loader.Fail("cards/retry", new InvalidOperationException("load failed"));
            yield return WaitUntil(() => !binder.IsLoading);

            binder.Bind(image, "cards/retry");
            Assert.That(loader.LoadCount("cards/retry"), Is.EqualTo(2));
            loader.Succeed("cards/retry", loaded, requestIndex: 1);
            yield return WaitUntil(() => image.sprite == loaded);
        }

        private (GameObject Host, Image Image, CardArtBinder Binder) CreateBinder(
            CardSpriteProvider provider,
            Sprite placeholder)
        {
            var host = new GameObject("Card art", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CardArtBinder));
            createdObjects.Add(host);
            Image image = host.GetComponent<Image>();
            CardArtBinder binder = host.GetComponent<CardArtBinder>();
            SetField(binder, "provider", provider);
            SetField(binder, "placeholder", placeholder);
            return (host, image, binder);
        }

        private Sprite CreateSprite(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
            createdObjects.Add(texture);
            createdObjects.Add(sprite);
            return sprite;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "Expected serialized/runtime field: " + name);
            field.SetValue(target, value);
        }

        private static object GetField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "Expected runtime field: " + name);
            return field.GetValue(target);
        }

        private static IEnumerator WaitUntil(Func<bool> condition)
        {
            for (int frame = 0; frame < 100 && !condition(); frame++)
            {
                yield return null;
            }

            Assert.That(condition(), Is.True);
        }

        private sealed class DeferredSpriteLoader : IAddressableSpriteLoader
        {
            private readonly Dictionary<string, List<TaskCompletionSource<SpriteHandle>>> loads =
                new Dictionary<string, List<TaskCompletionSource<SpriteHandle>>>(StringComparer.Ordinal);

            public int ReleaseCount { get; private set; }

            public int TotalLoadCount { get; private set; }

            public Task<SpriteHandle> LoadAsync(string address)
            {
                TotalLoadCount++;
                var completion = new TaskCompletionSource<SpriteHandle>(TaskCreationOptions.RunContinuationsAsynchronously);
                if (!loads.TryGetValue(address,
                    out List<TaskCompletionSource<SpriteHandle>> requests))
                {
                    requests = new List<TaskCompletionSource<SpriteHandle>>();
                    loads.Add(address, requests);
                }
                requests.Add(completion);
                return completion.Task;
            }

            public void Release(SpriteHandle handle)
            {
                ReleaseCount++;
            }

            public int LoadCount(string address)
            {
                return loads.TryGetValue(address,
                    out List<TaskCompletionSource<SpriteHandle>> requests)
                    ? requests.Count
                    : 0;
            }

            public void Succeed(string address, Sprite sprite,
                int requestIndex = 0)
            {
                loads[address][requestIndex]
                    .TrySetResult(new SpriteHandle(sprite));
            }

            public void Fail(string address, Exception exception,
                int requestIndex = 0)
            {
                loads[address][requestIndex].TrySetException(exception);
            }
        }
    }
}
