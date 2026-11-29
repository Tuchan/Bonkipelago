import { connect, connectionCode, emptyConfig, loadConfig, saveConfig } from "./tracker.js";

const form = document.querySelector("form");
const status = document.querySelector(".status");
const saveButton = form.querySelector("button");
let disconnect = () => {};

function markSave(state) {
  saveButton.classList.toggle("is-valid", state === "valid");
  saveButton.classList.toggle("is-invalid", state === "invalid");
}

function readForm() {
  const data = new FormData(form);
  return {
    host: String(data.get("host") || "").trim(),
    port: String(data.get("port") || "").trim(),
    slot: String(data.get("slot") || "").trim(),
    password: String(data.get("password") || ""),
  };
}

function fill(config) {
  form.host.value = config.host;
  form.port.value = config.port;
  form.slot.value = config.slot;
  form.password.value = config.password;
}

function onLocalServer() {
  const host = location.hostname;
  return host === "localhost" || host === "127.0.0.1" || host === "::1";
}

function charactersPath() {
  const path = location.pathname.replace(/index\.html$/, "").replace(/\/$/, "");
  return `${path}/characters`;
}

function charactersAddress(config) {
  const url = new URL(charactersPath(), location.origin);
  if (!onLocalServer()) url.search = connectionCode(config);
  return url.href;
}

const link = document.querySelector(".characters-link");

function showLink() {
  const config = readForm();
  link.textContent = onLocalServer() || config.slot ? charactersAddress(config) : "";
}

async function storeLocal(config) {
  if (!onLocalServer()) return;
  const response = await fetch("/connection", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(config),
  });
  if (!response.ok) status.textContent = "The local overlay did not store the slot.";
}

async function watch() {
  disconnect();
  const config = readForm();
  saveConfig(config);
  showLink();
  if (!config.slot) {
    status.textContent = "Enter the slot name.";
    markSave("invalid");
    return;
  }
  try {
    await storeLocal(config);
  } catch {
    status.textContent = "The local overlay did not store the slot.";
    markSave("invalid");
    return;
  }
  if (status.textContent === "The local overlay did not store the slot.") {
    markSave("invalid");
    return;
  }
  disconnect = connect(config, {
    onStatus(text) {
      status.textContent = text;
      if (text === "Connected") markSave("valid");
      else if (text === "Connecting") markSave("");
      else markSave("invalid");
    },
    onCharacters() {},
  });
}

for (const node of document.querySelectorAll(onLocalServer() ? ".public-only" : ".local-only")) {
  node.remove();
}
fill({ ...emptyConfig(), ...loadConfig() });
showLink();
form.addEventListener("submit", (event) => {
  event.preventDefault();
  watch();
});
form.addEventListener("input", showLink);