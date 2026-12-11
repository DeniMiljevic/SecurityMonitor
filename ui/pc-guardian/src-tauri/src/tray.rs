//! The tray icon: opens the window, quits the app and shows a green or red dot for the monitoring status.

use tauri::image::Image;
use tauri::menu::{Menu, MenuItem};
use tauri::tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent};
use tauri::{AppHandle, Manager};

use crate::api::Health;

const TRAY_ID: &str = "main";
const GREEN: [u8; 3] = [34, 197, 94];
const RED: [u8; 3] = [239, 68, 68];

pub fn create(app: &AppHandle) -> tauri::Result<()> {
    let open = MenuItem::with_id(app, "open", "Open PC Guardian", true, None::<&str>)?;
    let quit = MenuItem::with_id(app, "quit", "Quit", true, None::<&str>)?;
    let menu = Menu::with_items(app, &[&open, &quit])?;

    TrayIconBuilder::with_id(TRAY_ID)
        .icon(app_icon(app))
        .tooltip("PC Guardian")
        .menu(&menu)
        .show_menu_on_left_click(false)
        .on_menu_event(|app, event| match event.id.as_ref() {
            "open" => show_main_window(app),
            "quit" => app.exit(0),
            _ => {}
        })
        .on_tray_icon_event(|tray, event| {
            if let TrayIconEvent::Click {
                button: MouseButton::Left,
                button_state: MouseButtonState::Up,
                ..
            } = event
            {
                show_main_window(tray.app_handle());
            }
        })
        .build(app)?;

    Ok(())
}

pub fn show_health(app: &AppHandle, health: &Health) {
    let Some(tray) = app.tray_by_id(TRAY_ID) else {
        return;
    };

    let color = if health.is_running() { GREEN } else { RED };
    let _ = tray.set_icon(Some(with_dot(&app_icon(app), color)));
    let _ = tray.set_tooltip(Some(format!("PC Guardian: {}", health.describe())));
}

pub fn show_main_window(app: &AppHandle) {
    if let Some(window) = app.get_webview_window("main") {
        let _ = window.unminimize();
        let _ = window.show();
        let _ = window.set_focus();
    }
}

fn app_icon(app: &AppHandle) -> Image<'static> {
    app.default_window_icon()
        .cloned()
        .expect("the app has an icon")
        .to_owned()
}

fn with_dot(icon: &Image, color: [u8; 3]) -> Image<'static> {
    let (width, height) = (icon.width(), icon.height());
    let mut rgba = icon.rgba().to_vec();

    let radius = width.min(height) as f32 * 0.18;
    let ring = radius * 0.25;
    let center_x = width as f32 - radius - ring;
    let center_y = height as f32 - radius - ring;

    for y in 0..height {
        for x in 0..width {
            let distance =
                ((x as f32 + 0.5 - center_x).powi(2) + (y as f32 + 0.5 - center_y).powi(2)).sqrt();
            let pixel = ((y * width + x) * 4) as usize;

            if distance <= radius {
                rgba[pixel..pixel + 4].copy_from_slice(&[color[0], color[1], color[2], 255]);
            } else if distance <= radius + ring {
                rgba[pixel..pixel + 4].copy_from_slice(&[17, 24, 39, 255]);
            }
        }
    }

    Image::new_owned(rgba, width, height)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn pixel(image: &Image, x: u32, y: u32) -> [u8; 4] {
        let start = ((y * image.width() + x) * 4) as usize;
        image.rgba()[start..start + 4].try_into().unwrap()
    }

    #[test]
    fn with_dot_paints_the_bottom_right_corner() {
        let icon = Image::new_owned(vec![0; 64 * 64 * 4], 64, 64);

        let dotted = with_dot(&icon, GREEN);

        assert_eq!(pixel(&dotted, 51, 51), [34, 197, 94, 255]);
    }

    #[test]
    fn with_dot_leaves_the_rest_of_the_icon_alone() {
        let icon = Image::new_owned(vec![7; 64 * 64 * 4], 64, 64);

        let dotted = with_dot(&icon, RED);

        assert_eq!(pixel(&dotted, 5, 5), [7, 7, 7, 7]);
        assert_eq!(pixel(&dotted, 60, 5), [7, 7, 7, 7,]);
    }
}
