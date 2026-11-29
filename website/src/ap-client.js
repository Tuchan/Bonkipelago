const UUID_KEY = "bonkipelago.dev.uuid";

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

function quote(value) {
  return `"${String(value).replace(/\\/g, "\\\\").replace(/"/g, '\\"')}"`;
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

function messageText(packet) {
  if (typeof packet.text === "string" && packet.text) return packet.text;
  if (!Array.isArray(packet.data)) return "";
  return packet.data
    .map((part) => {
      if (typeof part === "string") return part;
      if (part && typeof part.text === "string") return part.text;
      return "";
    })
    .join("");
}

function readPackage(packet) {
  const games = packet.data?.games || {};
  const game = games.Megabonk || games.megabonk;
  if (!game) return null;
  return {
    items: Object.keys(game.item_name_to_id || {}),
    locations: Object.keys(game.location_name_to_id || {}),
  };
}

function readPlayers(list) {
  if (!Array.isArray(list)) return [];
  return list.map((player) => ({
    team: player.team,
    slot: player.slot,
    name: player.name,
    alias: player.alias || player.name,
  }));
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

const emptyState = () => ({
  status: "disconnected",
  url: "",
  error: "",
  admin: false,
  adminNote: "",
  slotName: "",
  slot: null,
  team: null,
  targetSlot: null,
  players: [],
  items: [],
  locations: [],
  slotData: null,
  log: [],
});

export class ApClient {
  constructor() {
    this.state = emptyState();
    this.listeners = new Set();
    this.socket = null;
    this.roomPassword = "";
    this.adminPassword = "";
    this._gen = 0;
    this._logId = 0;
    this._queue = [];
    this._awaitingLogin = false;
    this._deathTime = null;
    this._deathCause = "";
  }

  subscribe(fn) {
    this.listeners.add(fn);
    fn(this.state);
    return () => this.listeners.delete(fn);
  }

  _update(patch) {
    this.state = { ...this.state, ...patch };
    for (const fn of this.listeners) fn(this.state);
  }

  _log(text) {
    const line = String(text ?? "").trim();
    if (!line) return;
    const log = [...this.state.log, { id: ++this._logId, text: line }].slice(-200);
    this._update({ log });
  }

  _send(packets) {
    if (!this.socket || this.socket.readyState !== WebSocket.OPEN) return false;
    this.socket.send(JSON.stringify(packets));
    return true;
  }

  _playerName(slot) {
    const player = this.state.players.find((entry) => entry.slot === slot);
    return player?.name || this.state.slotName;
  }

  setTarget(slot) {
    this._update({ targetSlot: slot });
  }

  connect({ host, port, slot, roomPassword, adminPassword }) {
    const slotName = slot.trim();
    if (!slotName) {
      this._log("Enter the slot name.");
      return;
    }
    this.disconnect({ silent: true });
    const url = serverUrl(host, port);
    const gen = ++this._gen;
    this.roomPassword = roomPassword;
    this.adminPassword = adminPassword;
    this._queue = [];
    this._awaitingLogin = false;
    this._deathTime = null;
    this._deathCause = "";
    this._update({
      status: "connecting",
      url,
      error: "",
      admin: false,
      adminNote: adminPassword
        ? ""
        : "No admin password. Sends to your own slot use !getitem, which needs item_cheat on the server.",
      slotName,
      slot: null,
      team: null,
      targetSlot: null,
      players: [],
      items: [],
      locations: [],
      slotData: null,
    });
    this._log(`Connecting to ${url} as ${slotName}`);

    let sentConnect = false;
    let socket;
    try {
      socket = new WebSocket(url);
    } catch {
      this._log("Could not reach the server.");
      this._update({
        status: "error",
        error: "Could not reach the server.",
        admin: false,
      });
      return;
    }
    this.socket = socket;

    socket.onopen = () => {
      if (this._gen !== gen) return;
    };

    socket.onmessage = (event) => {
      if (this._gen !== gen) return;
      let packets;
      try {
        packets = JSON.parse(event.data);
      } catch {
        this._log("The server sent a packet this page could not read.");
        return;
      }
      if (!Array.isArray(packets)) packets = [packets];
      for (const packet of packets) this._onPacket(packet, () => {
        if (sentConnect) return;
        sentConnect = true;
        this._send([
          { cmd: "GetDataPackage", games: ["Megabonk"] },
          {
            cmd: "Connect",
            password: this.roomPassword,
            name: slotName,
            uuid: clientUuid(),
            game: "",
            tags: ["TextOnly", "DeathLink"],
            version: versionOf(packet),
            items_handling: 0,
            slot_data: true,
          },
        ]);
      });
    };

    socket.onclose = () => {
      if (this._gen !== gen || this.socket !== socket) return;
      this.socket = null;
      this._awaitingLogin = false;
      this._queue = [];
      if (this.state.status === "connecting") {
        this._log("Could not reach the server.");
        this._update({
          status: "error",
          error: "Could not reach the server.",
          admin: false,
        });
        return;
      }
      if (this.state.status === "refused" || this.state.status === "error") {
        this._update({ admin: false });
        return;
      }
      this._log("Disconnected.");
      this._update({ status: "disconnected", admin: false });
    };
  }

  disconnect({ silent = false } = {}) {
    const live = this.state.status === "connecting" || this.state.status === "connected";
    this._gen++;
    this._queue = [];
    this._awaitingLogin = false;
    const socket = this.socket;
    this.socket = null;
    if (socket) {
      socket.onclose = null;
      socket.onerror = null;
      socket.onmessage = null;
      socket.close();
    }
    if (!silent && live) this._log("Disconnected.");
    if (this.state.status !== "disconnected") {
      this._update({ status: "disconnected", admin: false });
    }
  }

  _onPacket(packet, onRoom) {
    const cmd = packet.cmd;
    if (cmd === "RoomInfo") {
      if (packet.password && !this.roomPassword) {
        this._log("This room requires a password.");
      }
      onRoom();
      return;
    }
    if (cmd === "ConnectionRefused") {
      const error = (packet.errors || []).join(", ") || "Refused";
      this._log(`Connection refused: ${error}`);
      this._update({ status: "refused", error, admin: false });
      const socket = this.socket;
      if (socket) {
        this._gen++;
        this.socket = null;
        socket.onclose = null;
        socket.close();
      }
      return;
    }
    if (cmd === "Connected") {
      const players = readPlayers(packet.players).filter((player) => player.team === packet.team);
      const slotName = this._nameFor(players, packet.slot) || this.state.slotName;
      this._update({
        status: "connected",
        error: "",
        slot: packet.slot,
        team: packet.team,
        slotName,
        targetSlot: packet.slot,
        players,
        slotData: packet.slot_data || {},
      });
      this._log(`Connected as ${slotName}.`);
      if (this.adminPassword) {
        this._awaitingLogin = true;
        this._sayRaw(`!admin login ${this.adminPassword}`);
      }
      return;
    }
    if (cmd === "DataPackage") {
      const pack = readPackage(packet);
      if (!pack) {
        this._log("This server has no Megabonk data package.");
        return;
      }
      this._update({ items: pack.items, locations: pack.locations });
      this._log(`${pack.items.length} items, ${pack.locations.length} locations.`);
      return;
    }
    if (cmd === "RoomUpdate" && Array.isArray(packet.players)) {
      const team = this.state.team;
      const players = readPlayers(packet.players).filter((player) => team == null || player.team === team);
      this._update({ players });
      return;
    }
    if (cmd === "PrintJSON" || cmd === "Print") {
      const text = messageText(packet);
      if (!text) return;
      const prefix = packet.type ? `${packet.type}: ` : "";
      this._log(prefix + text);
      if (packet.type === "CommandResult" || packet.type === "AdminCommandResult") {
        this._noteAdmin(text);
      }
      return;
    }
    if (cmd === "Bounced" && Array.isArray(packet.tags) && packet.tags.includes("DeathLink")) {
      const data = packet.data || {};
      if (data.time != null && data.time === this._deathTime) return;
      if (data.source === this.state.slotName && data.cause === this._deathCause) return;
      const cause = data.cause || `Death link from ${data.source || "someone"}.`;
      this._log(`Death link: ${cause}`);
      return;
    }
    if (cmd === "InvalidPacket") {
      this._log(packet.text || "The server rejected a packet.");
    }
  }

  _nameFor(players, slot) {
    return players.find((player) => player.slot === slot)?.name || "";
  }

  _noteAdmin(text) {
    if (text.includes("Login successful")) {
      this._awaitingLogin = false;
      this._update({ admin: true, adminNote: "Admin login accepted." });
      const queued = this._queue;
      this._queue = [];
      for (const command of queued) this._sayRaw(`!admin ${command}`);
      return;
    }
    if (text.includes("Remote administration is disabled")) {
      this._awaitingLogin = false;
      this._queue = [];
      this._update({
        admin: false,
        adminNote: "Remote administration is disabled. Set server_password in the server host.yaml.",
      });
      return;
    }
    if (text.includes("Password incorrect")) {
      this._awaitingLogin = false;
      this._queue = [];
      this._update({ admin: false, adminNote: "Admin password was refused." });
    }
  }

  _sayRaw(text) {
    if (this.state.status !== "connected") {
      this._log("Not connected.");
      return false;
    }
    return this._send([{ cmd: "Say", text }]);
  }

  _admin(command) {
    if (this.state.status !== "connected") {
      this._log("Not connected.");
      return;
    }
    if (this.state.admin) {
      this._sayRaw(`!admin ${command}`);
      return;
    }
    if (!this.adminPassword) {
      this._log("Set the admin password. /send needs server_password in host.yaml.");
      return;
    }
    this._queue.push(command);
    if (!this._awaitingLogin) {
      this._awaitingLogin = true;
      this._sayRaw(`!admin login ${this.adminPassword}`);
    }
  }

  sendItem(item, count) {
    const name = item.trim();
    if (!name) return;
    const amount = Math.max(1, Math.min(100, Math.round(count) || 1));
    const player = this._playerName(this.state.targetSlot);
    if (!player) {
      this._log("Pick a player.");
      return;
    }
    if (this.adminPassword || this.state.admin) {
      const command = amount === 1
        ? `/send ${quote(player)} ${quote(name)}`
        : `/send_multiple ${amount} ${quote(player)} ${quote(name)}`;
      this._admin(command);
      return;
    }
    if (player !== this.state.slotName) {
      this._log("Set the admin password to send to another player.");
      return;
    }
    for (let i = 0; i < amount; i++) this._sayRaw(`!getitem ${name}`);
  }

  sendLocation(location) {
    const name = location.trim();
    if (!name) return;
    const player = this._playerName(this.state.targetSlot);
    if (!player) {
      this._log("Pick a player.");
      return;
    }
    this._admin(`/send_location ${quote(player)} ${quote(name)}`);
  }

  hintItem(item) {
    const name = item.trim();
    if (!name) return;
    const player = this._playerName(this.state.targetSlot);
    if (!player) {
      this._log("Pick a player.");
      return;
    }
    if (this.adminPassword || this.state.admin) {
      this._admin(`/hint ${quote(player)} ${quote(name)}`);
      return;
    }
    if (player !== this.state.slotName) {
      this._log("Set the admin password to hint for another player.");
      return;
    }
    this._sayRaw(`!hint ${name}`);
  }

  hintLocation(location) {
    const name = location.trim();
    if (!name) return;
    const player = this._playerName(this.state.targetSlot);
    if (!player) {
      this._log("Pick a player.");
      return;
    }
    if (this.adminPassword || this.state.admin) {
      this._admin(`/hint_location ${quote(player)} ${quote(name)}`);
      return;
    }
    if (player !== this.state.slotName) {
      this._log("Set the admin password to hint for another player.");
      return;
    }
    this._sayRaw(`!hint_location ${name}`);
  }

  sendDeath(cause) {
    if (this.state.status !== "connected") {
      this._log("Not connected.");
      return;
    }
    const source = this.state.slotName || "Dev";
    const text = cause.trim() || `${source} died.`;
    const time = Date.now() / 1000;
    this._deathTime = time;
    this._deathCause = text;
    this._send([{
      cmd: "Bounce",
      tags: ["DeathLink"],
      data: { time, source, cause: text },
    }]);
    this._log(`Sent death link: ${text}`);
  }
}

export const ap = new ApClient();