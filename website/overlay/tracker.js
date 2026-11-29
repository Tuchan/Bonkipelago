const UUID_KEY = "bonkipelago.overlay.uuid";
const CONFIG_KEY = "bonkipelago.overlay.connection";
const CHARACTER_PREFIX = "Character - ";
const characterIds = new Map();
let namesReady = null;

function ensureNames() {
  if (!namesReady) {
    namesReady = fetch(new URL("game_data.json", import.meta.url))
      .then((response) => response.json())
      .then((data) => {
        for (const [id, label] of Object.entries(data.names.characters))
          characterIds.set(label, id);
      });
  }
  return namesReady;
}

function clientUuid() {
  try {
    const existing = localStorage.getItem(UUID_KEY);
    if (existing) return existing;
    const id = crypto.randomUUID();
    localStorage.setItem(UUID_KEY, id);
    return id;
  } catch {
    return crypto.randomUUID();
  }
}

function isLocalHost(hostname) {
  const host = hostname.replace(/^\[|\]$/g, "").toLowerCase();
  if (host === "localhost" || host === "127.0.0.1" || host === "::1") return true;
  if (host.endsWith(".local")) return true;
  if (!host.includes(".")) return true;
  if (/^192\.168\.\d+\.\d+$/.test(host)) return true;
  if (/^10\.\d+\.\d+\.\d+$/.test(host)) return true;
  if (/^172\.(1[6-9]|2\d|3[0-1])\.\d+\.\d+$/.test(host)) return true;
  return false;
}

export function serverUrl(host, port) {
  let raw = (host || "").trim() || "localhost";
  let explicit = "";
  if (raw.startsWith("wss://")) {
    explicit = "wss";
    raw = raw.slice(6);
  } else if (raw.startsWith("ws://")) {
    explicit = "ws";
    raw = raw.slice(5);
  }
  raw = raw.replace(/\/+$/, "");
  let hostname = raw;
  let parsedPort = "";
  if (raw.startsWith("[")) {
    const end = raw.indexOf("]");
    hostname = end >= 0 ? raw.slice(0, end + 1) : raw;
    if (end >= 0 && raw[end + 1] === ":") parsedPort = raw.slice(end + 2);
  } else {
    const colon = raw.lastIndexOf(":");
    if (colon > 0 && raw.indexOf(":") === colon) {
      hostname = raw.slice(0, colon);
      parsedPort = raw.slice(colon + 1);
    }
  }
  const usePort = parsedPort || String(port || "38281");
  const proto = explicit || (isLocalHost(hostname) ? "ws" : "wss");
  return `${proto}://${hostname}:${usePort}`;
}

function versionOf(packet) {
  const version = packet.version;
  if (version && typeof version.major === "number") {
    return {
      major: version.major,
      minor: version.minor ?? 0,
      build: version.build ?? 0,
      class: "Version",
    };
  }
  return { major: 0, minor: 6, build: 2, class: "Version" };
}

export function emptyConfig() {
  return { host: "localhost", port: "38281", slot: "", password: "" };
}

export function loadConfig() {
  const config = emptyConfig();
  try {
    const saved = JSON.parse(localStorage.getItem(CONFIG_KEY) || "");
    if (saved && typeof saved === "object") {
      if (typeof saved.host === "string") config.host = saved.host;
      if (typeof saved.port === "string") config.port = saved.port;
      if (typeof saved.slot === "string") config.slot = saved.slot;
      if (typeof saved.password === "string") config.password = saved.password;
    }
  } catch {
    // An empty or older save just uses the defaults.
  }
  const params = new URLSearchParams(location.search);
  for (const key of ["host", "port", "slot", "password"]) {
    const value = params.get(key);
    if (value != null && value !== "") config[key] = value;
  }
  return config;
}

export function saveConfig(config) {
  localStorage.setItem(
    CONFIG_KEY,
    JSON.stringify({
      host: config.host,
      port: config.port,
      slot: config.slot,
      password: config.password,
    }),
  );
}

export function connectionCode(config) {
  const params = new URLSearchParams();
  if (config.host) params.set("host", config.host);
  if (config.port) params.set("port", config.port);
  if (config.slot) params.set("slot", config.slot);
  if (config.password) params.set("password", config.password);
  return params.toString();
}

export function configFromCode(text) {
  const raw = String(text || "").trim();
  if (!raw) return null;
  let params;
  try {
    params = raw.includes("://")
      ? new URL(raw).searchParams
      : new URLSearchParams(raw.replace(/^\?/, ""));
  } catch {
    return null;
  }
  const config = emptyConfig();
  for (const key of ["host", "port", "slot", "password"]) {
    const value = params.get(key);
    if (value != null) config[key] = value;
  }
  if (!(config.slot || "").trim()) return null;
  return config;
}

export function characterIdFromItem(name) {
  if (typeof name !== "string" || !name.startsWith(CHARACTER_PREFIX)) return "";
  return characterIds.get(name.slice(CHARACTER_PREFIX.length)) || "";
}

function itemNames(packet) {
  const games = packet.data?.games || {};
  const game = games.Megabonk || games.megabonk;
  if (!game || !game.item_name_to_id) return null;
  const names = new Map();
  for (const [name, id] of Object.entries(game.item_name_to_id)) names.set(id, name);
  return names;
}

export function connect(config, handlers) {
  const slot = (config.slot || "").trim();
  if (!slot) {
    handlers.onStatus("Not connected");
    return () => {};
  }

  let socket = null;
  let stopped = false;
  let attempt = 0;
  let retry = 0;
  const items = [];
  let names = null;

  const publish = () => {
    const unlocked = new Set();
    if (!names) return;
    ensureNames().then(() => {
      for (const id of items) {
        const name = names.get(id);
        const character = characterIdFromItem(name);
        if (character) unlocked.add(character);
      }
      handlers.onCharacters(unlocked);
    }, () => {});
  };

  const receive = (packet) => {
    const index = typeof packet.index === "number" ? packet.index : 0;
    const list = Array.isArray(packet.items) ? packet.items : [];
    if (index === 0) items.length = 0;
    if (index !== items.length) {
      socket?.send(JSON.stringify([{ cmd: "Sync" }]));
      return;
    }
    for (const item of list) {
      if (item && typeof item.item === "number") items.push(item.item);
    }
    publish();
  };

  const fail = (status) => {
    handlers.onStatus(status);
    if (stopped) return;
    window.clearTimeout(retry);
    const wait = Math.min(10000, 1000 * 2 ** Math.min(attempt, 4));
    retry = window.setTimeout(open, wait);
  };

  const open = () => {
    if (stopped) return;
    attempt += 1;
    handlers.onStatus("Connecting");
    const url = serverUrl(config.host, config.port);
    let opened;
    try {
      opened = new WebSocket(url);
    } catch {
      fail("Couldn't reach the server");
      return;
    }
    socket = opened;
    const generation = attempt;

    opened.onmessage = (event) => {
      if (stopped || socket !== opened || generation !== attempt) return;
      let packets;
      try {
        packets = JSON.parse(event.data);
      } catch {
        return;
      }
      if (!Array.isArray(packets)) packets = [packets];
      for (const packet of packets) {
        if (packet.cmd === "RoomInfo") {
          opened.send(JSON.stringify([
            { cmd: "GetDataPackage", games: ["Megabonk"] },
            {
              cmd: "Connect",
              password: config.password || "",
              name: slot,
              uuid: clientUuid(),
              game: "Megabonk",
              tags: ["Tracker"],
              version: versionOf(packet),
              items_handling: 7,
              slot_data: true,
            },
          ]));
        } else if (packet.cmd === "ConnectionRefused") {
          handlers.onStatus("Connection refused");
          stopped = true;
          opened.close();
        } else if (packet.cmd === "Connected") {
          attempt = 0;
          handlers.onStatus("Connected");
        } else if (packet.cmd === "DataPackage") {
          const mapped = itemNames(packet);
          if (mapped) {
            names = mapped;
            publish();
          }
        } else if (packet.cmd === "ReceivedItems") {
          receive(packet);
        }
      }
    };

    opened.onerror = () => {};

    opened.onclose = () => {
      if (stopped || socket !== opened) return;
      fail("Couldn't reach the server");
    };
  };

  open();
  return () => {
    stopped = true;
    window.clearTimeout(retry);
    const live = socket;
    socket = null;
    if (live) {
      live.onclose = null;
      live.close();
    }
  };
}