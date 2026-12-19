mod api;
mod tray;

use std::time::Duration;

use tauri::{AppHandle, Manager, WindowEvent};
use tauri_plugin_autostart::ManagerExt;

const STATUS_INTERVAL: Duration = Duration::from_secs(10);
const MINIMIZED_FLAG: &str = "--minimized";

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    tauri::Builder::default()
        .plugin(
            tauri_plugin_autostart::Builder::new()
                // The name of the entry under HKCU\Software\Microsoft\Windows\CurrentVersion\Run; Task Manager shows the
                // name of the .exe instead. Fixed, so that renaming the product updates this entry instead of adding one.
                .app_name("PC Guardian")
                .args([MINIMIZED_FLAG])
                .build(),
        )
        .setup(|app| {
            if cfg!(debug_assertions) {
                app.handle().plugin(
                    tauri_plugin_log::Builder::default()
                        .level(log::LevelFilter::Info)
                        .timezone_strategy(tauri_plugin_log::TimezoneStrategy::UseLocal)
                        .build(),
                )?;
            }

            enable_autostart_on_first_run(app.handle());

            app.manage(api::client());
            tray::create(app.handle())?;
            tauri::async_runtime::spawn(watch_status(app.handle().clone()));

            if !launched_minimized(std::env::args()) {
                tray::show_main_window(app.handle());
            }

            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            api::get_status,
            api::get_incidents
        ])
        .on_window_event(|window, event| {
            if let WindowEvent::CloseRequested { api, .. } = event {
                api.prevent_close();
                let _ = window.hide();
            }
        })
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}

fn launched_minimized(args: impl Iterator<Item = String>) -> bool {
    args.skip(1).any(|arg| arg == MINIMIZED_FLAG)
}

fn enable_autostart_on_first_run(app: &AppHandle) {
    let Ok(data_dir) = app.path().app_local_data_dir() else {
        return;
    };
    let marker = data_dir.join("autostart-set");
    if marker.exists() {
        return;
    }

    if let Err(error) = app.autolaunch().enable() {
        log::warn!("Could not turn on start with Windows: {error}");
        return;
    }

    let _ = std::fs::create_dir_all(&data_dir);
    let _ = std::fs::write(&marker, "");
}

async fn watch_status(app: AppHandle) {
    let client = app.state::<reqwest::Client>().inner().clone();
    let mut shown: Option<api::Health> = None;

    loop {
        let health = api::check_health(&client).await;

        if shown.as_ref() != Some(&health) {
            log::info!("Monitoring status: {}", health.describe());
            tray::show_health(&app, &health);
            shown = Some(health);
        }

        tokio::time::sleep(STATUS_INTERVAL).await;
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn args(extra: &[&str]) -> impl Iterator<Item = String> {
        let mut all = vec!["pc-guardian.exe".to_string()];
        all.extend(extra.iter().map(|a| a.to_string()));
        all.into_iter()
    }

    #[test]
    fn launched_minimized_with_the_flag_is_true() {
        assert!(launched_minimized(args(&["--minimized"])));
    }

    #[test]
    fn launched_minimized_without_the_flag_is_false() {
        assert!(!launched_minimized(args(&[])));
    }
}
