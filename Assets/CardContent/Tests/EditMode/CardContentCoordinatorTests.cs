using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentCoordinatorTests
    {
        private const string OldJson =
            "[{\"CardId\":\"OLD/TEST-001C\",\"ImageUrl\":\"images/OLD_TEST-001C\"}]";
        private const string NewJson =
            "[{\"CardId\":\"NEW/TEST-001C\",\"ImageUrl\":\"images/NEW_TEST-001C\"}]";

        [SetUp]
        public void SetUp() => CardContentData.Clear();

        [TearDown]
        public void TearDown() => CardContentData.Clear();

        [Test]
        public async Task EnsureReadyAsync_ActiveDataOrLegacyFallbackIsReady()
        {
            foreach (bool legacy in new[] { false, true })
            {
                CardContentData.Clear();
                var backend = new FakeCardContentBackend();
                backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
                backend.EnqueueCardData(legacy
                    ? CardContentBackendResult<string>.Failure(
                        CardContentBackendStatus.ContentNotFound,
                        "legacy")
                    : CardContentBackendResult<string>.Success(OldJson));
                backend.EnqueueManifest(
                    CardContentBackendResult<CardContentManifest>.Success(
                        Manifest("v1")));

                CardContentResult result = await Coordinator(
                    backend,
                    new FakeActiveContentStore { Active = Version("v1") },
                    new FakeRuntimeEnvironment()).EnsureReadyAsync(
                        new CardContentRequest(),
                        null,
                        CancellationToken.None);

                Assert.That(result.State, Is.EqualTo(CardContentState.Ready));
                Assert.That(CardContentData.TryGetJson(out string active), Is.EqualTo(!legacy));
                if (!legacy) Assert.That(active, Is.EqualTo(OldJson));
            }
        }

        [Test]
        public async Task EnsureReadyAsync_FirstInstallMalformedDataIsFatalAndUnsaved()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success("not json"));
            var store = new FakeActiveContentStore();

            CardContentResult result = await Coordinator(
                backend, store, new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(store.SaveCallCount, Is.Zero);
            Assert.That(CardContentData.TryGetJson(out _), Is.False);
        }

        [Test]
        public async Task EnsureReadyAsync_FirstInstallMissingDataIsFatalAndUnsaved()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Failure(
                CardContentBackendStatus.ContentNotFound,
                "missing"));
            var store = new FakeActiveContentStore();

            CardContentResult result = await Coordinator(
                backend, store, new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(store.SaveCallCount, Is.Zero);
            Assert.That(CardContentData.TryGetJson(out _), Is.False);
        }

        [Test]
        public async Task EnsureReadyAsync_MalformedUpdateReloadsOldCatalogAndData()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success(OldJson));
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success("not json"));
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success(OldJson));

            CardContentResult result = await Coordinator(
                backend,
                new FakeActiveContentStore { Active = Version("v1") },
                new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.ReadyWithOldVersion));
            Assert.That(CardContentData.TryGetJson(out string active), Is.True);
            Assert.That(active, Is.EqualTo(OldJson));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task EnsureReadyAsync_FailedOldPairRestoreIsRetryableAndNeverReady(
            bool catalogRestoreFails)
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success(OldJson));
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success("not json"));
            backend.EnqueueLoadActiveCatalog(catalogRestoreFails
                ? Failure(CardContentBackendStatus.CatalogFailure)
                : CardContentBackendResult.Success());
            if (!catalogRestoreFails)
            {
                backend.EnqueueCardData(CardContentBackendResult<string>.Failure(
                    CardContentBackendStatus.CatalogFailure,
                    "old data failed"));
            }
            var progress = new List<CardContentProgress>();

            CardContentResult result = await Coordinator(
                backend,
                new FakeActiveContentStore { Active = Version("v1") },
                new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(),
                    new CollectingProgress<CardContentProgress>(progress),
                    CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(progress.Any(value =>
                value.State == CardContentState.Ready ||
                value.State == CardContentState.ReadyWithOldVersion), Is.False);
            Assert.That(CardContentData.TryGetJson(out _), Is.False);
        }

        [Test]
        public async Task EnsureReadyAsync_CancelledNewDataRestoresOldPairButRemainsRetryable()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success(OldJson));
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Failure(
                CardContentBackendStatus.Cancelled,
                "cancelled"));
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueCardData(CardContentBackendResult<string>.Success(OldJson));
            var store = new FakeActiveContentStore { Active = Version("v1") };
            var progress = new List<CardContentProgress>();

            CardContentResult result = await Coordinator(
                backend, store, new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(),
                    new CollectingProgress<CardContentProgress>(progress),
                    CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(store.SaveCallCount, Is.Zero);
            Assert.That(progress.Any(value =>
                value.State == CardContentState.Ready ||
                value.State == CardContentState.ReadyWithOldVersion), Is.False);
            Assert.That(CardContentData.TryGetJson(out string active), Is.True);
            Assert.That(active, Is.EqualTo(OldJson));
        }

        [TestCaseSource(nameof(StartupCases))]
        public async Task EnsureReadyAsync_follows_the_installation_state_table(StartupCase scenario)
        {
            var backend = new FakeCardContentBackend();
            var store = new FakeActiveContentStore { Active = scenario.ActiveVersion };
            var environment = new FakeRuntimeEnvironment { CarrierDataNetwork = scenario.CarrierData, AvailableBytes = scenario.AvailableBytes };
            var observed = new List<CardContentProgress>();

            Configure(backend, scenario);
            var coordinator = Coordinator(backend, store, environment);

            CardContentResult result = await coordinator.EnsureReadyAsync(
                new CardContentRequest(),
                new CollectingProgress<CardContentProgress>(observed),
                CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(scenario.ExpectedResult));
            Assert.That(backend.ActivateCallCount, Is.EqualTo(scenario.ExpectedActivateCalls));
            Assert.That(store.SaveCallCount, Is.EqualTo(scenario.ExpectedSaveCalls));
            Assert.That(observed.Select(value => value.State), Is.EqualTo(scenario.ExpectedStates));
            Assert.That(result.Version == null ? null : result.Version.ContentVersion, Is.EqualTo(scenario.ExpectedVersion));
        }

        [Test]
        public async Task EnsureReadyAsync_when_active_catalog_cannot_load_never_uses_its_record_as_the_old_fallback()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(Failure(CardContentBackendStatus.CatalogFailure));
            backend.EnqueueManifest(FailureManifest(CardContentBackendStatus.NetworkFailure));
            var store = new FakeActiveContentStore { Active = Version("v1") };
            var coordinator = Coordinator(backend, store, new FakeRuntimeEnvironment());

            CardContentResult result = await coordinator.EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(store.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_when_same_version_has_an_evicted_bundle_clears_the_incomplete_record_before_failure()
        {
            CardContentManifest manifest = Manifest("v1", Bundle("a", 100));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(Failure(CardContentBackendStatus.NetworkFailure));
            var store = new FakeActiveContentStore { Active = Version("v1") };
            var snapshots = new FakeActiveManifestStore { Active = Manifest("v1", Bundle("snapshot-a", 100)) };
            backend.EnqueueCached(snapshots.Active.Bundles[0], false);
            var coordinator = new CardContentCoordinator(backend, store, snapshots, new FakeRuntimeEnvironment());

            CardContentResult result = await coordinator.EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(store.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_aggregates_bundle_byte_progress_monotonically()
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 100), Bundle("b", 200));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueCached(manifest.Bundles[1], false);
            backend.EnqueueStage(CardContentBackendResult.Success(), new CardDownloadProgress(40, 100), new CardDownloadProgress(100, 100));
            backend.EnqueueStage(CardContentBackendResult.Success(), new CardDownloadProgress(50, 200), new CardDownloadProgress(200, 200));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var values = new List<CardContentProgress>();
            var coordinator = Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment());

            await coordinator.EnsureReadyAsync(new CardContentRequest(), new CollectingProgress<CardContentProgress>(values), CancellationToken.None);

            long[] downloaded = values.Where(value => value.State == CardContentState.Downloading).Select(value => value.DownloadedBytes).ToArray();
            Assert.That(downloaded, Is.Ordered);
            Assert.That(downloaded.Last(), Is.EqualTo(300));
            Assert.That(values.Last(value => value.State == CardContentState.Downloading).TotalBytes, Is.EqualTo(300));
            Assert.That(values.Where(value =>
                    value.State == CardContentState.Downloading)
                .Select(value => value.CurrentBundleName)
                .Where(value => value != null),
                Is.EqualTo(new[]
                {
                    "a", "a", "a", "a", "b", "b", "b", "b"
                }));
            Assert.That(values.Where(value =>
                    value.State == CardContentState.Downloading)
                .Select(value => value.Message),
                Is.All.Null,
                "Bundle identity must not overwrite diagnostic messages.");
        }

        [Test]
        public async Task EnsureReadyAsync_honours_cancellation_before_any_network_work()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                var backend = new FakeCardContentBackend();
                var coordinator = Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment());

                CardContentResult result = await coordinator.EnsureReadyAsync(new CardContentRequest(), null, cancellation.Token);

                Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
                Assert.That(backend.FetchManifestCallCount, Is.EqualTo(0));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EnsureReadyAsync_stage_failure_uses_old_version_only_when_the_old_catalog_loaded(bool hasOldVersion)
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 100));
            var backend = new FakeCardContentBackend();
            if (hasOldVersion) backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(Failure(CardContentBackendStatus.NetworkFailure));
            var progress = new List<CardContentProgress>();

            CardContentResult result = await Coordinator(backend,
                new FakeActiveContentStore
                {
                    Active = hasOldVersion ? Version("v1") : null
                }, new FakeRuntimeEnvironment()).EnsureReadyAsync(
                    new CardContentRequest(),
                    new CollectingProgress<CardContentProgress>(progress),
                    CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(hasOldVersion ? CardContentState.ReadyWithOldVersion : CardContentState.FatalFirstInstallFailure));
            Assert.That(progress.Last().Message, Is.EqualTo("failed"));
            Assert.That(progress.Last().CurrentBundleName, Is.Null,
                "Diagnostic failure progress must not retain bundle identity.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EnsureReadyAsync_activation_failure_uses_old_version_only_when_the_old_catalog_loaded(bool hasOldVersion)
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 100));
            var backend = new FakeCardContentBackend();
            if (hasOldVersion) backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(CardContentBackendResult.Success());
            backend.EnqueueActivate(Failure(CardContentBackendStatus.CatalogFailure));

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore { Active = hasOldVersion ? Version("v1") : null }, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(hasOldVersion ? CardContentState.ReadyWithOldVersion : CardContentState.FatalFirstInstallFailure));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task EnsureReadyAsync_save_failure_clears_the_record_and_reports_retryable_failure(bool hasOldVersion)
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 100));
            var backend = new FakeCardContentBackend();
            if (hasOldVersion) backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(CardContentBackendResult.Success());
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var store = new FakeActiveContentStore { Active = hasOldVersion ? Version("v1") : null, ThrowOnSave = true };

            CardContentResult result = await Coordinator(backend, store, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(store.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_when_an_update_lacks_space_keeps_the_complete_old_version_ready()
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 100));
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            var store = new FakeActiveContentStore { Active = Version("v1") };

            CardContentResult result = await Coordinator(backend, store, new FakeRuntimeEnvironment { AvailableBytes = 1 }).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.ReadyWithOldVersion));
            Assert.That(result.Version.ContentVersion, Is.EqualTo("v1"));
        }

        private static IEnumerable<StartupCase> StartupCases()
        {
            yield return new StartupCase("first install succeeds", null, Manifest("v2", Bundle("a", 100)), CardContentBackendResult.Success(), CardContentBackendResult.Success(), CardContentState.Ready, 1, 1);
            yield return new StartupCase("first install manifest fails", null, null, null, null, CardContentState.FatalFirstInstallFailure, 0, 0, manifestFailure: true);
            yield return new StartupCase("old install manifest fails", Version("v1"), null, null, null, CardContentState.ReadyWithOldVersion, 0, 0, manifestFailure: true);
            yield return new StartupCase("old install upgrades", Version("v1"), Manifest("v2", Bundle("a", 100)), CardContentBackendResult.Success(), CardContentBackendResult.Success(), CardContentState.Ready, 1, 1);
            yield return new StartupCase("old install third bundle fails", Version("v1"), Manifest("v2", Bundle("a", 100), Bundle("b", 100), Bundle("c", 100)), Failure(CardContentBackendStatus.NetworkFailure), null, CardContentState.ReadyWithOldVersion, 0, 0, failedStageIndex: 2);
            yield return new StartupCase("already current", Version("v1"), Manifest("v1", Bundle("a", 100)), null, null, CardContentState.Ready, 0, 0, cacheAll: true);
            yield return new StartupCase("carrier data awaits consent", null, Manifest("v2", Bundle("a", 100)), null, null, CardContentState.AwaitingMobileConsent, 0, 0, carrierData: true);
            yield return new StartupCase("space is insufficient", null, Manifest("v2", Bundle("a", 100)), null, null, CardContentState.InsufficientSpace, 0, 0, availableBytes: 209);
        }

        private static void Configure(FakeCardContentBackend backend, StartupCase scenario)
        {
            if (scenario.ActiveVersion != null)
            {
                backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            }

            backend.EnqueueManifest(scenario.ManifestFailure
                ? FailureManifest(CardContentBackendStatus.NetworkFailure)
                : CardContentBackendResult<CardContentManifest>.Success(scenario.Manifest));
            if (scenario.Manifest == null || scenario.ManifestFailure)
            {
                return;
            }

            foreach (CardBundleRecord bundle in scenario.Manifest.Bundles)
            {
                backend.EnqueueCached(bundle, scenario.CacheAll);
            }

            if (scenario.CarrierData || scenario.AvailableBytes.HasValue)
            {
                return;
            }

            for (int index = 0; index < scenario.Manifest.Bundles.Count; index++)
            {
                backend.EnqueueStage(index == scenario.FailedStageIndex ? scenario.StageResult : CardContentBackendResult.Success());
                if (index == scenario.FailedStageIndex)
                {
                    break;
                }
            }

            if (scenario.FailedStageIndex < 0 && !scenario.CacheAll)
            {
                backend.EnqueueActivate(scenario.ActivateResult);
            }
        }

        private static CardContentBackendResult Failure(CardContentBackendStatus status)
        {
            return CardContentBackendResult.Failure(status, "failed");
        }

        [Test]
        public async Task EnsureReadyAsync_without_a_valid_manifest_snapshot_does_not_offer_the_old_version_as_fallback()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueLoadActiveCatalog(CardContentBackendResult.Success());
            backend.EnqueueManifest(FailureManifest(CardContentBackendStatus.NetworkFailure));
            var versions = new FakeActiveContentStore { Active = Version("v1") };
            var snapshots = new FakeActiveManifestStore();

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(versions.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_reports_retryable_failure_when_invalid_records_cannot_be_cleared()
        {
            var backend = new FakeCardContentBackend();
            var versions = new FakeActiveContentStore { Active = Version("v1"), ThrowOnClear = true };
            var snapshots = new FakeActiveManifestStore();

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(result.ErrorMessage, Does.Contain("Could not clear invalid"));
        }

        [Test]
        public async Task EnsureReadyAsync_clears_an_orphaned_manifest_snapshot_before_first_install_failure()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(FailureManifest(CardContentBackendStatus.NetworkFailure));
            var versions = new FakeActiveContentStore();
            var snapshots = new FakeActiveManifestStore { Active = Manifest("orphan") };

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(versions.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_clears_identity_mismatched_snapshot_before_fallback()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(FailureManifest(CardContentBackendStatus.NetworkFailure));
            var versions = new FakeActiveContentStore { Active = Version("v1") };
            var snapshots = new FakeActiveManifestStore { Active = Manifest("v2") };

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.FatalFirstInstallFailure));
            Assert.That(versions.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_counts_only_missing_bundles_in_aggregate_download_progress()
        {
            CardContentManifest manifest = Manifest("v2", Bundle("cached", 100), Bundle("missing", 200));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], true);
            backend.EnqueueCached(manifest.Bundles[1], false);
            backend.EnqueueStage(CardContentBackendResult.Success(), new CardDownloadProgress(100, 200));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var values = new List<CardContentProgress>();

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), new CollectingProgress<CardContentProgress>(values), CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.Ready));
            Assert.That(values.Where(value => value.State == CardContentState.Downloading).Select(value => value.TotalBytes), Is.All.EqualTo(200));
            Assert.That(values.Last(value => value.State == CardContentState.Downloading).DownloadedBytes, Is.EqualTo(200));
        }

        [TestCase(3, CardContentState.InsufficientSpace)]
        [TestCase(4, CardContentState.Ready)]
        public async Task EnsureReadyAsync_rounds_the_ten_percent_disk_headroom_up(long availableBytes, CardContentState expected)
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 1), Bundle("b", 1));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueCached(manifest.Bundles[1], false);
            if (expected == CardContentState.Ready)
            {
                backend.EnqueueStage(CardContentBackendResult.Success());
                backend.EnqueueStage(CardContentBackendResult.Success());
                backend.EnqueueActivate(CardContentBackendResult.Success());
            }

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment { AvailableBytes = availableBytes }).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(expected));
        }

        [Test]
        public async Task EnsureReadyAsync_treats_overflowing_space_requirements_as_insufficient()
        {
            CardContentManifest manifest = Manifest("v2", Bundle("huge", long.MaxValue));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.InsufficientSpace));
        }

        [Test]
        public async Task EnsureReadyAsync_activates_an_empty_manifest_without_download_progress()
        {
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(Manifest("v2")));
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var values = new List<CardContentProgress>();

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), new CollectingProgress<CardContentProgress>(values), CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.Ready));
            Assert.That(values.Any(value => value.State == CardContentState.Downloading), Is.False);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task EnsureReadyAsync_stage_or_activation_cancellation_is_retryable(bool cancelDuringStage)
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 1));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(cancelDuringStage ? Failure(CardContentBackendStatus.Cancelled) : CardContentBackendResult.Success());
            if (!cancelDuringStage) backend.EnqueueActivate(Failure(CardContentBackendStatus.Cancelled));

            CardContentResult result = await Coordinator(backend, new FakeActiveContentStore(), new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
        }

        [Test]
        public async Task EnsureReadyAsync_snapshot_save_failure_clears_both_active_records_and_reports_retryable_failure()
        {
            CardContentManifest manifest = Manifest("v2", Bundle("a", 1));
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(CardContentBackendResult.Success());
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var versions = new FakeActiveContentStore();
            var snapshots = new FakeActiveManifestStore { ThrowOnSave = true };

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(result.ErrorMessage, Does.Contain("snapshot save failed"));
            Assert.That(versions.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task EnsureReadyAsync_snapshot_clear_failure_never_claims_an_invalid_record_was_cleared()
        {
            var backend = new FakeCardContentBackend();
            var versions = new FakeActiveContentStore { Active = Version("v1") };
            var snapshots = new FakeActiveManifestStore { Active = Manifest("v2"), ThrowOnClear = true };

            CardContentResult result = await new CardContentCoordinator(backend, versions, snapshots, new FakeRuntimeEnvironment()).EnsureReadyAsync(new CardContentRequest(), null, CancellationToken.None);

            Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
            Assert.That(result.ErrorMessage, Does.Contain("snapshot clear failed"));
            Assert.That(versions.ClearCallCount, Is.EqualTo(1));
            Assert.That(snapshots.ClearCallCount, Is.EqualTo(1));
        }

        private static CardContentCoordinator Coordinator(FakeCardContentBackend backend, FakeActiveContentStore store, FakeRuntimeEnvironment environment)
        {
            return new CardContentCoordinator(backend, store, new FakeActiveManifestStore { Active = store.Active == null ? null : Manifest(store.Active.ContentVersion) }, environment);
        }

        private static CardContentBackendResult<CardContentManifest> FailureManifest(CardContentBackendStatus status)
        {
            return CardContentBackendResult<CardContentManifest>.Failure(status, "failed");
        }

        private static ActiveContentVersion Version(string version)
        {
            return new ActiveContentVersion
            {
                ContentVersion = version,
                CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json",
                CatalogHash = new string('0', 32),
                InstalledAtUtc = DateTime.UtcNow
            };
        }

        private static CardContentManifest Manifest(string version, params CardBundleRecord[] bundles)
        {
            return new CardContentManifest
            {
                ContentVersion = version,
                CatalogUrl = "https://cdn.example.com/releases/" + version + "/catalog.json",
                CatalogHash = new string('0', 32),
                Platform = "WindowsPlayer",
                TotalBytes = bundles.Sum(bundle => bundle.SizeBytes),
                Bundles = bundles.ToList()
            };
        }

        private static CardBundleRecord Bundle(string name, long size)
        {
            return new CardBundleRecord { Name = name, Url = "https://cdn.example.com/releases/v2/" + name, SizeBytes = size, Hash128 = new string('1', 32), Sha256 = new string('a', 64) };
        }

        public sealed class StartupCase
        {
            public StartupCase(string name, ActiveContentVersion activeVersion, CardContentManifest manifest, CardContentBackendResult stageResult, CardContentBackendResult activateResult, CardContentState expectedResult, int expectedActivateCalls, int expectedSaveCalls, bool manifestFailure = false, int failedStageIndex = -1, bool cacheAll = false, bool carrierData = false, long? availableBytes = null)
            {
                Name = name; ActiveVersion = activeVersion; Manifest = manifest; StageResult = stageResult; ActivateResult = activateResult; ExpectedResult = expectedResult; ExpectedActivateCalls = expectedActivateCalls; ExpectedSaveCalls = expectedSaveCalls; ManifestFailure = manifestFailure; FailedStageIndex = failedStageIndex; CacheAll = cacheAll; CarrierData = carrierData; AvailableBytes = availableBytes;
            }

            public string Name { get; private set; }
            public ActiveContentVersion ActiveVersion { get; private set; }
            public CardContentManifest Manifest { get; private set; }
            public CardContentBackendResult StageResult { get; private set; }
            public CardContentBackendResult ActivateResult { get; private set; }
            public CardContentState ExpectedResult { get; private set; }
            public int ExpectedActivateCalls { get; private set; }
            public int ExpectedSaveCalls { get; private set; }
            public bool ManifestFailure { get; private set; }
            public int FailedStageIndex { get; private set; }
            public bool CacheAll { get; private set; }
            public bool CarrierData { get; private set; }
            public long? AvailableBytes { get; private set; }
            public CardContentState[] ExpectedStates
            {
                get
                {
                    switch (Name)
                    {
                        case "first install succeeds": return new[] { CardContentState.Checking, CardContentState.Downloading, CardContentState.Downloading, CardContentState.Validating, CardContentState.Ready };
                        case "first install manifest fails": return new[] { CardContentState.Checking, CardContentState.FatalFirstInstallFailure };
                        case "old install manifest fails": return new[] { CardContentState.Checking, CardContentState.ReadyWithOldVersion };
                        case "old install upgrades": return new[] { CardContentState.Checking, CardContentState.Downloading, CardContentState.Downloading, CardContentState.Validating, CardContentState.Ready };
                        case "old install third bundle fails": return new[] { CardContentState.Checking, CardContentState.Downloading, CardContentState.Downloading, CardContentState.Downloading, CardContentState.Downloading, CardContentState.Downloading, CardContentState.ReadyWithOldVersion };
                        case "already current": return new[] { CardContentState.Checking, CardContentState.Ready };
                        case "carrier data awaits consent": return new[] { CardContentState.Checking, CardContentState.AwaitingMobileConsent };
                        case "space is insufficient": return new[] { CardContentState.Checking, CardContentState.InsufficientSpace };
                        default: throw new InvalidOperationException(Name);
                    }
                }
            }
            public string ExpectedVersion
            {
                get
                {
                    if (ExpectedResult == CardContentState.ReadyWithOldVersion || Name == "already current") return "v1";
                    return ExpectedResult == CardContentState.Ready ? "v2" : null;
                }
            }
            public override string ToString() { return Name; }
        }

        private sealed class FakeActiveContentStore : IActiveContentStore
        {
            public ActiveContentVersion Active { get; set; }
            public bool ThrowOnSave { get; set; }
            public bool ThrowOnClear { get; set; }
            public int SaveCallCount { get; private set; }
            public int ClearCallCount { get; private set; }
            public ActiveContentVersion Load() { return Active; }
            public void Save(ActiveContentVersion version) { SaveCallCount++; if (ThrowOnSave) throw new InvalidOperationException("save failed"); Active = version; }
            public void Clear() { ClearCallCount++; if (ThrowOnClear) throw new InvalidOperationException("clear failed"); Active = null; }
        }

        private sealed class FakeRuntimeEnvironment : IRuntimeEnvironment
        {
            public bool CarrierDataNetwork { get; set; }
            public long? AvailableBytes { get; set; }
            public Uri GetManifestUri() { return new Uri("https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json"); }
            public bool IsCarrierDataNetwork { get { return CarrierDataNetwork; } }
            public RuntimePlatform Platform { get { return RuntimePlatform.WindowsPlayer; } }
            public bool TryGetAvailableBytes(out long bytes) { bytes = AvailableBytes.GetValueOrDefault(); return AvailableBytes.HasValue; }
        }

        private sealed class FakeActiveManifestStore : IActiveManifestStore
        {
            public CardContentManifest Active { get; set; }
            public bool ThrowOnSave { get; set; }
            public bool ThrowOnClear { get; set; }
            public int ClearCallCount { get; private set; }
            public CardContentManifest Load(RuntimePlatform platform) { return Active; }
            public void Save(CardContentManifest manifest, RuntimePlatform platform) { if (ThrowOnSave) throw new InvalidOperationException("snapshot save failed"); Active = manifest; }
            public void Clear() { ClearCallCount++; if (ThrowOnClear) throw new InvalidOperationException("snapshot clear failed"); Active = null; }
        }

        private sealed class CollectingProgress<T> : IProgress<T>
        {
            private readonly ICollection<T> values;
            public CollectingProgress(ICollection<T> values) { this.values = values; }
            public void Report(T value) { values.Add(value); }
        }
    }

    public sealed class CardContentBootstrapperTests
    {
        [Test]
        public async Task StorageInitializationFailureIsReported()
        {
            var host = new GameObject("storage-failure");
            try
            {
                CardContentBootstrapper bootstrapper = host.AddComponent<CardContentBootstrapper>();
                bootstrapper.ConfigureFactoryForTests(() =>
                    throw new InvalidOperationException("Card content storage initialization failed: denied"));
                CardContentResult result = null;
                bootstrapper.Completed.AddListener(value => result = value);

                bootstrapper.Retry();
                await bootstrapper.CurrentOperation;

                Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
                Assert.That(result.ErrorMessage, Does.Contain("storage initialization failed"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public async Task Retry_waits_for_cancelled_generation_convergence_and_suppresses_its_late_progress_and_result()
        {
            var backend = new OverlapBackend(BootstrapManifest());
            var sources = new List<TrackingOperationCancellation>();
            var progress = new List<CardContentProgress>();
            var results = new List<CardContentResult>();
            GameObject gameObject = new GameObject("card-content-bootstrapper-overlap-test");
            try
            {
                CardContentBootstrapper bootstrapper = gameObject.AddComponent<CardContentBootstrapper>();
                bootstrapper.ConfigureForTests(
                    new CardContentCoordinator(backend, new BootstrapStore(), new BootstrapManifestStore(), new BootstrapEnvironment()),
                    () => { var source = new TrackingOperationCancellation(); sources.Add(source); return source; },
                    backend);
                bootstrapper.ProgressChanged.AddListener(progress.Add);
                bootstrapper.Completed.AddListener(results.Add);

                bootstrapper.Retry();
                await backend.StageEntered.Task;
                int progressBeforeRetry = progress.Count;
                bootstrapper.Retry();
                await Task.Yield();

                Assert.That(backend.FetchCallCount, Is.EqualTo(1), "The second generation must wait for the first operation to converge.");
                backend.ReportLateProgress();
                Assert.That(progress.Count, Is.EqualTo(progressBeforeRetry));
                backend.CompleteFirstStage();
                await bootstrapper.CurrentOperation;

                Assert.That(backend.FetchCallCount, Is.EqualTo(2));
                Assert.That(results, Has.Count.EqualTo(1));
                Assert.That(sources, Has.Count.EqualTo(2));
                Assert.That(sources.Select(source => source.DisposeCallCount), Is.All.EqualTo(1));
            }
            finally
            {
                typeof(CardContentBootstrapper).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(gameObject.GetComponent<CardContentBootstrapper>(), null);
                UnityEngine.Object.DestroyImmediate(gameObject);
            }

            Assert.That(backend.DisposeCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Retry_serializes_generations_and_disposes_each_operation_source_once()
        {
            CardContentManifest manifest = BootstrapManifest();
            var backend = new FakeCardContentBackend();
            for (int index = 0; index < 2; index++)
            {
                backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
                backend.EnqueueCached(manifest.Bundles[0], false);
                backend.EnqueueStage(CardContentBackendResult.Success());
                backend.EnqueueActivate(CardContentBackendResult.Success());
            }
            var sources = new List<TrackingOperationCancellation>();
            GameObject gameObject = new GameObject("card-content-bootstrapper-source-test");
            try
            {
                CardContentBootstrapper bootstrapper = gameObject.AddComponent<CardContentBootstrapper>();
                bootstrapper.ConfigureForTests(
                    new CardContentCoordinator(backend, new BootstrapStore(), new BootstrapManifestStore(), new BootstrapEnvironment()),
                    () => { var source = new TrackingOperationCancellation(); sources.Add(source); return source; });

                bootstrapper.Retry();
                await bootstrapper.CurrentOperation;
                bootstrapper.Retry();
                await bootstrapper.CurrentOperation;

                Assert.That(sources, Has.Count.EqualTo(2));
                Assert.That(sources.Select(source => source.DisposeCallCount), Is.All.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public async Task ConfirmMobileData_retries_the_waiting_operation_with_consent()
        {
            CardContentManifest manifest = BootstrapManifest();
            var backend = new FakeCardContentBackend();
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueManifest(CardContentBackendResult<CardContentManifest>.Success(manifest));
            backend.EnqueueCached(manifest.Bundles[0], false);
            backend.EnqueueStage(CardContentBackendResult.Success());
            backend.EnqueueActivate(CardContentBackendResult.Success());
            var results = new List<CardContentResult>();
            GameObject gameObject = new GameObject("card-content-bootstrapper-test");
            try
            {
                CardContentBootstrapper bootstrapper = gameObject.AddComponent<CardContentBootstrapper>();
                bootstrapper.ConfigureForTests(new CardContentCoordinator(backend, new BootstrapStore(), new BootstrapManifestStore(), new BootstrapEnvironment { Carrier = true }));
                bootstrapper.Completed.AddListener(results.Add);

                bootstrapper.Retry();
                await bootstrapper.CurrentOperation;
                Assert.That(results.Last().State, Is.EqualTo(CardContentState.AwaitingMobileConsent));

                bootstrapper.ConfirmMobileData();
                Task confirmedOperation = bootstrapper.CurrentOperation;
                bootstrapper.ConfirmMobileData();
                Assert.That(bootstrapper.CurrentOperation, Is.SameAs(confirmedOperation));
                await bootstrapper.CurrentOperation;
                Assert.That(results.Last().State, Is.EqualTo(CardContentState.Ready));
                Assert.That(results, Has.Count.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public async Task OnDestroy_cancels_the_current_operation()
        {
            var backend = new BlockingManifestBackend();
            GameObject gameObject = new GameObject("card-content-bootstrapper-cancellation-test");
            CardContentBootstrapper bootstrapper = gameObject.AddComponent<CardContentBootstrapper>();
            bootstrapper.ConfigureForTests(new CardContentCoordinator(backend, new BootstrapStore(), new BootstrapManifestStore(), new BootstrapEnvironment()));
            bootstrapper.Retry();
            Task operation = bootstrapper.CurrentOperation;

            // EditMode does not dispatch OnDestroy through DestroyImmediate or SendMessage.
            // Invoke the lifecycle handler itself so this remains an EditMode cancellation test.
            typeof(CardContentBootstrapper).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(bootstrapper, null);
            await operation;

            UnityEngine.Object.DestroyImmediate(gameObject);

            Assert.That(backend.CancellationObserved, Is.True);
        }

        private static CardContentManifest BootstrapManifest()
        {
            return new CardContentManifest
            {
                ContentVersion = "v2", Platform = "WindowsPlayer", CatalogUrl = "https://cdn.example.com/releases/v2/catalog.json", CatalogHash = new string('0', 32),
                TotalBytes = 1,
                Bundles = new List<CardBundleRecord> { new CardBundleRecord { Name = "a", Url = "https://cdn.example.com/releases/v2/a", SizeBytes = 1, Hash128 = new string('1', 32), Sha256 = new string('a', 64) } }
            };
        }

        private sealed class BootstrapStore : IActiveContentStore
        {
            public ActiveContentVersion Load() { return null; }
            public void Save(ActiveContentVersion version) { }
            public void Clear() { }
        }

        private sealed class BootstrapEnvironment : IRuntimeEnvironment
        {
            public bool Carrier { get; set; }
            public Uri GetManifestUri() { return new Uri("https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json"); }
            public bool IsCarrierDataNetwork { get { return Carrier; } }
            public RuntimePlatform Platform { get { return RuntimePlatform.WindowsPlayer; } }
            public bool TryGetAvailableBytes(out long bytes) { bytes = 0; return false; }
        }

        private sealed class BootstrapManifestStore : IActiveManifestStore
        {
            public CardContentManifest Load(RuntimePlatform platform) { return null; }
            public void Save(CardContentManifest manifest, RuntimePlatform platform) { }
            public void Clear() { }
        }

        private sealed class BlockingManifestBackend : ICardContentBackend
        {
            public bool CancellationObserved { get; private set; }
            public Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public Task<CardContentBackendResult<CardContentPayload>> LoadCardDataAsync(CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken)
            {
                var source = new TaskCompletionSource<CardContentBackendResult<CardContentManifest>>();
                cancellationToken.Register(() => { CancellationObserved = true; source.TrySetResult(CardContentBackendResult<CardContentManifest>.Failure(CardContentBackendStatus.Cancelled, "cancelled")); });
                return source.Task;
            }
            public bool IsBundleCached(CardBundleRecord record) { return false; }
            public Task<CardContentBackendResult> StageBundleAsync(CardBundleRecord record, IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public void Dispose() { }
        }

        private sealed class OverlapBackend : ICardContentBackend
        {
            private readonly CardContentManifest manifest;
            private readonly TaskCompletionSource<CardContentBackendResult> firstStage = new TaskCompletionSource<CardContentBackendResult>();
            private IProgress<CardDownloadProgress> firstProgress;
            public readonly TaskCompletionSource<bool> StageEntered = new TaskCompletionSource<bool>();
            public int FetchCallCount { get; private set; }
            public int DisposeCallCount { get; private set; }
            public OverlapBackend(CardContentManifest manifest) { this.manifest = manifest; }
            public Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public Task<CardContentBackendResult<CardContentPayload>> LoadCardDataAsync(CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken)
            {
                FetchCallCount++;
                return Task.FromResult(FetchCallCount == 1 ? CardContentBackendResult<CardContentManifest>.Success(manifest) : CardContentBackendResult<CardContentManifest>.Failure(CardContentBackendStatus.NetworkFailure, "second generation"));
            }
            public bool IsBundleCached(CardBundleRecord record) { return false; }
            public Task<CardContentBackendResult> StageBundleAsync(CardBundleRecord record, IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken)
            {
                firstProgress = progress;
                StageEntered.TrySetResult(true);
                return firstStage.Task;
            }
            public void ReportLateProgress() { firstProgress.Report(new CardDownloadProgress(1, 1)); }
            public void CompleteFirstStage() { firstStage.TrySetResult(CardContentBackendResult.Success()); }
            public Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken) { throw new NotSupportedException(); }
            public void Dispose() { DisposeCallCount++; }
        }

        private sealed class TrackingOperationCancellation : IOperationCancellation
        {
            private readonly CancellationTokenSource source = new CancellationTokenSource();
            public int DisposeCallCount { get; private set; }
            public CancellationToken Token { get { return source.Token; } }
            public bool IsCancellationRequested { get { return source.IsCancellationRequested; } }
            public void Cancel() { source.Cancel(); }
            public void Dispose() { DisposeCallCount++; source.Dispose(); }
        }
    }
}
