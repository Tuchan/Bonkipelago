import { createClickAudio } from "./click-audio.js";
const STORAGE_KEY = "bonkipelago.volume";

function loadVolume() {
  const raw = localStorage.getItem(STORAGE_KEY);
  if (!raw) return { level: 1, muted: false };
  try {
    const data = JSON.parse(raw);
    const level = Number(data.level);
    return {
      level: Number.isFinite(level) ? clamp01(level) : 1,
      muted: Boolean(data.muted),
    };
  } catch {
    return { level: 1, muted: false };
  }
}

function clamp01(n) {
  return Math.min(1, Math.max(0, n));
}

let state = loadVolume();

function persist() {
  player?.stop();
  localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
}

export function getClickVolumeState() {
  return { level: state.level, muted: state.muted };
}

export function getClickVolume() {
  if (state.muted || state.level <= 0) return 0;
  return state.level;
}

export function setClickVolume(level) {
  const n = clamp01(Number(level));
  state.level = Number.isFinite(n) ? n : 1;
  state.muted = state.level <= 0;
  persist();
}

export function toggleClickMute() {
  if (getClickVolume() <= 0) {
    state.muted = false;
    if (state.level <= 0) state.level = 1;
  } else {
    state.muted = true;
  }
  persist();
}

let player = null;
const Context = globalThis.AudioContext || globalThis.webkitAudioContext;
if (Context) {
  try {
    player = createClickAudio({
      context: new Context({latencyHint: "interactive"}),
      fetchBytes: async src => {
        const response = await fetch(src);
        if (!response.ok) throw new Error("Sound unavailable");
        return response.arrayBuffer();
      },
    });
    for (const name of ["Select", "Enter5", "Error"]) void player.preload(`assets/${name}.ogg`);
  } catch { /* Sound is optional; controls must still work. */ }
}

export function playSound(src, volume = 1) {
  const master = getClickVolume();
  if (master <= 0) return;
  player?.play(src, clamp01(volume * master));
}