//! Talks to the local SecurityMonitor API. The token is read from its file for every request and
//! never leaves this module, so it never reaches the JavaScript in the window.

use std::path::{Path, PathBuf};
use std::time::Duration;

use serde::Deserialize;

const API_URL: &str = "http://127.0.0.1:5788";
const REQUEST_TIMEOUT: Duration = Duration::from_secs(3);

#[derive(Debug, Deserialize)]
pub struct ApiStatus {
    pub monitor: Option<serde_json::Value>,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Health {
    Running,
    MonitorUnreachable,
    ApiUnreachable(String),
}

impl Health {
    pub fn is_running(&self) -> bool {
        *self == Health::Running
    }

    pub fn describe(&self) -> String {
        match self {
            Health::Running => "monitoring is running".to_string(),
            Health::MonitorUnreachable => "the monitoring service cannot be reached".to_string(),
            Health::ApiUnreachable(reason) => format!("the API cannot be reached ({reason})"),
        }
    }
}

pub fn client() -> reqwest::Client {
    reqwest::Client::builder()
        .no_proxy()
        .timeout(REQUEST_TIMEOUT)
        .build()
        .expect("a client without TLS or a proxy can always be built")
}

pub async fn check_health(client: &reqwest::Client) -> Health {
    match get_status(client).await {
        Ok(status) => health_of(&status),
        Err(reason) => Health::ApiUnreachable(reason),
    }
}

pub fn health_of(status: &ApiStatus) -> Health {
    match status.monitor {
        Some(_) => Health::Running,
        None => Health::MonitorUnreachable,
    }
}

async fn get_status(client: &reqwest::Client) -> Result<ApiStatus, String> {
    let token = read_token(&token_file())?;

    let response = client
        .get(format!("{API_URL}/api/status"))
        .bearer_auth(token)
        .send()
        .await
        .map_err(|_| "no answer".to_string())?;

    if !response.status().is_success() {
        return Err(format!("status {}", response.status().as_u16()));
    }

    response
        .json::<ApiStatus>()
        .await
        .map_err(|_| "unexpected answer".to_string())
}

pub fn token_file() -> PathBuf {
    if let Some(path) = std::env::var_os("PC_GUARDIAN_TOKEN_FILE") {
        return PathBuf::from(path);
    }

    let program_data = std::env::var_os("ProgramData").unwrap_or_else(|| "C:\\ProgramData".into());
    Path::new(&program_data)
        .join("SecurityMonitor")
        .join("Api")
        .join("api-token")
}

pub fn read_token(path: &Path) -> Result<String, String> {
    let token =
        std::fs::read_to_string(path).map_err(|_| "the token cannot be read".to_string())?;
    let token = token.trim();

    if token.is_empty() {
        return Err("the token file is empty".to_string());
    }

    Ok(token.to_string())
}

#[cfg(test)]
mod tests {
    use super::*;

    fn temp_file(name: &str, content: &str) -> PathBuf {
        let path =
            std::env::temp_dir().join(format!("pc-guardian-test-{}-{name}", std::process::id()));
        std::fs::write(&path, content).unwrap();
        path
    }

    #[test]
    fn read_token_trims_the_line_end() {
        let path = temp_file("trims", "ABC123\r\n");

        assert_eq!(read_token(&path), Ok("ABC123".to_string()));
        std::fs::remove_file(path).unwrap();
    }

    #[test]
    fn read_token_with_an_empty_file_fails() {
        let path = temp_file("empty", "  \n");

        assert!(read_token(&path).is_err());
        std::fs::remove_file(path).unwrap();
    }

    #[test]
    fn read_token_without_a_file_fails() {
        let path = std::env::temp_dir().join("pc-guardian-test-does-not-exist");

        assert!(read_token(&path).is_err());
    }

    #[test]
    fn status_from_the_api_with_a_monitor_is_running() {
        let json = r#"{"service":"SecurityMonitorApi","version":"1.0.0.0","startedAtUtc":"2026-12-11T14:00:00Z",
                       "monitor":{"version":"1.0.0.0","startedAtUtc":"2026-12-11T13:00:00Z","incidentCount":21}}"#;

        let status: ApiStatus = serde_json::from_str(json).unwrap();

        assert_eq!(health_of(&status), Health::Running);
    }

    #[test]
    fn status_from_the_api_without_a_monitor_is_unreachable() {
        let json = r#"{"service":"SecurityMonitorApi","version":"1.0.0.0","startedAtUtc":"2026-12-11T14:00:00Z","monitor":null}"#;

        let status: ApiStatus = serde_json::from_str(json).unwrap();

        assert_eq!(health_of(&status), Health::MonitorUnreachable);
    }
}
