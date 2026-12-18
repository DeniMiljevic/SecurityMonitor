//! Talks to the local SecurityMonitor API. The token is read from its file for every request and
//! never leaves this module, so it never reaches the JavaScript in the window.
use std::path::{Path, PathBuf};
use std::time::Duration;

use serde::Deserialize;
use serde::de::DeserializeOwned;
use serde_json::Value;

const API_URL: &str = "http://127.0.0.1:5788";
const REQUEST_TIMEOUT: Duration = Duration::from_secs(3);

#[derive(Debug, Deserialize)]
pub struct ApiStatus {
    pub monitor: Option<MonitorStatus>,
}

#[derive(Debug, Deserialize)]
pub struct MonitorStatus {
    #[serde(default)]
    pub problem: Option<Problem>,
}

#[derive(Debug, Deserialize)]
pub struct Problem {
    pub error: String,
}

/// What the dot in the tray shows.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Health {
    Running,
    NotReading(String),
    MonitorUnreachable,
    ApiUnreachable(String),
}

impl Health {
    pub fn describe(&self) -> String {
        match self {
            Health::Running => "monitoring is running".to_string(),
            Health::NotReading(error) => format!("failed logins cannot be read ({error})"),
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
    match get_json::<ApiStatus>(client, "/api/status").await {
        Ok(status) => health_of(&status),
        Err(reason) => Health::ApiUnreachable(reason),
    }
}

pub fn health_of(status: &ApiStatus) -> Health {
    match &status.monitor {
        Some(MonitorStatus {
            problem: Some(problem),
        }) => Health::NotReading(problem.error.clone()),
        Some(_) => Health::Running,
        None => Health::MonitorUnreachable,
    }
}

#[tauri::command]
pub async fn get_status(client: tauri::State<'_, reqwest::Client>) -> Result<Value, String> {
    get_json(&client, "/api/status").await
}

#[tauri::command]
pub async fn get_incidents(
    client: tauri::State<'_, reqwest::Client>,
    take: u32,
) -> Result<Value, String> {
    get_json(&client, &format!("/api/incidents?take={take}")).await
}

async fn get_json<T: DeserializeOwned>(client: &reqwest::Client, path: &str) -> Result<T, String> {
    let token = read_token(&token_file())?;
    send(client, &format!("{API_URL}{path}"), &token).await
}

async fn send<T: DeserializeOwned>(
    client: &reqwest::Client,
    url: &str,
    token: &str,
) -> Result<T, String> {
    let response = client
        .get(url)
        .bearer_auth(token)
        .send()
        .await
        .map_err(|_| "no answer".to_string())?;

    if !response.status().is_success() {
        return Err(format!("status {}", response.status().as_u16()));
    }

    response
        .json::<T>()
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
    use std::io::{Read, Write};
    use std::net::TcpListener;
    use std::thread::JoinHandle;

    use serde_json::json;
    use tauri::async_runtime::block_on;

    use super::*;

    fn fake_api(status: &str, body: &str) -> (String, JoinHandle<String>) {
        let listener = TcpListener::bind("127.0.0.1:0").unwrap();
        let url = format!("http://{}/api/status", listener.local_addr().unwrap());
        let response = format!(
            "HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{body}",
            body.len()
        );

        let server = std::thread::spawn(move || {
            let (mut stream, _) = listener.accept().unwrap();
            let mut request = Vec::new();
            let mut buffer = [0; 1024];

            while !request.ends_with(b"\r\n\r\n") {
                let read = stream.read(&mut buffer).unwrap();
                if read == 0 {
                    break;
                }
                request.extend_from_slice(&buffer[..read]);
            }

            stream.write_all(response.as_bytes()).unwrap();
            String::from_utf8(request).unwrap()
        });

        (url, server)
    }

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

    #[test]
    fn status_from_the_api_with_a_problem_is_not_reading() {
        let json = r#"{"service":"SecurityMonitorApi","version":"1.0.0.0","startedAtUtc":"2026-12-11T14:00:00Z",
                       "monitor":{"version":"1.0.0.0","startedAtUtc":"2026-12-11T13:00:00Z","incidentCount":21,
                                  "problem":{"sinceUtc":"2026-12-13T15:07:00Z","error":"FileNotFoundException: Could not load System.Xml.XDocument"}}}"#;

        let status: ApiStatus = serde_json::from_str(json).unwrap();

        assert_eq!(
            health_of(&status),
            Health::NotReading(
                "FileNotFoundException: Could not load System.Xml.XDocument".to_string()
            )
        );
    }

    #[test]
    fn send_passes_the_token_and_returns_the_answer() {
        let (url, server) = fake_api("200 OK", r#"{"answer":42}"#);

        let answer = block_on(send::<Value>(&client(), &url, "ABC123"));

        assert_eq!(answer, Ok(json!({ "answer": 42 })));
        let request = server.join().unwrap().to_lowercase();
        assert!(request.contains("authorization: bearer abc123"));
    }

    #[test]
    fn send_with_a_rejected_request_fails_with_the_status() {
        let (url, _server) = fake_api("401 Unauthorized", "");

        let answer = block_on(send::<Value>(&client(), &url, "WRONG"));

        assert_eq!(answer, Err("status 401".to_string()));
    }

    #[test]
    fn send_with_an_answer_that_is_not_json_fails() {
        let (url, _server) = fake_api("200 OK", "<html></html>");

        let answer = block_on(send::<Value>(&client(), &url, "ABC123"));

        assert_eq!(answer, Err("unexpected answer".to_string()));
    }

    #[test]
    fn send_without_a_server_fails_with_no_answer() {
        let url = {
            let listener = TcpListener::bind("127.0.0.1:0").unwrap();
            format!("http://{}/api/status", listener.local_addr().unwrap())
        };

        let answer = block_on(send::<Value>(&client(), &url, "ABC123"));

        assert_eq!(answer, Err("no answer".to_string()));
    }
}
