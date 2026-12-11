use anyhow::Result;
use std::fs;
use std::path::Path;

use crate::config::Config;
use crate::mod_metadata::{self, yaml_value};

fn scan_mods_dir(dir: &Path) -> Vec<(String, Option<String>)> {
    let mut result = vec![];
    if !dir.exists() {
        return result;
    }
    let Ok(entries) = fs::read_dir(dir) else {
        return result;
    };

    for entry in entries.flatten() {
        let path = entry.path();
        if !path.is_dir() {
            continue;
        }
        let name = path
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("?")
            .to_string();
        let info = fs::read_to_string(path.join("mod.yaml")).ok();
        result.push((name, info));
    }

    result.sort_by(|a, b| a.0.cmp(&b.0));
    result
}

pub fn run(cfg: &Config) -> Result<()> {
    let mods_dir = cfg.game_mods_dir()?;
    let dev_dir = mods_dir.join("Dev");
    let legacy_dev_dir = mods_dir.join("dev");
    let local_dir = mods_dir.join("Local");
    let steam_dir = mods_dir.join("Steam");

    println!("📁 游戏 Mod 目录：{}\n", mods_dir.display());

    // Dev mods
    let dev_mods = scan_mods_dir(&dev_dir);
    if !dev_mods.is_empty() {
        println!("🔧 [Dev] 开发测试 Mod ({} 个)：", dev_mods.len());
        for (name, info) in &dev_mods {
            print_mod_info(name, info.as_deref());
        }
        println!();
    }

    let legacy_dev_mods = scan_mods_dir(&legacy_dev_dir);
    if !legacy_dev_mods.is_empty() {
        println!(
            "⚠️  [dev] 旧版小写目录（ONI 在 Linux 上不会扫描，{} 个）：",
            legacy_dev_mods.len()
        );
        for (name, info) in &legacy_dev_mods {
            print_mod_info(name, info.as_deref());
        }
        println!();
    }

    // Local mods
    let local_mods = scan_mods_dir(&local_dir);
    if !local_mods.is_empty() {
        println!("📦 [Local] 本地安装 Mod ({} 个)：", local_mods.len());
        for (name, info) in &local_mods {
            print_mod_info(name, info.as_deref());
        }
        println!();
    }

    // Steam workshop mods
    let steam_mods = scan_mods_dir(&steam_dir);
    if !steam_mods.is_empty() {
        println!("🌐 [Steam] 创意工坊 Mod ({} 个)：", steam_mods.len());
        for (name, _info) in &steam_mods {
            println!("   • {} (Steam Workshop)", name);
        }
        println!();
    }

    if dev_mods.is_empty()
        && legacy_dev_mods.is_empty()
        && local_mods.is_empty()
        && steam_mods.is_empty()
    {
        println!("ℹ️  没有检测到任何已安装的 Mod");
    }

    Ok(())
}

fn print_mod_info(name: &str, info: Option<&str>) {
    match info {
        Some(yaml) => {
            let title = yaml_value(yaml, "title").unwrap_or_else(|| name.to_owned());
            let static_id = mod_metadata::static_id(yaml)
                .map(|id| format!(" [{id}]"))
                .unwrap_or_default();
            let desc = yaml_value(yaml, "description").unwrap_or_default();
            if desc.is_empty() {
                println!("   • {}{}", title, static_id);
            } else {
                println!("   • {}{} — {}", title, static_id, desc);
            }
        }
        None => {
            println!("   • {} (无 mod.yaml)", name);
        }
    }
}
