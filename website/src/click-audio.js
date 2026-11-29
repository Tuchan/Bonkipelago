// Short effects are decoded once. Never queue old taps behind loading or resume.
export function createClickAudio({context, fetchBytes, now = () => performance.now(), maxAge = 100}) {
  const buffers = new Map();
  const pending = new Map();
  const versions = new Map();
  const voices = new Map();
  function preload(src) {
    if (pending.has(src)) return pending.get(src);
    const ready = fetchBytes(src).then(bytes => context.decodeAudioData(bytes))
      .then(buffer => { buffers.set(src, buffer); })
      .catch(() => { pending.delete(src); });
    pending.set(src, ready);
    return ready;
  }
  function play(src, volume) {
    if (!(volume > 0)) return;
    const version = (versions.get(src) || 0) + 1;
    versions.set(src, version);
    const started = now();
    // Loading is deliberately not awaited: a late click is worse than a missed click.
    void preload(src);
    const start = () => {
      if (versions.get(src) !== version || now() - started > maxAge || context.state !== 'running') return;
      const buffer = buffers.get(src);
      if (!buffer) return;
      voices.get(src)?.stop();
      const voice = context.createBufferSource();
      const gain = context.createGain();
      voice.buffer = buffer;
      gain.gain.value = Math.min(1, volume);
      voice.connect(gain); gain.connect(context.destination);
      voices.set(src, voice);
      voice.onended = () => {
        if (voices.get(src) === voice) voices.delete(src);
        voice.disconnect(); gain.disconnect();
      };
      voice.start();
    };
    if (context.state === 'running') start();
    else context.resume().then(start).catch(() => {});
  }
  function stop() {
    for (const src of versions.keys()) versions.set(src, versions.get(src) + 1);
    for (const voice of voices.values()) voice.stop();
    voices.clear();
  }
  return {preload, play, stop};
}