#![cfg(unix)]

use std::fs;
use std::io::Write;
use std::os::unix::fs::PermissionsExt;
use std::path::PathBuf;
use std::process::{Command, Output};
use std::sync::atomic::{AtomicU64, Ordering};

static NEXT_PROJECT: AtomicU64 = AtomicU64::new(0);

struct Project(PathBuf);

impl Project {
    fn new() -> Self {
        let id = NEXT_PROJECT.fetch_add(1, Ordering::Relaxed);
        let root = std::env::temp_dir().join(format!("onim-build-cli-{}-{id}", std::process::id()));
        fs::create_dir(&root).unwrap();
        let managed = if cfg!(target_os = "macos") {
            "game/OxygenNotIncluded.app/Contents/Resources/Data/Managed"
        } else {
            "game/OxygenNotIncluded_Data/Managed"
        };
        let game = root.join(managed);
        fs::create_dir_all(&game).unwrap();
        fs::write(game.join("Assembly-CSharp.dll"), []).unwrap();
        fs::write(
            root.join("Directory.Build.props"),
            format!(
                "<Project><PropertyGroup><OniGamePath>{}</OniGamePath></PropertyGroup></Project>",
                root.join("game").display()
            ),
        )
        .unwrap();
        fs::write(
            root.join("onim.toml"),
            "default_mod = 'Alpha'\n[mods.Alpha]\npath = 'mods/Alpha'\n[mods.Beta]\npath = 'mods/Beta'\n",
        )
        .unwrap();
        for name in ["Alpha", "Beta"] {
            fs::create_dir_all(root.join("mods").join(name)).unwrap();
            fs::write(
                root.join("mods").join(name).join("mod.yaml"),
                format!("staticID: test.{name}\n"),
            )
            .unwrap();
        }
        let bin = root.join("bin");
        fs::create_dir(&bin).unwrap();
        let dotnet = bin.join("dotnet");
        fs::write(
            &dotnet,
            r#"#!/bin/sh
{
    printf 'project=%s\n' "$PWD"
    printf 'arg=%s\n' "$@"
    printf 'server=%s\n' "${MSBUILDUSESERVER-unset}"
    printf 'cli-server=%s\n' "${DOTNET_CLI_USE_MSBUILD_SERVER-unset}"
} >> "$ONIM_BUILD_CAPTURE"
standalone=false
for arg in "$@"; do
    if [ "$arg" = '--disable-build-servers' ]; then standalone=true; fi
done
if [ "$standalone" != true ] || [ "$MSBUILDUSESERVER" != 0 ] || [ "$DOTNET_CLI_USE_MSBUILD_SERVER" != false ]; then
    printf 'fixture: stale MSBuild server would be contacted\n' >&2
    exit 97
fi
if [ "$ONIM_PACKAGE_KIND" != missing ]; then
    /bin/mkdir -p ../../dist
    name=${PWD##*/}
    /bin/cp "$ONIM_FIXTURE_DIR/$name.zip" "../../dist/$name.zip"
fi
exit "${ONIM_DOTNET_EXIT-0}"
"#,
        )
        .unwrap();
        fs::set_permissions(dotnet, fs::Permissions::from_mode(0o755)).unwrap();
        Self(root)
    }

    fn run(&self, args: &[&str], exit_code: &str) -> Output {
        self.run_package(args, exit_code, "new-package", false)
    }

    fn run_package(
        &self,
        args: &[&str],
        exit_code: &str,
        package: &str,
        corrupt_archive: bool,
    ) -> Output {
        let fixtures = self.0.join("fixtures");
        fs::create_dir_all(&fixtures).unwrap();
        for name in ["Alpha", "Beta"] {
            let path = fixtures.join(format!("{name}.zip"));
            if corrupt_archive {
                fs::write(path, "corrupt ZIP").unwrap();
                continue;
            }
            let mut zip = zip::ZipWriter::new(fs::File::create(path).unwrap());
            let options = zip::write::SimpleFileOptions::default()
                .compression_method(zip::CompressionMethod::Stored)
                .unix_permissions(0o644);
            if package != "no-dll" {
                zip.start_file(format!("{name}.dll"), options).unwrap();
                zip.write_all(package.as_bytes()).unwrap();
            }
            if package != "no-metadata" {
                zip.start_file("mod_info.yaml", options).unwrap();
                zip.write_all(b"minimumSupportedBuild: 744825\n").unwrap();
                zip.start_file("mod.yaml", options).unwrap();
                zip.write_all(format!("staticID: test.{name}\n").as_bytes())
                    .unwrap();
            }
            zip.finish().unwrap();
        }
        Command::new(env!("CARGO_BIN_EXE_onim"))
            .args(args)
            .current_dir(&self.0)
            .env_remove("ONI_CLI_REPO_ROOT")
            .env("PATH", self.0.join("bin"))
            .env("ONIM_BUILD_CAPTURE", self.0.join("calls.txt"))
            .env("ONIM_DOTNET_EXIT", exit_code)
            .env("ONIM_PACKAGE_KIND", package)
            .env("ONIM_FIXTURE_DIR", fixtures)
            .env("HOME", self.0.join("home"))
            .env("MSBUILDUSESERVER", "1")
            .env("DOTNET_CLI_USE_MSBUILD_SERVER", "true")
            .env("XDG_CONFIG_HOME", self.0.join("user-config"))
            .output()
            .unwrap()
    }

    fn mods(&self) -> PathBuf {
        let relative = if cfg!(target_os = "macos") {
            "home/Library/Application Support/unity.Klei.Oxygen Not Included/mods"
        } else {
            "home/.config/unity3d/Klei/Oxygen Not Included/mods"
        };
        self.0.join(relative)
    }

    fn installed(&self, scope: &str) -> PathBuf {
        let path = self.mods().join(scope).join("Alpha");
        fs::create_dir_all(&path).unwrap();
        fs::write(path.join("Alpha.dll"), "old-package").unwrap();
        path
    }

    fn stale_package(&self) -> PathBuf {
        fs::create_dir_all(self.0.join("dist")).unwrap();
        let zip = self.0.join("dist/Alpha.zip");
        fs::write(&zip, "stale-package").unwrap();
        zip
    }

    fn calls(&self) -> Vec<String> {
        fs::read_to_string(self.0.join("calls.txt"))
            .unwrap()
            .split("project=")
            .skip(1)
            .map(str::to_owned)
            .collect()
    }
}

impl Drop for Project {
    fn drop(&mut self) {
        let _ = fs::remove_dir_all(&self.0);
    }
}

#[test]
fn debug_build_ignores_an_inherited_msbuild_server() {
    let project = Project::new();
    let output = project.run(&["build"], "0");
    assert!(output.status.success(), "{output:?}");
    let calls = project.calls();
    assert_eq!(calls.len(), 1);
    assert!(calls[0].starts_with(&project.0.join("mods/Alpha").display().to_string()));
    assert!(calls[0].contains("arg=build\n"));
    assert!(!calls[0].contains("arg=Release\n"));
}

#[test]
fn explicit_config_builds_the_selected_project_from_another_working_directory() {
    let caller = Project::new();
    let selected = Project::new();
    let relative = PathBuf::from("..")
        .join(selected.0.file_name().unwrap())
        .join("onim.toml");

    for config in [relative, selected.0.join("onim.toml")] {
        let output = caller.run(&["--config", config.to_str().unwrap(), "build"], "0");
        assert!(output.status.success(), "{output:?}");
        assert!(selected.0.join("dist/Alpha.zip").is_file());
        assert!(!caller.0.join("dist").exists());
    }
    let calls = caller.calls();
    assert_eq!(calls.len(), 2);
    for call in calls {
        assert!(call.starts_with(&selected.0.join("mods/Alpha").display().to_string()));
    }
}

#[test]
fn release_build_all_isolates_each_project_from_build_servers() {
    let project = Project::new();
    let output = project.run(&["build", "--release", "--all"], "0");
    assert!(output.status.success(), "{output:?}");
    let calls = project.calls();
    assert_eq!(calls.len(), 2);
    for (call, name) in calls.iter().zip(["Alpha", "Beta"]) {
        assert!(call.starts_with(&project.0.join("mods").join(name).display().to_string()));
        assert!(call.contains("arg=-c\narg=Release\n"));
    }
}

#[test]
fn dev_all_stops_on_a_real_build_failure_without_installing() {
    let project = Project::new();
    let output = project.run(&["dev", "--all"], "23");
    assert!(!output.status.success());
    let stderr = String::from_utf8_lossy(&output.stderr);
    assert!(stderr.contains("dotnet build 失败"), "{stderr}");
    assert!(!stderr.contains("stale MSBuild server"), "{stderr}");
    assert_eq!(project.calls().len(), 1);
    assert!(!project.0.join("user-config").exists());
}

#[test]
fn install_refuses_a_dev_shadow_before_building_or_overwriting_local() {
    let project = Project::new();
    let shadow = project.mods().join("Dev/Alpha");
    fs::create_dir_all(&shadow).unwrap();
    fs::write(shadow.join("OniOnline.dll"), "old-dev-copy").unwrap();

    let output = project.run(&["install"], "0");
    assert!(!output.status.success(), "{output:?}");
    let stderr = String::from_utf8_lossy(&output.stderr);
    assert!(
        stderr.contains("无法验证同名旧 Mod 的 staticID"),
        "{stderr}"
    );
    assert!(!project.0.join("calls.txt").exists());
    assert!(!project.mods().join("Local/Alpha").exists());
    assert_eq!(
        fs::read_to_string(shadow.join("OniOnline.dll")).unwrap(),
        "old-dev-copy"
    );
}

#[test]
fn install_removes_only_a_verified_dev_duplicate_and_keeps_a_recovery_copy() {
    let project = Project::new();
    let old_dev = project.mods().join("Dev/Alpha");
    fs::create_dir_all(&old_dev).unwrap();
    fs::write(old_dev.join("Alpha.dll"), "old-dev-copy").unwrap();
    fs::write(old_dev.join("mod.yaml"), "staticID: test.Alpha\n").unwrap();
    let old_local = project.mods().join("Local/AlphaHarness");
    fs::create_dir_all(&old_local).unwrap();
    fs::write(old_local.join("Alpha.dll"), "old-local-copy").unwrap();
    fs::write(old_local.join("mod.yaml"), "staticID: test.Alpha\n").unwrap();
    let manifest = project.mods().join("mods.json");
    fs::create_dir_all(manifest.parent().unwrap()).unwrap();
    fs::write(&manifest, r#"{
  "mod_load_in_progress": false,
  "mods": [
    {"enabled": false, "status": 1, "staticID": "test.Alpha", "label": {"distribution_platform": 4, "id": "Alpha", "title": "Alpha", "version": 0}},
    {"enabled": false, "status": 1, "staticID": "test.Alpha", "label": {"distribution_platform": 0, "id": "AlphaHarness", "title": "Alpha", "version": 0}},
    {"enabled": true, "status": 1, "staticID": "test.Other", "label": {"distribution_platform": 0, "id": "Other", "title": "Other", "version": 0}}
  ]
}
"#).unwrap();

    let output = project.run(&["install"], "0");
    assert!(output.status.success(), "{output:?}");
    assert!(!old_dev.exists(), "old Dev path remains active");
    assert_eq!(
        fs::read_to_string(project.mods().join("Local/Alpha/Alpha.dll")).unwrap(),
        "new-package"
    );
    assert!(!old_local.exists(), "old Local path remains active");
    let recovery_root = project.mods().join(".onim-recovery");
    let recovery = fs::read_dir(&recovery_root)
        .unwrap()
        .next()
        .unwrap()
        .unwrap()
        .path();
    assert_eq!(
        fs::read_to_string(recovery.join("0-Alpha/Alpha.dll")).unwrap(),
        "old-dev-copy"
    );
    assert_eq!(
        fs::read_to_string(recovery.join("1-AlphaHarness/Alpha.dll")).unwrap(),
        "old-local-copy"
    );
    let data: serde_json::Value = serde_json::from_slice(&fs::read(&manifest).unwrap()).unwrap();
    assert_eq!(data["mods"].as_array().unwrap().len(), 1);
    assert_eq!(data["mods"][0]["staticID"], "test.Other");
    assert!(fs::read_dir(project.mods()).unwrap().any(|entry| {
        entry
            .unwrap()
            .file_name()
            .to_string_lossy()
            .starts_with("mods.json.onim-backup-")
    }));
}

#[test]
fn successful_build_without_a_new_package_cannot_install_a_stale_archive() {
    for (command, scope) in [("install", "Local"), ("dev", "Dev")] {
        let project = Project::new();
        let installed = project.installed(scope);
        let zip = project.stale_package();
        let output = project.run_package(&[command], "0", "missing", false);
        assert!(!output.status.success(), "{command}: {output:?}");
        assert_eq!(
            fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
            "old-package"
        );
        assert_eq!(fs::read_to_string(zip).unwrap(), "stale-package");
    }
}

#[test]
fn failed_build_restores_the_previous_package_instead_of_leaving_partial_output() {
    let project = Project::new();
    let zip = project.stale_package();
    let output = project.run_package(&["build"], "23", "partial-package", false);
    assert!(!output.status.success(), "{output:?}");
    assert_eq!(fs::read_to_string(zip).unwrap(), "stale-package");
    assert!(!project.0.join("dist/.Alpha.onim-build").exists());
}

#[test]
fn extraction_failure_preserves_local_dev_and_legacy_payloads() {
    for (command, scope) in [("install", "Local"), ("dev", "Dev")] {
        let project = Project::new();
        let installed = project.installed(scope);
        let legacy = (command == "dev").then(|| project.installed("dev"));
        let output = project.run_package(&[command], "0", "new-package", true);
        assert!(!output.status.success(), "{command}: {output:?}");
        assert_eq!(
            fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
            "old-package"
        );
        if let Some(legacy) = legacy {
            assert_eq!(
                fs::read_to_string(legacy.join("Alpha.dll")).unwrap(),
                "old-package"
            );
        }
        assert!(
            !project
                .mods()
                .join(scope)
                .join(".Alpha.onim-install")
                .exists()
        );
    }
}

#[test]
fn incomplete_package_cannot_replace_a_working_installation() {
    for missing in ["no-metadata", "no-dll"] {
        let project = Project::new();
        let installed = project.installed("Local");
        let output = project.run_package(&["install"], "0", missing, false);
        assert!(!output.status.success(), "{missing}: {output:?}");
        assert_eq!(
            fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
            "old-package"
        );
    }
}

#[test]
fn failed_dev_enablement_rolls_back_payload_and_preserves_configuration() {
    let project = Project::new();
    let installed = project.installed("Dev");
    let legacy = project.installed("dev");
    let config = project.mods().join("mods.json");
    fs::write(&config, "invalid-config-retained").unwrap();
    let output = project.run(&["dev"], "0");
    assert!(!output.status.success(), "{output:?}");
    assert_eq!(
        fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
        "old-package"
    );
    assert_eq!(
        fs::read_to_string(legacy.join("Alpha.dll")).unwrap(),
        "old-package"
    );
    assert_eq!(
        fs::read_to_string(config).unwrap(),
        "invalid-config-retained"
    );
}

#[test]
fn successful_replacement_uses_the_new_package_and_removes_obsolete_files() {
    for (command, scope) in [("install", "Local"), ("dev", "Dev")] {
        let project = Project::new();
        let installed = project.installed(scope);
        fs::write(installed.join("obsolete.dll"), "obsolete").unwrap();
        let legacy = (command == "dev").then(|| project.installed("dev"));
        if let Some(legacy) = &legacy {
            fs::write(legacy.join("mod.yaml"), "staticID: test.Alpha\n").unwrap();
        }
        let output = project.run(&[command], "0");
        assert!(output.status.success(), "{command}: {output:?}");
        assert_eq!(
            fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
            "new-package"
        );
        assert!(!installed.join("obsolete.dll").exists());
        assert!(
            !project
                .mods()
                .join(scope)
                .join(".Alpha.onim-install")
                .exists()
        );
        if let Some(legacy) = legacy {
            assert!(!legacy.exists());
        }
    }
}

#[test]
fn an_interrupted_installation_is_retained_for_recovery() {
    let project = Project::new();
    let installed = project.installed("Local");
    let transaction = project.mods().join("Local/.Alpha.onim-install");
    fs::create_dir(&transaction).unwrap();
    fs::write(transaction.join("recovery.txt"), "keep-me").unwrap();
    let output = project.run(&["install"], "0");
    assert!(!output.status.success(), "{output:?}");
    assert_eq!(
        fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
        "old-package"
    );
    assert_eq!(
        fs::read_to_string(transaction.join("recovery.txt")).unwrap(),
        "keep-me"
    );
}

#[test]
fn an_existing_build_transaction_is_not_overwritten_or_removed() {
    let project = Project::new();
    let zip = project.stale_package();
    let transaction = project.0.join("dist/.Alpha.onim-build");
    fs::create_dir(&transaction).unwrap();
    fs::write(transaction.join("previous.zip"), "recovery-package").unwrap();
    let output = project.run(&["build"], "0");
    assert!(!output.status.success(), "{output:?}");
    assert!(!project.0.join("calls.txt").exists());
    assert_eq!(fs::read_to_string(zip).unwrap(), "stale-package");
    assert_eq!(
        fs::read_to_string(transaction.join("previous.zip")).unwrap(),
        "recovery-package"
    );
}

#[test]
fn failed_first_installation_leaves_no_partial_payload() {
    for (command, scope) in [("install", "Local"), ("dev", "Dev")] {
        let project = Project::new();
        let output = project.run_package(&[command], "0", "new-package", true);
        assert!(!output.status.success(), "{command}: {output:?}");
        assert!(!project.mods().join(scope).join("Alpha").exists());
        assert!(!project.mods().join("mods.json").exists());
    }
}

#[test]
fn a_legacy_directory_alias_cannot_delete_the_new_dev_installation() {
    let project = Project::new();
    let installed = project.installed("Dev");
    std::os::unix::fs::symlink(project.mods().join("Dev"), project.mods().join("dev")).unwrap();
    let output = project.run(&["dev"], "0");
    assert!(output.status.success(), "{output:?}");
    assert_eq!(
        fs::read_to_string(installed.join("Alpha.dll")).unwrap(),
        "new-package"
    );
}

#[test]
fn scoped_uninstall_keeps_one_matching_other_source() {
    for (scope, retained) in [("local", "Dev"), ("dev", "Local")] {
        let project = Project::new();
        for installed_scope in ["Local", "Dev"] {
            let installed = project.installed(installed_scope);
            fs::write(installed.join("mod.yaml"), "staticID: test.Alpha\n").unwrap();
        }
        let output = project.run(&["uninstall", "--scope", scope], "0");
        assert!(output.status.success(), "{output:?}");
        assert!(
            project.mods().join(retained).join("Alpha").is_dir(),
            "scope={scope}, retained={retained}, stdout={}, stderr={}",
            String::from_utf8_lossy(&output.stdout),
            String::from_utf8_lossy(&output.stderr)
        );
        let removed = if scope == "local" { "Local" } else { "Dev" };
        assert!(!project.mods().join(removed).join("Alpha").exists());
    }
}

#[test]
fn dev_and_local_refuse_to_activate_the_wrong_mod_before_manifest_or_duplicate_changes() {
    for (command, scope, other_scope) in [("dev", "Dev", "Local"), ("install", "Local", "Dev")] {
        let project = Project::new();
        fs::write(
            project.0.join("mods/Alpha/mod.yaml"),
            "staticID: test.Expected\n",
        )
        .unwrap();
        let installed = project.installed(scope);
        let other = project.installed(other_scope);
        for dir in [&installed, &other] {
            fs::write(dir.join("mod.yaml"), "staticID: test.Expected\n").unwrap();
        }
        let config = project.mods().join("mods.json");
        let original = r#"{"mods":[]}"#;
        fs::write(&config, original).unwrap();

        let output = project.run(&[command], "0");
        assert!(!output.status.success(), "{command}: {output:?}");
        let error = String::from_utf8_lossy(&output.stderr);
        assert!(
            error.contains("test.Expected") && error.contains("test.Alpha"),
            "{error}"
        );
        assert_eq!(fs::read_to_string(config).unwrap(), original);
        for dir in [installed, other] {
            assert_eq!(
                fs::read_to_string(dir.join("Alpha.dll")).unwrap(),
                "old-package"
            );
            assert_eq!(
                fs::read_to_string(dir.join("mod.yaml")).unwrap(),
                "staticID: test.Expected\n"
            );
        }
        assert!(!project.mods().join(".onim-recovery").exists());
    }
}

#[test]
fn dev_preserves_unverified_and_unrelated_legacy_directories() {
    for id in [None, Some("test.Unrelated")] {
        let project = Project::new();
        let legacy = project.installed("dev");
        if project.mods().join("Dev").exists() {
            // The two names alias a single directory on case-insensitive volumes.
            return;
        }
        if let Some(id) = id {
            fs::write(legacy.join("mod.yaml"), format!("staticID: {id}\n")).unwrap();
        }
        let output = project.run(&["dev"], "0");
        assert!(output.status.success(), "{output:?}");
        assert_eq!(
            fs::read_to_string(legacy.join("Alpha.dll")).unwrap(),
            "old-package"
        );
        assert_eq!(
            fs::read_to_string(project.mods().join("Dev/Alpha/Alpha.dll")).unwrap(),
            "new-package"
        );
    }
}

#[test]
fn dev_orders_jlib_before_onionline_while_preserving_unrelated_mod_order() {
    let project = Project::new();
    fs::create_dir_all(project.mods()).unwrap();
    let config = project.mods().join("mods.json");
    fs::write(
        &config,
        r#"{"mods":[
        {"staticID":"test.First"},
        {"staticID":"LIghtJUNction.OniOnline"},
        {"staticID":"test.Second"},
        {"staticID":"LIghtJUNction.Jlib"}
    ]}"#,
    )
    .unwrap();
    let output = project.run(&["dev"], "0");
    assert!(output.status.success(), "{output:?}");
    let data: serde_json::Value = serde_json::from_slice(&fs::read(config).unwrap()).unwrap();
    let ids: Vec<_> = data["mods"]
        .as_array()
        .unwrap()
        .iter()
        .map(|entry| entry["staticID"].as_str().unwrap())
        .collect();
    assert_eq!(
        ids,
        [
            "test.First",
            "LIghtJUNction.Jlib",
            "LIghtJUNction.OniOnline",
            "test.Second",
            "test.Alpha"
        ]
    );
}
