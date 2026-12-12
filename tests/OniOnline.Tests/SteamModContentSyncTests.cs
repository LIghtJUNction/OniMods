using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OniOnline.Runtime;
using OniOnline.Sdk;

internal static class SteamModContentSyncTests
{
    internal static void Run(System.Action<bool, string> check)
    {
        var expected = Entry("test", "1", 'a', true);
        var required = Manifest(expected);
        var installed = Manifest();
        var plan = ModSyncPlanner.Compare(required, installed);
        var fake = new FakeSteam();
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            check(!sync.Begin(plan, "unconfirmed", 0) && fake.Inspections == 0, "unconfirmed plan makes no Steam calls");
            installed = Manifest(Entry("other", "1", 'b', true));
            check(!sync.Begin(plan, plan.Fingerprint, 0) && fake.Inspections == 0, "changed installed manifest invalidates confirmation");
            installed = Manifest();
            check(sync.Begin(plan, plan.Fingerprint, 0), "exact confirmed plan starts");
            check(fake.Inspections == 1 && fake.Subscriptions == 1 && fake.Downloads == 1, "metadata precedes subscription and download");
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading && !sync.CanJoin, "download in progress does not allow joining");
            fake.State.Installed = true; fake.State.HasInstallInfo = true; fake.State.Pending = true;
            fake.Emit(7, SteamModContentSync.OniAppId, true);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading, "installed flag with pending download is incomplete");
            fake.State.Pending = false; fake.State.NeedsUpdate = true;
            sync.Tick(1);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading, "needs-update package remains incomplete");
            fake.State.NeedsUpdate = false;
            fake.Emit(99, SteamModContentSync.OniAppId, true);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading, "unrelated item callback cannot complete a job");
            fake.Emit(7, 123, true);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading, "foreign app callback cannot complete a job");
            fake.Emit(7, SteamModContentSync.OniAppId, true);
            check(sync.Status.Single().Stage == ModContentSyncStage.AwaitingNativeInstall && !sync.CanJoin, "Steam installation waits for native installed and loaded evidence");
            installed = Manifest(Entry("test", "1", 'a', false));
            check(!sync.RefreshNativeCatalog() && sync.Status.Single().Stage == ModContentSyncStage.AwaitingActivation, "matching downloaded but disabled mod cannot join");
            var afterDownload = sync.LatestNativePlan;
            check(afterDownload != null && afterDownload.Fingerprint != plan.Fingerprint &&
                afterDownload.RequiredFingerprint == plan.RequiredFingerprint && !afterDownload.CanJoin,
                "downloaded native content yields a new review fingerprint while admission remains closed");
            check(!NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, required, installed, out _, out _) &&
                NativeModActivationRequest.TryCreate(afterDownload, afterDownload.Fingerprint, required, installed, out _, out _),
                "activation requires confirmation of the refreshed plan rather than the old download consent");
            installed = required;
            check(sync.RefreshNativeCatalog() && sync.Status.Single().Stage == ModContentSyncStage.Verified, "exact enabled native manifest allows joining");
            installed = Manifest(Entry("test", "1", 'b', true));
            check(!sync.RefreshNativeCatalog() && sync.Status.Single().Stage != ModContentSyncStage.Verified, "changed digest revokes verified status");
        }
        check(fake.Disposed, "controller disposes callback adapter");

        foreach (var bad in new[] { "wrong_item", "wrong_app", "banned", "details_failed", "sdk_throw", "subscribe_failed", "download_rejected", "state_failed" })
        {
            installed = Manifest(); fake = new FakeSteam { Fault = bad };
            using (var sync = new SteamModContentSync(fake, () => installed, () => required))
            {
                sync.Begin(plan, plan.Fingerprint, 0);
                check(sync.Status.Single().Stage == ModContentSyncStage.Failed && !sync.CanJoin, bad + " fails closed");
                if (bad.StartsWith("wrong_", StringComparison.Ordinal) || bad == "banned" || bad == "details_failed")
                    check(fake.Subscriptions == 0 && fake.Downloads == 0, bad + " is rejected before subscription");
            }
        }

        installed = Manifest(); fake = new FakeSteam { HoldInspection = true };
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            sync.Begin(plan, plan.Fingerprint, 0);
            var cancelled = fake.PendingInspection;
            sync.Cancel(); cancelled(new SteamModDetails { ItemId = 7, ConsumerAppId = SteamModContentSync.OniAppId, Success = true });
            check(fake.Subscriptions == 0 && fake.Downloads == 0 && sync.LatestNativePlan == null, "late cancelled query callback has no side effects or retained native plan");
            sync.Begin(plan, plan.Fingerprint, 1);
            installed = Manifest(Entry("extra", "1", 'b', true));
            fake.PendingInspection(new SteamModDetails { ItemId = 7, ConsumerAppId = SteamModContentSync.OniAppId, Success = true });
            check(fake.Subscriptions == 0 && fake.Downloads == 0 && sync.Error == "mod_sync_plan_changed", "catalog drift during metadata query invalidates subsequent mutation");
        }

        installed = Manifest(); fake = new FakeSteam();
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            sync.Begin(plan, plan.Fingerprint, 0);
            sync.Cancel();
            sync.Begin(plan, plan.Fingerprint, 1);
            fake.State.Downloading = true;
            fake.Emit(7, SteamModContentSync.OniAppId, false);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading, "stale failure callback cannot fail a current active Steam download");
            fake.State.Downloading = false;
            fake.Emit(7, SteamModContentSync.OniAppId, false);
            check(sync.Status.Single().Stage == ModContentSyncStage.Downloading && sync.Status.Single().Error == "steam_download_callback_failed", "download callback failure is reported without trusting its request generation");
        }

        installed = Manifest(); fake = new FakeSteam { HoldInspection = true };
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            sync.Begin(plan, plan.Fingerprint, 0); sync.Tick(61);
            check(sync.Status.Single().Stage == ModContentSyncStage.Failed, "metadata callback timeout is bounded");
        }
        installed = Manifest(); fake = new FakeSteam { HoldInspection = true };
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            sync.Begin(plan, plan.Fingerprint, 0);
            var callback = fake.PendingInspection;
            sync.RefreshNativeCatalog();
            required = Manifest(Entry("test", "2", 'b', true)); sync.Tick(1);
            callback(new SteamModDetails { ItemId = 7, ConsumerAppId = SteamModContentSync.OniAppId, Success = true });
            check(!sync.CanJoin && sync.LatestNativePlan == null && fake.Subscriptions == 0 && sync.Error == "mod_sync_plan_changed", "authority requirement change invalidates outstanding requests and native review");
            required = plan.RequiredManifest;
        }
        var many = Manifest(Enumerable.Range(1, 9).Select(i => Entry("mod" + i, "1", 'a', true, (ulong)i)).ToArray());
        fake = new FakeSteam { HoldInspection = true };
        using (var sync = new SteamModContentSync(fake, () => Manifest(), () => many))
        {
            var manyPlan = ModSyncPlanner.Compare(many, Manifest()); sync.Begin(manyPlan, manyPlan.Fingerprint, 0);
            check(fake.Inspections == 4, "Workshop requests have a concurrency limit");
        }

        var local = new ModManifestEntry("local", "1", ModSyncPolicy.Required, ModDistributionSource.Local, 0, new string('a', 64));
        installed = Manifest(Entry("extra", "1", 'b', true)); fake = new FakeSteam();
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            required = Manifest(local); var manual = ModSyncPlanner.Compare(required, installed); sync.Begin(manual, manual.Fingerprint, 0);
            check(fake.Inspections == 0 && fake.Subscriptions == 0 && fake.Downloads == 0, "local and unexpected mods never download or upload automatically");
            check(sync.Status.All(s => s.Stage == ModContentSyncStage.ManualActionRequired), "manual actions remain explicit");
        }
        required = Manifest(); installed = Manifest(Entry("extra", "1", 'b', true)); fake = new FakeSteam();
        using (var sync = new SteamModContentSync(fake, () => installed, () => required))
        {
            var extras = ModSyncPlanner.Compare(required, installed); sync.Begin(extras, extras.Fingerprint, 0);
            installed = Manifest(); check(sync.RefreshNativeCatalog(), "removing extra loaded mod clears admission gate");
            installed = extras.InstalledManifest;
            check(!sync.RefreshNativeCatalog() && sync.Status.Single().Stage == ModContentSyncStage.ManualActionRequired,
                "reintroduced extra required mod revokes verified status");
        }
        Activation(check);
        NativeModActivationAdapterTests.Run(check);
        Catalog(check);
        InactiveCatalogContent(check);
        Diagnostics(check);
        RuntimePolicy(check);
        NativeReviewFailure(check);
        NativeInstallDeadline(check);
    }

    private static void NativeInstallDeadline(System.Action<bool, string> check)
    {
        var required = Manifest(Entry("test", "1", 'a', true));
        foreach (bool wrongDigest in new[] { false, true })
        {
            var installed = wrongDigest ? Manifest(Entry("test", "1", 'b', false)) : Manifest();
            var plan = ModSyncPlanner.Compare(required, installed);
            var fake = new FakeSteam();
            using (var sync = new SteamModContentSync(fake, () => installed, () => required))
            {
                sync.Begin(plan, plan.Fingerprint, 0);
                sync.Tick(5);
                fake.State.Installed = true; fake.State.HasInstallInfo = true;
                fake.Emit(7, SteamModContentSync.OniAppId, true);
                foreach (double now in new[] { 30d, 60d, 120d, 304d })
                {
                    sync.Tick(now); sync.RefreshNativeCatalog();
                }
                check(sync.Status.Single().Stage == ModContentSyncStage.AwaitingNativeInstall && !sync.CanJoin,
                    "native install wait starts after Steam completion and tolerates bounded loader delay");
                sync.Tick(305);
                check(sync.Status.Single().Stage == ModContentSyncStage.ManualActionRequired &&
                    sync.Status.Single().Error == "native_mod_install_timeout" && !sync.CanJoin,
                    "completed Steam package cannot leave missing or mismatched native content waiting forever");
                check(ModSyncRuntimePolicy.NeedsNativeRefresh(sync.Status) &&
                    ModSyncRuntimePolicy.ErrorKey(sync.Status.Single().Error) == "mod_sync.error_install",
                    "native install timeout exposes a localized manual remedy and permits later catalog recovery");
                fake.Emit(7, SteamModContentSync.OniAppId, true);
                sync.Tick(306); sync.RefreshNativeCatalog();
                check(sync.Status.Single().Stage == ModContentSyncStage.ManualActionRequired &&
                    sync.Status.Single().Error == "native_mod_install_timeout" && !sync.CanJoin,
                    "repeated callbacks and unsuccessful catalog reads do not reset the native install deadline");
                installed = Manifest(Entry("test", "1", 'a', false));
                check(!sync.RefreshNativeCatalog() && sync.Status.Single().Stage == ModContentSyncStage.AwaitingActivation &&
                    sync.Status.Single().Error == "" && sync.LatestNativePlan.Fingerprint != plan.Fingerprint,
                    "late matching installed content recovers into a fresh activation review without admission");
            }
        }

        var disabled = Manifest(Entry("test", "1", 'a', false));
        var activationPlan = ModSyncPlanner.Compare(required, disabled);
        using (var sync = new SteamModContentSync(new FakeSteam(), () => disabled, () => required))
        {
            sync.Begin(activationPlan, activationPlan.Fingerprint, 0);
            sync.Tick(3600);
            check(sync.Status.Single().Stage == ModContentSyncStage.AwaitingActivation && !sync.CanJoin,
                "waiting for player activation has no installation timeout or automatic enablement");
        }
    }

    private static void Activation(System.Action<bool, string> check)
    {
        var required = Manifest(Entry("test", "1", 'a', true));
        var installed = Manifest(Entry("test", "1", 'a', false));
        var plan = ModSyncPlanner.Compare(required, installed);
        NativeModActivationRequest request; string error;
        check(NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, required, installed, out request, out error) &&
            request.Changes.Count == 1 && request.Changes[0].Enable, "activation preparation binds exact matching disabled content");
        check(!NativeModActivationRequest.TryCreate(plan, "stale", required, installed, out request, out error), "activation rejects unconfirmed plan");
        var wrong = Manifest(Entry("test", "2", 'b', false)); plan = ModSyncPlanner.Compare(required, wrong);
        check(plan.Changes.Single().Kind == ModSyncChangeKind.Disabled &&
            !NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, required, wrong, out request, out error), "disabled comparison cannot hide wrong version or hash during activation");
        installed = Manifest(Entry("extra", "1", 'b', true)); plan = ModSyncPlanner.Compare(Manifest(), installed);
        check(NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, Manifest(), installed, out request, out error) &&
            !request.Changes.Single().Enable, "extra required mod produces explicit disable request without performing it");
        ActivationOperations(check);
        DisabledCopyActivation(check);
        RestartOnlyActivation(check);
    }

    private static void RestartOnlyActivation(System.Action<bool, string> check)
    {
        var required = Manifest(Entry("test", "1", 'a', true));
        var installed = Manifest(Entry("test", "1", 'a', false));
        var plan = ModSyncPlanner.Compare(required, installed);
        check(NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, required, installed,
            out var request, out var error), "verified disk content can prepare a restart while old code remains loaded");
        int writes = 0, saves = 0;
        var target = Target(Entry("test", "1", 'a', true), _ => writes++, loaded: true);
        check(!NativeModActivationOperations.TryApply(new[] { target }, request.Changes,
                () => { saves++; return true; }, out error) && error == "native_mod_activation_noop" && writes == 0 && saves == 0,
            "raw setting application still distinguishes a no-op from a settings change");
        check(NativeModActivationOperations.TryApplyReviewed(new[] { target }, request,
                () => { saves++; return true; }, out error) && writes == 0 && saves == 0 && error == "",
            "reviewed restart-only activation succeeds without rewriting an already enabled setting");
        var drifted = Target(Entry("test", "2", 'b', true), _ => writes++, loaded: true);
        check(!NativeModActivationOperations.TryApplyReviewed(new[] { drifted }, request,
                () => { saves++; return true; }, out error) && error == "native_mod_content_not_ready" && writes == 0 && saves == 0,
            "restart-only handling cannot suppress a package identity failure");
        var aligned = ModSyncPlanner.Compare(required, required);
        NativeModActivationRequest.TryCreate(aligned, aligned.Fingerprint, required, required, out var noChanges, out error);
        check(!NativeModActivationOperations.TryApplyReviewed(new[] { target }, noChanges, () => true, out error),
            "an already aligned plan cannot request a needless restart");
        var extra = Manifest(Entry("extra", "1", 'b', true));
        var disable = ModSyncPlanner.Compare(Manifest(), extra);
        NativeModActivationRequest.TryCreate(disable, disable.Fingerprint, Manifest(), extra, out request, out error);
        var unloading = Target(Entry("extra", "1", 'b', false), _ => writes++, loaded: true);
        check(NativeModActivationOperations.TryApplyReviewed(new[] { unloading }, request,
                () => { saves++; return true; }, out error) && writes == 0 && saves == 0,
            "a configured-disabled but still loaded extra mod can request its reviewed restart");
    }

    private static void DisabledCopyActivation(System.Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "oni-activation-copies-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "code.dll"), "reviewed-package");
            check(NativeModContentDigest.TryCompute(root, () => true, out var digest, out var digestError),
                "disabled copy fixture has a controlled content digest");
            var workshop = new NativeModRecord { Id = "test", Version = "1", ContentRoot = root,
                Source = ModDistributionSource.SteamWorkshop, WorkshopId = 7, Policy = ModSyncPolicy.Required, Installed = true };
            var dev = new NativeModRecord { Id = "test", Version = "dev", ContentRoot = root,
                Source = ModDistributionSource.Local, Policy = ModSyncPolicy.Required, Installed = true };
            var required = Manifest(new ModManifestEntry("test", "1", ModSyncPolicy.Required,
                ModDistributionSource.SteamWorkshop, 7, digest));
            var catalog = new NativeModCatalog(() => new[] { dev, workshop }, () => 1, () => true);
            catalog.CaptureLoadedSnapshot();
            var installed = catalog.CaptureInstalled(required);
            check(installed.IsComplete && installed.InstalledManifest.Entries.Single().Source == ModDistributionSource.SteamWorkshop,
                "native catalog selects the required disabled Workshop copy beside a Dev copy");
            var plan = ModSyncPlanner.Compare(required, installed.InstalledManifest);
            check(NativeModActivationRequest.TryCreate(plan, plan.Fingerprint, required, installed.InstalledManifest,
                out var request, out var error), "disabled Workshop copy prepares an exact reviewed activation");
            int saves = 0;
            var targets = new[] {
                new NativeModActivationTarget(dev, value => dev.ConfiguredEnabled = value),
                new NativeModActivationTarget(workshop, value => workshop.ConfiguredEnabled = value) };
            check(NativeModActivationOperations.TryApply(targets, request.Changes, () => { saves++; return true; }, out error) &&
                workshop.ConfiguredEnabled && !dev.ConfiguredEnabled && saves == 1,
                "activation enables only the reviewed disabled Workshop copy and saves once");
        }
        finally { Directory.Delete(root, true); }
    }

    private static void ActivationOperations(System.Action<bool, string> check)
    {
        bool enabled = false;
        var content = Entry("test", "1", 'a', false);
        var target = Target(content, value => enabled = value);
        var change = new[] { new NativeModActivationChange(content, true) };
        check(NativeModActivationOperations.TryApply(new[] { target }, change, () => true, out var error) &&
            enabled && target.Enabled && error == "", "activation operations apply one reviewed native setting");

        enabled = false; target.Enabled = false;
        int saveAttempts = 0;
        check(!NativeModActivationOperations.TryApply(new[] { target }, change, () => ++saveAttempts > 1, out error) &&
            !enabled && !target.Enabled && saveAttempts == 2 && error == "native_mod_settings_write_failed",
            "activation operations report the initial write failure after successfully saving rolled-back settings");

        saveAttempts = 0;
        check(!NativeModActivationOperations.TryApply(new[] { target }, change, () => { saveAttempts++; return false; }, out error) &&
            !enabled && !target.Enabled && saveAttempts == 2 && error == "native_mod_rollback_failed",
            "activation operations distinguish rollback persistence failure from a recovered initial write failure");

        var brokenRollback = Target(content, value => {
            enabled = value;
            if (!value) throw new InvalidOperationException("rollback failed");
        });
        check(!NativeModActivationOperations.TryApply(new[] { brokenRollback }, change, () => false, out error) &&
            brokenRollback.Enabled && error == "native_mod_rollback_failed",
            "activation operations report an incomplete rollback instead of hiding it");

        var duplicateContent = Entry("duplicate", "1", 'a', false);
        var duplicate = new[] { Target(duplicateContent, _ => { }), Target(duplicateContent, _ => { }) };
        check(!NativeModActivationOperations.TryApply(duplicate,
            new[] { new NativeModActivationChange(duplicateContent, true) }, () => true, out error) &&
            error == "native_mod_identity_ambiguous", "activation operations refuse ambiguous disabled sources");

        enabled = false; target.Enabled = false;
        check(!NativeModActivationOperations.TryApply(new[] { target }, new[] {
                new NativeModActivationChange(content, true), new NativeModActivationChange(content, false) },
                () => true, out error) && error == "native_mod_activation_conflict" && !enabled && !target.Enabled,
            "activation operations reject conflicting duplicate requests before mutating native settings");

        check(NativeModActivationOperations.TryApply(new[] { target }, new[] {
                new NativeModActivationChange(content, true), new NativeModActivationChange(content, true) },
                () => true, out error) && enabled && target.Enabled,
            "activation operations coalesce identical duplicate requests");

        enabled = false; target.Enabled = false;
        check(!NativeModActivationOperations.TryApply(new[] { target }, new[] {
                new NativeModActivationChange(content, true),
                new NativeModActivationChange(Entry("test", "1", 'b', false), true) },
                () => true, out error) && error == "native_mod_activation_conflict" && !enabled,
            "activation refuses duplicate requests for different reviewed content before any write");

        foreach (var different in new[] {
            Entry("test", "2", 'a', false), Entry("test", "1", 'a', false, 99),
            new ModManifestEntry("test", "1", ModSyncPolicy.Required, ModDistributionSource.Local, 0, new string('a', 64)) })
        {
            int writes = 0, saves = 0;
            var earlier = Target(Entry("earlier", "1", 'a', false), _ => writes++);
            var drifted = Target(different, _ => writes++);
            check(!NativeModActivationOperations.TryApply(new[] { earlier, drifted }, new[] {
                    new NativeModActivationChange(Entry("earlier", "1", 'a', false), true), change[0] },
                    () => { saves++; return true; }, out error) && error == "native_mod_content_not_ready" && writes == 0 && saves == 0,
                "native package source, Workshop item and version stay bound to the reviewed batch");
        }

        var otherContent = Entry("test", "2", 'b', true);
        var loadedOther = Target(otherContent, _ => { }, loaded: true);
        check(!NativeModActivationOperations.TryApply(new[] { loadedOther, target }, change,
                () => true, out error) && error == "native_mod_content_not_ready" && !enabled,
            "a different active package cannot be replaced by silently enabling an inactive copy");
        var loadedExpected = Target(Entry("test", "1", 'a', true), _ => { }, loaded: true);
        check(!NativeModActivationOperations.TryApply(new[] { loadedOther, loadedExpected }, change,
                () => true, out error) && error == "native_mod_identity_ambiguous",
            "multiple active packages stay ambiguous even when only one matches the review");
    }

    private static NativeModActivationTarget Target(ModManifestEntry content, System.Action<bool> setEnabled, bool loaded = false)
    {
        return new NativeModActivationTarget(new NativeModRecord { Id = content.Id, Version = content.Version,
            Source = content.Source, WorkshopId = content.WorkshopId, Policy = content.Policy,
            Installed = true, ConfiguredEnabled = content.Enabled, Loaded = loaded }, setEnabled);
    }

    private static void Catalog(System.Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "oni-native-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "code.dll"), "first");
            File.WriteAllText(Path.Combine(root, "mesh.custom"), "declared-resource");
            var record = new NativeModRecord
            {
                Id = "测试 模组", Version = "1", ContentRoot = root, Source = ModDistributionSource.Local,
                WorkshopId = 0, Policy = ModSyncPolicy.Required, ConfiguredEnabled = true, Loaded = true, Installed = true,
                ContentExtensions = new[] { ".custom" }
            };
            long epoch = 1; bool idle = true;
            var catalog = new NativeModCatalog(() => new[] { record }, () => epoch, () => idle);
            check(!catalog.CaptureInstalled().IsComplete, "catalog cannot invent an initial loaded snapshot");
            var initial = catalog.CaptureLoadedSnapshot();
            check(initial.IsComplete && initial.ActiveManifest.Entries.Single().Id == record.Id, "native Unicode stable identity is preserved");
            var withoutDeclaration = new NativeModRecord
            {
                Id = record.Id, Version = record.Version, ContentRoot = root, Source = record.Source,
                WorkshopId = record.WorkshopId, Policy = record.Policy, ConfiguredEnabled = true, Loaded = true, Installed = true
            };
            var defaultCatalog = new NativeModCatalog(() => new[] { withoutDeclaration }, () => epoch, () => idle);
            check(defaultCatalog.CaptureLoadedSnapshot().InstalledManifest.Fingerprint != initial.InstalledManifest.Fingerprint,
                "native catalog passes trusted custom content extensions into the digest");
            check(catalog.CaptureInstalled().InstalledManifest.Fingerprint == initial.InstalledManifest.Fingerprint, "unchanged package retains loaded evidence");
            File.WriteAllText(Path.Combine(root, "code.dll"), "other");
            var changed = catalog.CaptureInstalled();
            check(!changed.IsComplete && !changed.InstalledManifest.Entries.Single().Enabled && changed.ActiveManifest.Entries.Count == 0,
                "disk update cannot claim an assembly was hot loaded");
            check(changed.CanReviewInstalled, "verified updated disk content can be reviewed without satisfying loaded admission");
            record.ConfiguredEnabled = false;
            var disabledAfterUpdate = catalog.CaptureInstalled(Manifest());
            check(!disabledAfterUpdate.IsComplete && disabledAfterUpdate.CanReviewInstalled &&
                disabledAfterUpdate.ActiveManifest.Entries.Count == 0 && disabledAfterUpdate.ActivationManifest.Entries.Single().Enabled,
                "disabling an updated package cannot hide its old loaded code or satisfy connection admission");
            record.ConfiguredEnabled = true;
            var updatedRequired = Manifest(new ModManifestEntry(record.Id, record.Version, record.Policy, record.Source,
                record.WorkshopId, changed.InstalledManifest.Entries.Single().ContentSha256));
            var waitingForReload = catalog.CaptureInstalled(updatedRequired);
            var reloadPlan = ModSyncPlanner.Compare(updatedRequired, waitingForReload.ActivationManifest);
            check(waitingForReload.CanReviewInstalled && !waitingForReload.IsComplete && !reloadPlan.CanJoin &&
                NativeModActivationRequest.TryCreate(reloadPlan, reloadPlan.Fingerprint, updatedRequired,
                    waitingForReload.ActivationManifest, out var reloadRequest, out _) &&
                NativeModActivationOperations.TryApplyReviewed(new[] { new NativeModActivationTarget(record,
                    _ => throw new Exception("restart-only review must not rewrite settings")) }, reloadRequest,
                    () => throw new Exception("restart-only review must not save settings"), out _),
                "a real disk update can request restart without falsely claiming its assembly is loaded");
            var updatedExtra = catalog.CaptureInstalled(Manifest());
            var extraPlan = ModSyncPlanner.Compare(Manifest(), updatedExtra.ActivationManifest);
            check(!updatedExtra.IsComplete && updatedExtra.ActiveManifest.Entries.Count == 0 &&
                !extraPlan.CanJoin && extraPlan.Changes.Single().Kind == ModSyncChangeKind.Unexpected,
                "an updated loaded extra still requires reviewed disabling rather than disappearing from the plan");
            check(changed.Issues.All(i => !i.Code.Contains(root)), "catalog error codes contain no private path");
            idle = false;
            var busy = catalog.CaptureInstalled();
            check(busy.Issues.Single().Code == "native_mod_loader_busy" && !busy.CanReviewInstalled, "catalog refuses to review a busy loader");
            idle = true;
            var ambiguous = new NativeModCatalog(() => new[] { record, record }, () => epoch, () => idle).CaptureLoadedSnapshot();
            check(!ambiguous.IsComplete && ambiguous.InstalledManifest.Entries.Count == 0, "duplicate stable IDs fail closed");
            var devCopy = new NativeModRecord
            {
                Id = record.Id, Version = "dev", ContentRoot = root, Source = ModDistributionSource.Local,
                Policy = ModSyncPolicy.Required, Installed = true
            };
            var normalCopies = new NativeModCatalog(() => new[] { record, devCopy }, () => epoch, () => idle).CaptureLoadedSnapshot();
            check(normalCopies.IsComplete && normalCopies.ActiveManifest.Entries.Single().Version == "1" &&
                normalCopies.Issues.Single().Code == "inactive_native_mod_copies_ignored", "unique active Local wins over disabled Dev copy");
            record.ConfiguredEnabled = false;
            check(!new NativeModCatalog(() => new[] { record }, () => epoch, () => idle).CaptureLoadedSnapshot().IsComplete,
                "disabled configuration cannot hide code already loaded in memory");
            record.ConfiguredEnabled = false; record.Loaded = false;
            var disabled = new NativeModCatalog(() => new[] { record }, () => epoch, () => idle).CaptureLoadedSnapshot();
            check(disabled.IsComplete && !disabled.InstalledManifest.Entries.Single().Enabled, "installed disabled package remains available for plan comparison");
        }
        finally { Directory.Delete(root, true); }
    }

    private static void InactiveCatalogContent(System.Action<bool, string> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "oni-inactive-catalog-" + Guid.NewGuid().ToString("N"));
        string activeRoot = Directory.CreateDirectory(Path.Combine(root, "active")).FullName;
        string inactiveRoot = Directory.CreateDirectory(Path.Combine(root, "inactive")).FullName;
        try
        {
            File.WriteAllText(Path.Combine(activeRoot, "code.dll"), "active-code");
            File.WriteAllText(Path.Combine(inactiveRoot, "code.dll"), "inactive-code");
            string unclassified = Path.Combine(inactiveRoot, "extra.json");
            File.WriteAllText(unclassified, "{}");
            var active = new NativeModRecord
            {
                Id = "active", Version = "1", ContentRoot = activeRoot, Source = ModDistributionSource.Local,
                Policy = ModSyncPolicy.Required, ConfiguredEnabled = true, Loaded = true, Installed = true
            };
            var inactive = new NativeModRecord
            {
                Id = "inactive", Version = "1", ContentRoot = inactiveRoot, Source = ModDistributionSource.Local,
                Policy = ModSyncPolicy.Required, Installed = true
            };
            Func<IEnumerable<NativeModRecord>> source = () => new[] { active, inactive };
            var catalog = new NativeModCatalog(source, () => 1, () => true);
            int owner = Environment.CurrentManagedThreadId;
            long epoch = 1;
            var background = new NativeModCatalog(source, () => epoch, () => Environment.CurrentManagedThreadId == owner);
            NativeModCatalogSnapshot Finish(NativeModCatalog.PendingScan scan)
            {
                NativeModCatalogSnapshot result = null;
                if (!System.Threading.SpinWait.SpinUntil(() => (result = scan.Poll()) != null, 5000))
                    throw new TimeoutException("catalog file worker");
                return result;
            }
            var superseded = new NativeModCatalog.PendingScan(background);
            epoch++;
            check(!Finish(superseded).IsComplete, "catalog changes invalidate an in-flight scan");
            var first = Finish(new NativeModCatalog.PendingScan(background));
            check(first.IsComplete && first.InstalledManifest.Fingerprint == catalog.CaptureLoadedSnapshot().InstalledManifest.Fingerprint,
                "background file scan agrees with synchronous evidence without calling Unity on a worker");
            File.WriteAllText(Path.Combine(activeRoot, "code.dll"), "different-code");
            check(!Finish(new NativeModCatalog.PendingScan(background)).IsComplete, "replaced DLL still needs a restart");
            File.WriteAllText(Path.Combine(activeRoot, "code.dll"), "active-code");
            var initial = catalog.CaptureInstalled();
            check(initial.IsComplete && initial.CanReviewInstalled,
                "an unclassified installed but disabled and unloaded package does not block the loaded snapshot");
            check(initial.ActiveManifest.Entries.Single().Id == active.Id &&
                initial.InstalledManifest.Entries.Count == 1,
                "an unverified inactive package is omitted rather than assigned an invented content identity");
            check(initial.Issues.Single().Id == inactive.Id &&
                initial.Issues.Single().Code == "content_data_unclassified" && !initial.Issues.Single().Blocking,
                "inactive package content failure remains visible as a nonblocking diagnostic");
            check(catalog.CaptureInstalled().IsComplete,
                "connection revalidation also ignores unrequested inactive content failures");

            inactive.ConfiguredEnabled = true;
            var configured = new NativeModCatalog(source, () => 1, () => true).CaptureLoadedSnapshot();
            check(!configured.IsComplete && !configured.CanReviewInstalled && configured.Issues.Single().Blocking,
                "configured enabled content is still required even before its code has loaded");
            inactive.ConfiguredEnabled = false; inactive.Loaded = true;
            var stillLoaded = new NativeModCatalog(source, () => 1, () => true).CaptureLoadedSnapshot();
            check(!stillLoaded.IsComplete && !stillLoaded.CanReviewInstalled && stillLoaded.Issues.Single().Blocking,
                "disabling settings cannot hide unverified code that is still loaded");
            inactive.Loaded = false;
            var desired = Manifest(initial.ActiveManifest.Entries.Single(),
                new ModManifestEntry(inactive.Id, "1", ModSyncPolicy.Required, ModDistributionSource.Local,
                    0, new string('a', 64), true));
            var requested = catalog.CaptureInstalled(desired);
            check(!requested.IsComplete && !requested.CanReviewInstalled && requested.Issues.Single().Blocking,
                "a disabled package requested by the room must have verified content before review or activation");

            File.Delete(unclassified);
            inactive.Version = "\n";
            var malformed = new NativeModCatalog(source, () => 1, () => true).CaptureLoadedSnapshot();
            check(malformed.IsComplete && malformed.InstalledManifest.Entries.Count == 1 &&
                malformed.Issues.Single().Code == "invalid_native_mod_metadata" && !malformed.Issues.Single().Blocking,
                "invalid metadata in unrelated inactive inventory cannot invalidate loaded identities");
            inactive.ConfiguredEnabled = true;
            var enabledMalformed = new NativeModCatalog(source, () => 1, () => true).CaptureLoadedSnapshot();
            check(!enabledMalformed.IsComplete && enabledMalformed.Issues.Single().Blocking,
                "invalid metadata remains blocking for enabled content");

            inactive.ConfiguredEnabled = false; inactive.Version = "1";
            int idleChecks = 0;
            var loaderChanged = new NativeModCatalog(() => new[] { inactive }, () => 1,
                () => ++idleChecks != 2).CaptureLoadedSnapshot();
            check(!loaderChanged.IsComplete && loaderChanged.Issues.Single().Blocking &&
                loaderChanged.Issues.Single().Code == "content_source_changed",
                "a transient loader change remains blocking even while inspecting inactive inventory");
        }
        finally { Directory.Delete(root, true); }
    }

    private static ModManifestEntry Entry(string id, string version, char digest, bool enabled, ulong workshop = 7)
    { return new ModManifestEntry(id, version, ModSyncPolicy.Required, ModDistributionSource.SteamWorkshop, workshop, new string(digest, 64), enabled); }
    private static ModManifest Manifest(params ModManifestEntry[] entries) { return new ModManifest(entries); }

    private static void Diagnostics(System.Action<bool, string> check)
    {
        var busy = new NativeModCatalogSnapshot(Manifest(), new[] { new NativeModCatalogIssue("", "native_mod_loader_busy") });
        check(NativeModCatalogDiagnostics.ShouldRetryInitial(busy, 0) && !NativeModCatalogDiagnostics.ShouldRetryInitial(busy, 30),
            "initial catalog loading has a bounded retry window");
        var rejected = new NativeModCatalogSnapshot(Manifest(), new[] { new NativeModCatalogIssue("private/path", "content_data_unclassified") });
        string summary = NativeModCatalogDiagnostics.Summary(rejected);
        check(!NativeModCatalogDiagnostics.ShouldRetryInitial(rejected, 0) && !summary.Contains("private/path") && summary.Contains("尚未声明"),
            "unclassified content stops retrying and exposes a safe actionable cause");
        var copies = new NativeModCatalogSnapshot(Manifest(), new[] { new NativeModCatalogIssue("public-mod-id", "native_mod_identity_ambiguous") });
        check(NativeModCatalogDiagnostics.Summary(copies).Contains("重复启用") && NativeModCatalogDiagnostics.Summary(copies).Contains("public-mod-id"),
            "active-source collision identifies the safe mod identity");
    }

    private static void RuntimePolicy(System.Action<bool, string> check)
    {
        var fake = new FakeSteam();
        SteamModContentSync sync = new SteamModContentSync(fake, () => Manifest(), () => Manifest());
        ModSyncRuntimePolicy.DisposeContentSync(ref sync);
        check(sync == null && fake.Disposed, "runtime cleanup releases an obsolete Steam content controller");
        check(ModSyncRuntimePolicy.ErrorKey("steam_item_identity_mismatch") == "mod_sync.error_item" &&
            ModSyncRuntimePolicy.ErrorKey("steam_request_timeout") == "mod_sync.error_timeout" &&
            ModSyncRuntimePolicy.ErrorKey("native_mod_settings_write_failed") == "mod_sync.activation_failed" &&
            ModSyncRuntimePolicy.ErrorKey("native_mod_rollback_failed") == "mod_sync.activation_failed" &&
            ModSyncRuntimePolicy.ErrorKey("native_mod_loader_busy") == "mod_sync.activation_wait" &&
            ModSyncRuntimePolicy.ErrorKey("unrecognized_private_error") == "mod_sync.error_generic",
            "mod sync UI maps known failures to safe localized causes and hides unknown details");
        check(ModSyncRuntimePolicy.NeedsNativeRefresh(new[] {
                new ModContentSyncStatus("a", 1, ModContentSyncStage.Downloading, "", 0, 1),
                new ModContentSyncStatus("b", 2, ModContentSyncStage.AwaitingActivation, "", 1, 1) }),
            "native refresh is requested while downloaded content awaits loaded evidence");
        check(!ModSyncRuntimePolicy.NeedsNativeRefresh(new[] {
                new ModContentSyncStatus("a", 1, ModContentSyncStage.Verified, "", 1, 1) }),
            "native refresh is not repeated after every mod is verified");
        check(ModSyncRuntimePolicy.NeedsNativeRefresh(new[] {
                new ModContentSyncStatus("a", 1, ModContentSyncStage.Failed, "mod_sync_plan_changed", 0, 1) }) &&
            !ModSyncRuntimePolicy.NeedsNativeRefresh(new[] {
                new ModContentSyncStatus("a", 1, ModContentSyncStage.Failed, "steam_state_failed", 0, 1) }),
            "native plan drift is recaptured while a Steam failure stays an explicit failure");

        var required = Manifest(Entry("test", "1", 'a', true));
        var missing = ModSyncPlanner.Compare(required, Manifest());
        var disabled = ModSyncPlanner.Compare(required, Manifest(Entry("test", "1", 'a', false)));
        check(ModSyncRuntimePolicy.PrimaryAction(missing, true, true) == ModSyncReviewAction.Download &&
            ModSyncRuntimePolicy.PrimaryAction(missing, false, true) == ModSyncReviewAction.Manage,
            "missing Workshop content downloads only when the native Steam callback is available");
        check(ModSyncRuntimePolicy.PrimaryAction(disabled, false, true) == ModSyncReviewAction.ApplyAndRestart &&
            ModSyncRuntimePolicy.PrimaryAction(disabled, true, false) == ModSyncReviewAction.Manage,
            "installed matching content exposes apply-and-restart without requiring a download or Steam connection");
        var wrong = ModSyncPlanner.Compare(required, Manifest(Entry("test", "1", 'b', false)));
        check(ModSyncRuntimePolicy.PrimaryAction(wrong, true, true) == ModSyncReviewAction.Download &&
            ModSyncRuntimePolicy.PrimaryAction(wrong, false, true) == ModSyncReviewAction.Manage,
            "a disabled package with the wrong hash cannot expose activation");
        var local = new ModManifestEntry("local", "1", ModSyncPolicy.Required, ModDistributionSource.Local, 0, new string('a', 64));
        check(ModSyncRuntimePolicy.PrimaryAction(ModSyncPlanner.Compare(Manifest(local), Manifest()), true, true) == ModSyncReviewAction.Manage &&
            ModSyncRuntimePolicy.PrimaryAction(ModSyncPlanner.Compare(Manifest(), required), false, true) == ModSyncReviewAction.ApplyAndRestart &&
            ModSyncRuntimePolicy.PrimaryAction(ModSyncPlanner.Compare(required, required), true, true) == ModSyncReviewAction.Manage,
            "manual local content, reviewed removal and aligned manifests choose distinct safe actions");
    }

    private static void NativeReviewFailure(System.Action<bool, string> check)
    {
        bool readable = true;
        using (var sync = new SteamModContentSync(new FakeSteam(), () => readable ? Manifest() : null, () => Manifest()))
        {
            var plan = ModSyncPlanner.Compare(Manifest(), Manifest());
            sync.Begin(plan, plan.Fingerprint, 0);
            check(sync.RefreshNativeCatalog() && sync.LatestNativePlan != null, "a successful native read publishes its reviewed plan");
            readable = false;
            check(!sync.RefreshNativeCatalog() && !sync.CanJoin && sync.LatestNativePlan == null,
                "a failed native catalog read revokes both admission and the last review plan");
        }
    }

    private sealed class FakeSteam : ISteamModContentApi
    {
        internal string Fault = "";
        internal bool HoldInspection, Disposed;
        internal int Inspections, Subscriptions, Downloads;
        internal System.Action<SteamModDetails> PendingInspection;
        internal SteamModDownloadState State = new SteamModDownloadState { Subscribed = false, DownloadedBytes = 0, TotalBytes = 0 };
        public event System.Action<SteamModOperation> DownloadCompleted;
        public bool Inspect(ulong itemId, System.Action<SteamModDetails> completed)
        {
            Inspections++;
            if (Fault == "sdk_throw") throw new InvalidOperationException("private/path");
            if (HoldInspection) { PendingInspection = completed; return true; }
            completed(new SteamModDetails
            {
                ItemId = Fault == "wrong_item" ? 99 : itemId,
                ConsumerAppId = Fault == "wrong_app" ? 123 : SteamModContentSync.OniAppId,
                Success = Fault != "details_failed", Banned = Fault == "banned"
            });
            return true;
        }
        public bool Subscribe(ulong itemId, System.Action<SteamModOperation> completed)
        { Subscriptions++; completed(new SteamModOperation { ItemId = itemId, Success = Fault != "subscribe_failed" }); return true; }
        public bool Download(ulong itemId) { Downloads++; return Fault != "download_rejected"; }
        public bool TryGetState(ulong itemId, out SteamModDownloadState state) { state = State; return Fault != "state_failed"; }
        internal void Emit(ulong itemId, uint app, bool success)
        { DownloadCompleted?.Invoke(new SteamModOperation { ItemId = itemId, AppId = app, Success = success }); }
        public void CancelPendingRequests() { }
        public void Dispose() { Disposed = true; }
    }
}
