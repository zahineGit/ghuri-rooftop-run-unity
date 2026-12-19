// Tiny synthesised sound effects (no audio files, so they cost almost nothing in size). Audio only starts
// after the player's first touch or key press, as browsers and ad networks require.
export class Sound {
  constructor() { this.ctx = null; this.muted = false; this.master = null; }

  unlock() {
    if (this.ctx) { if (this.ctx.state === 'suspended') this.ctx.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    this.ctx = new AC();
    this.master = this.ctx.createGain();
    this.master.gain.value = this.muted ? 0 : 0.5;
    this.master.connect(this.ctx.destination);
    document.addEventListener('visibilitychange', () => {
      if (!this.ctx) return;
      if (document.hidden || this.paused) this.ctx.suspend(); else this.ctx.resume();
    });
  }

  setPaused(p) {
    this.paused = p;
    if (this.ctx) { if (p) this.ctx.suspend(); else this.ctx.resume(); }
  }
  toggle() {
    this.muted = !this.muted;
    if (this.master) this.master.gain.value = this.muted ? 0 : 0.5;
  }

  tone(freq, dur, type = 'sine', vol = 0.3, slide = 0, delay = 0) {
    const c = this.ctx;
    if (!c || this.muted) return;
    const t = c.currentTime + delay;
    const o = c.createOscillator(), g = c.createGain();
    o.type = type;
    o.frequency.setValueAtTime(freq, t);
    if (slide) o.frequency.exponentialRampToValueAtTime(Math.max(30, freq + slide), t + dur);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(vol, t + 0.01);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    o.connect(g); g.connect(this.master);
    o.start(t); o.stop(t + dur + 0.02);
  }

  noise(dur, vol = 0.2, from = 1200, to = 300) {
    const c = this.ctx;
    if (!c || this.muted) return;
    const len = Math.floor(c.sampleRate * dur), buf = c.createBuffer(1, len, c.sampleRate), d = buf.getChannelData(0);
    for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / len);
    const s = c.createBufferSource(), f = c.createBiquadFilter(), g = c.createGain();
    s.buffer = buf; f.type = 'bandpass';
    f.frequency.setValueAtTime(from, c.currentTime);
    f.frequency.exponentialRampToValueAtTime(to, c.currentTime + dur);
    g.gain.value = vol;
    s.connect(f); f.connect(g); g.connect(this.master);
    s.start();
  }

  kite(n) {
    // a bright two-note chime that climbs as the combo grows
    const step = [0, 2, 4, 7, 9, 12][n % 6];
    const f = 880 * Math.pow(2, step / 12);
    this.tone(f, 0.12, 'triangle', 0.22);
    this.tone(f * 1.5, 0.16, 'sine', 0.14, 0, 0.05);
  }
  jump() { this.noise(0.22, 0.25, 600, 2400); this.tone(320, 0.18, 'sine', 0.12, 260); }
  swish() { this.noise(0.15, 0.18, 2200, 700); }
  land() { this.noise(0.08, 0.2, 400, 120); }
  crash() { this.noise(0.4, 0.45, 500, 80); this.tone(140, 0.35, 'square', 0.12, -90); }
  win() { [0, 4, 7, 12].forEach((s, i) => this.tone(660 * Math.pow(2, s / 12), 0.25, 'triangle', 0.2, 0, i * 0.09)); }
}
