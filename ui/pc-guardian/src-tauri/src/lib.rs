mod api;
mod tray;

use std::time::Duration;

use tauri::{AppHandle, WindowEvent};

const STATUS_INTERVAL: Duration = Duration::from_secs(10);

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    tauri::Builder::default()
        .setup(|app| {
            if cfg!(debug_assertions) {
                app.handle().plugin(
                    tauri_plugin_log::Builder::default()
                        .level(log::LevelFilter::Info)
                        .build(),
                )?;
            }

            tray::create(app.handle())?;
            tauri::async_runtime::spawn(watch_status(app.handle().clone()));
            Ok(())
        })
        .on_window_event(|window, event| {
            if let WindowEvent::CloseRequested { api, .. } = event {
                api.prevent_close();
                let _ = window.hide();
            }
        })
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}

async fn watch_status(app: AppHandle) {
    let client = api::client();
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
