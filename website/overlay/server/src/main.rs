use std::fs::File;
use std::io::{Read, Write};
use std::net::{TcpListener, TcpStream};
use std::path::{Component, Path, PathBuf};
use std::time::Duration;

const PORT: u16 = 4317;

fn main() {
    let root = content_root();
    let listener = TcpListener::bind(("127.0.0.1", PORT)).unwrap_or_else(|error| {
        eprintln!("Couldn't listen on 127.0.0.1:{PORT}: {error}");
        std::process::exit(1);
    });
    println!("Serving http://127.0.0.1:{PORT}/overlay");
    println!("Characters: http://127.0.0.1:{PORT}/overlay/characters");
    println!("Folder: {}", root.display());
    open_setup_page();
    for stream in listener.incoming() {
        let Ok(mut stream) = stream else {
            continue;
        };
        let _ = serve(&root, &mut stream);
    }
}

fn open_setup_page() {
    let url = format!("http://127.0.0.1:{PORT}/overlay");
    let mut command = if cfg!(target_os = "macos") {
        let mut command = std::process::Command::new("open");
        command.arg(&url);
        command
    } else if cfg!(target_os = "windows") {
        let mut command = std::process::Command::new("cmd");
        command.args(["/C", "start", "", &url]);
        command
    } else {
        let mut command = std::process::Command::new("xdg-open");
        command.arg(&url);
        command
    };
    command
        .stdin(std::process::Stdio::null())
        .stdout(std::process::Stdio::null())
        .stderr(std::process::Stdio::null());
    let _ = command.spawn();
}

fn content_root() -> PathBuf {
    if let Ok(exe) = std::env::current_exe() {
        if let Some(dir) = exe.parent() {
            if dir.join("index.html").is_file() {
                return dir.to_path_buf();
            }
        }
    }
    std::env::current_dir().unwrap_or_else(|_| PathBuf::from("."))
}

fn serve(root: &Path, stream: &mut TcpStream) -> std::io::Result<()> {
    stream.set_read_timeout(Some(Duration::from_secs(3)))?;
    stream.set_write_timeout(Some(Duration::from_secs(3)))?;
    let request = read_http(stream)?;
    let path = normalize_request(&request.path);
    if path == "/connection" {
        return serve_connection(root, stream, &request);
    }
    if request.method != "GET" {
        return write_status(stream, "404 Not Found");
    }
    let Some(file_path) = local_file(root, &request.path) else {
        return write_status(stream, "404 Not Found");
    };
    let mut file = match File::open(&file_path) {
        Ok(file) => file,
        Err(_) => return write_status(stream, "404 Not Found"),
    };
    let mut body = Vec::new();
    file.read_to_end(&mut body)?;
    let kind = content_type(&file_path);
    let header = format!(
        "HTTP/1.1 200 OK\r\nContent-Type: {kind}\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
        body.len()
    );
    stream.write_all(header.as_bytes())?;
    stream.write_all(&body)?;
    Ok(())
}

struct Incoming {
    method: String,
    path: String,
    body: String,
}

fn read_http(stream: &mut TcpStream) -> std::io::Result<Incoming> {
    let mut buffer = Vec::new();
    let mut chunk = [0; 1024];
    let mut header_end = None;
    let mut content_length = 0usize;
    loop {
        let read = stream.read(&mut chunk)?;
        if read == 0 {
            break;
        }
        buffer.extend_from_slice(&chunk[..read]);
        if header_end.is_none() {
            if let Some(end) = find_header_end(&buffer) {
                header_end = Some(end);
                content_length = content_length_of(&buffer[..end]);
            }
        }
        if let Some(end) = header_end {
            if buffer.len() >= end + content_length || buffer.len() > 16384 {
                break;
            }
        } else if buffer.len() > 16384 {
            break;
        }
    }
    let header_text = String::from_utf8_lossy(&buffer);
    let mut lines = header_text.lines();
    let request_line = lines.next().unwrap_or("");
    let mut parts = request_line.split(' ');
    let method = parts.next().unwrap_or("").to_string();
    let path = parts.next().unwrap_or("/").to_string();
    let body = match header_end {
        Some(end) if end <= buffer.len() => {
            String::from_utf8_lossy(&buffer[end..buffer.len().min(end + content_length)]).into_owned()
        }
        _ => String::new(),
    };
    Ok(Incoming { method, path, body })
}

fn find_header_end(buffer: &[u8]) -> Option<usize> {
    buffer
        .windows(4)
        .position(|window| window == b"\r\n\r\n")
        .map(|pos| pos + 4)
}

fn content_length_of(headers: &[u8]) -> usize {
    let text = String::from_utf8_lossy(headers);
    for line in text.lines() {
        let Some((name, value)) = line.split_once(':') else {
            continue;
        };
        if name.eq_ignore_ascii_case("content-length") {
            return value.trim().parse().unwrap_or(0);
        }
    }
    0
}

fn serve_connection(root: &Path, stream: &mut TcpStream, request: &Incoming) -> std::io::Result<()> {
    let file = root.join("connection.json");
    if request.method == "GET" {
        let Ok(body) = std::fs::read(&file) else {
            return write_status(stream, "404 Not Found");
        };
        return write_body(stream, "200 OK", "application/json", &body);
    }
    if request.method == "POST" && store_connection(&file, &request.body) {
        return write_body(stream, "204 No Content", "text/plain", b"");
    }
    write_status(stream, "404 Not Found")
}

fn store_connection(file: &Path, body: &str) -> bool {
    let trimmed = body.trim();
    if trimmed.len() > 4096 || !trimmed.starts_with('{') || !trimmed.contains("\"slot\"") {
        return false;
    }
    std::fs::write(file, trimmed).is_ok()
}

fn normalize_request(request_path: &str) -> String {
    let path = request_path.split('?').next().unwrap_or("/");
    let path = path.split('#').next().unwrap_or(path);
    if path == "/overlay" || path == "/overlay/" {
        return "/".to_string();
    }
    if let Some(rest) = path.strip_prefix("/overlay/") {
        return format!("/{rest}");
    }
    path.to_string()
}

fn local_file(root: &Path, request_path: &str) -> Option<PathBuf> {
    let path = normalize_request(request_path);
    if path.contains('\\') || path.contains('%') {
        return None;
    }
    let relative = match path.as_str() {
        "/" | "/index.html" => "index.html",
        "/characters" | "/characters/" | "/characters/index.html" => "characters/index.html",
        "/connection" | "/connection.json" => return None,
        other => other.trim_start_matches('/'),
    };
    let relative_path = Path::new(relative);
    if relative.is_empty()
        || relative_path
            .components()
            .any(|component| !matches!(component, Component::Normal(_)))
    {
        return None;
    }
    Some(root.join(relative_path))
}

fn content_type(path: &Path) -> &'static str {
    match path.extension().and_then(|ext| ext.to_str()) {
        Some("html") => "text/html; charset=utf-8",
        Some("js") => "text/javascript; charset=utf-8",
        Some("css") => "text/css; charset=utf-8",
        Some("json") => "application/json",
        Some("png") => "image/png",
        Some("ttf") => "font/ttf",
        _ => "application/octet-stream",
    }
}

fn write_status(stream: &mut TcpStream, status: &str) -> std::io::Result<()> {
    write_body(stream, status, "text/plain; charset=utf-8", status.as_bytes())
}

fn write_body(
    stream: &mut TcpStream,
    status: &str,
    content_type: &str,
    body: &[u8],
) -> std::io::Result<()> {
    let header = format!(
        "HTTP/1.1 {status}\r\nContent-Type: {content_type}\r\nContent-Length: {}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n",
        body.len()
    );
    stream.write_all(header.as_bytes())?;
    stream.write_all(body)?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::local_file;
    use std::path::Path;

    #[test]
    fn maps_characters_and_rejects_escape() {
        let root = Path::new("/overlay");
        assert_eq!(
            local_file(root, "/characters").unwrap(),
            root.join("characters/index.html")
        );
        assert_eq!(
            local_file(root, "/").unwrap(),
            root.join("index.html")
        );
        assert_eq!(
            local_file(root, "/overlay").unwrap(),
            root.join("index.html")
        );
        assert_eq!(
            local_file(root, "/overlay/characters").unwrap(),
            root.join("characters/index.html")
        );
        assert_eq!(
            local_file(root, "/overlay/assets/characters/Fox.png").unwrap(),
            root.join("assets/characters/Fox.png")
        );
        assert!(local_file(root, "/../secret").is_none());
        assert!(local_file(root, "/assets/%2e%2e/secret").is_none());
    }
}