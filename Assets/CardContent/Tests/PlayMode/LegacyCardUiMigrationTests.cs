using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class LegacyCardUiMigrationTests
    {
        private readonly List<UnityEngine.Object> createdObjects =
            new List<UnityEngine.Object>();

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

        [TestCase("UACardUI", "SetupCard", "CardArtImage", 2)]
        [TestCase("UADeckEntryUI", "Setup", "cardImage", 3)]
        [TestCase("UABattleCardUI", "Init", "cardImage", 1)]
        public void Base_card_ui_entry_points_bind_the_exact_image_url(
            string componentTypeName,
            string methodName,
            string imageFieldName,
            int expectedParameterCount)
        {
            const string imageUrl = "images/UA44BT_EVA-1-001C";
            Type componentType = RequireAssemblyCSharpType(componentTypeName);
            Type cardType = RequireAssemblyCSharpType("UACardTemplate");
            object cardData = Activator.CreateInstance(cardType);
            cardType.GetField("CardId").SetValue(cardData, "test-card");
            cardType.GetField("ImageUrl").SetValue(cardData, imageUrl);

            GameObject host = Track(new GameObject(componentTypeName,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(CardArtBinder)));
            Image image = host.GetComponent<Image>();
            Component component = host.AddComponent(componentType);
            FieldInfo imageField = componentType.GetField(imageFieldName,
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
            Assert.That(imageField, Is.Not.Null,
                "Expected card image field on " + componentTypeName);
            imageField.SetValue(component, image);

            var loader = new RecordingSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            SetField(host.GetComponent<CardArtBinder>(), "provider", provider);

            MethodInfo method = componentType.GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.GetParameters(),
                Has.Length.EqualTo(expectedParameterCount),
                methodName + " must no longer accept a Sprite parameter.");

            object[] arguments = methodName switch
            {
                "SetupCard" => new[] { cardData, null },
                "Setup" => new[] { cardData, (object)1, null },
                "Init" => new[] { cardData },
                _ => throw new InvalidOperationException(methodName)
            };
            method.Invoke(component, arguments);

            Assert.That(loader.Requests, Is.EqualTo(new[] { imageUrl }));
        }

        [TestCase("GetCardSprite" + "(")]
        [TestCase("Resources.Load<Sprite>" + "(\"UA-Cards/")]
        public void Card_script_sources_do_not_use_legacy_sprite_loading(
            string forbiddenText)
        {
            string scriptRoot = Path.Combine(Application.dataPath, "Script");
            string[] violations = Directory
                .GetFiles(scriptRoot, "*.cs", SearchOption.AllDirectories)
                .Where(path => File.ReadAllText(path).Contains(forbiddenText))
                .Select(path => Path.GetRelativePath(scriptRoot, path))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            Assert.That(violations, Is.Empty,
                $"Found '{forbiddenText}' in: {string.Join(", ", violations)}");
        }

        private static Type RequireAssemblyCSharpType(string typeName)
        {
            Type type = Type.GetType(typeName + ", Assembly-CSharp");
            Assert.That(type, Is.Not.Null,
                "Expected runtime type in Assembly-CSharp: " + typeName);
            return type;
        }

        private T Track<T>(T created) where T : UnityEngine.Object
        {
            createdObjects.Add(created);
            return created;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null,
                "Expected runtime field: " + name);
            field.SetValue(target, value);
        }

        private sealed class RecordingSpriteLoader : IAddressableSpriteLoader
        {
            public List<string> Requests { get; } = new List<string>();

            public Task<SpriteHandle> LoadAsync(string address)
            {
                Requests.Add(address);
                var pending = new TaskCompletionSource<SpriteHandle>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                return pending.Task;
            }

            public void Release(SpriteHandle handle)
            {
            }
        }
    }
}
