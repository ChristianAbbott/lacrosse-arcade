// Every sound is plain arithmetic on samples (no audio files), so a chosen one can be ported line by line to Sfx.cs.
function synthLib() {
  const R = 44100, P = 2 * Math.PI, { sin, exp, min, max, abs, tanh, tan, pow, floor } = Math;
  const val = (v, t) => typeof v === 'function' ? v(t) : v;
  const lerp = (a, b, k) => a + (b - a) * max(0, min(1, k));
  const glide = (a, b, T) => t => a * pow(b / a, min(1, t / T));            // pitch slide from a to b in T seconds
  const ad = (a, k) => t => min(1, t / a) * exp(-t * k);                      // fast attack, then decay
  const gate = (a, T, r) => t => min(1, t / a) * max(0, min(1, (T - t) / r)); // held note
  const hump = (T, p = 1) => t => pow(max(0, sin(Math.PI * min(1, t / T))), p);
  const hz = m => 440 * pow(2, (m - 69) / 12);

  function mk(sec, seed = 7, wrap = false) {
    let a = seed * 7919 + 13;
    const rnd = () => { a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
    return { d: new Float32Array(floor(sec * R)), wrap, rnd, r: (lo, hi) => lo + (hi - lo) * rnd() };
  }
  function put(s, at, x) {
    const o = floor(at * R), N = s.d.length;
    for (let i = 0; i < x.length; i++) { let j = o + i; if (j >= N) { if (!s.wrap) break; j %= N; } if (j >= 0) s.d[j] += x[i]; }
  }
  // state-variable filter: bp, lp or hp, with a cutoff that can move
  function filt(x, f, q = 0.8, m = 'lp') {
    let i1 = 0, i2 = 0, a1 = 0, a2 = 0, a3 = 0; const k = 1 / q, y = new Float32Array(x.length);
    for (let i = 0; i < x.length; i++) {
      if (i % 16 === 0) { const g = tan(Math.PI * max(20, min(18000, val(f, i / R))) / R); a1 = 1 / (1 + g * (g + k)); a2 = g * a1; a3 = g * a2; }
      const v3 = x[i] - i2, v1 = a1 * i1 + a2 * v3, v2 = i2 + a2 * i1 + a3 * v3;
      i1 = 2 * v1 - i1; i2 = 2 * v2 - i2;
      y[i] = m === 'lp' ? v2 : m === 'bp' ? k * v1 : x[i] - k * v1 - v2;
    }
    return y;
  }
  const blep = (p, dt) => p < dt ? (p /= dt, p + p - p * p - 1) : p > 1 - dt ? (p = (p - 1) / dt, p * p + p + p + 1) : 0;
  function wave(len, f, w = 'sin', ph = 0) {
    const n = floor(len * R), y = new Float32Array(n);
    for (let i = 0; i < n; i++) {
      const dt = val(f, i / R) / R; ph += dt; ph -= floor(ph);
      y[i] = w === 'sin' ? sin(P * ph) : w === 'tri' ? 1 - 4 * abs(ph - 0.5) : w === 'saw' ? 2 * ph - 1 - blep(ph, dt)
        : (ph < 0.5 ? 1 : -1) + blep(ph, dt) - blep((ph + 0.5) % 1, dt);
    }
    return y;
  }
  const shape = (x, e, g = 1) => { for (let i = 0; i < x.length; i++) x[i] *= g * val(e, i / R); return x; };
  const osc = (s, o) => { let x = wave(o.len, o.f, o.w, o.ph); if (o.lp) x = filt(x, o.lp, o.q || 0.8); put(s, o.at || 0, shape(x, o.e || ad(0.002, 10), o.g || 1)); };
  function nz(s, o) {
    const n = floor(o.len * R), x = new Float32Array(n);
    for (let i = 0; i < n; i++) x[i] = s.rnd() * 2 - 1;
    put(s, o.at || 0, shape(filt(x, o.f, o.q || 0.8, o.m || 'bp'), o.e || ad(0.001, 30), o.g || 1));
  }
  // struck object: a list of [frequency, decay, loudness]
  function hit(s, at, list, g = 1, wob) {
    for (const [f, k, a] of list) {
      const len = min(3, 7 / k), n = floor(len * R), y = new Float32Array(n); let ph = 0;
      for (let i = 0; i < n; i++) { const t = i / R; ph += f * (wob ? wob(t) : 1) / R; y[i] = sin(P * ph) * exp(-t * k) * min(1, t / 0.0006) * a * g; }
      put(s, at, y);
    }
  }
  const thud = (s, at, hi, lo, k, g = 1) => osc(s, { at, len: min(1, 7 / k), f: t => lo + (hi - lo) * exp(-t * 38), e: ad(0.002, k), g });
  const V = { oo: [330, 850, 2300], oh: [460, 880, 2500], uh: [630, 1200, 2500], ah: [760, 1220, 2650], eh: [560, 1800, 2600], ee: [300, 2250, 3000], ng: [280, 1300, 2300] };
  // a voice: buzz plus breath through three moving vowel resonances
  function say(s, o) {
    const n = floor(o.len * R), k = o.size || 1, a = V[o.v], b = V[o.v2 || o.v], src = wave(o.len, o.f, 'saw', s.rnd());
    let y0 = 0;
    for (let i = 0; i < n; i++) { y0 += 0.35 * (src[i] - y0); src[i] = y0 + (s.rnd() * 2 - 1) * (o.breath ?? 0.12); }
    const y = new Float32Array(n), e = o.e || hump(o.len, 0.6);
    [1, 0.65, 0.3].forEach((g, j) => { const z = filt(src, t => lerp(a[j], b[j], t / o.len / (o.morph || 1)) * k, [5, 8, 9][j], 'bp'); for (let i = 0; i < n; i++) y[i] += z[i] * g; });
    put(s, o.at || 0, shape(y, e, o.g || 1));
  }
  function room(s, mix = 0.2, tail = 0.8, dark = 0.35) {
    const N = s.d.length, M = s.wrap ? 2 * N : N, out = new Float32Array(M), x = i => s.d[i % N];
    for (const D of [1557, 1617, 1491, 1422, 1277, 1356]) {
      const b = new Float32Array(D); let j = 0, l = 0; const fb = pow(0.001, D / R / tail);
      for (let i = 0; i < M; i++) { const o = b[j]; l += (1 - dark) * (o - l); b[j] = x(i) + l * fb; out[i] += o / 6; j = (j + 1) % D; }
    }
    for (const D of [556, 441, 225]) { const b = new Float32Array(D); let j = 0; for (let i = 0; i < M; i++) { const o = b[j], v = out[i] + o * 0.5; out[i] = o - v * 0.5; b[j] = v; j = (j + 1) % D; } }
    for (let i = 0; i < N; i++) s.d[i] = s.d[i] * (1 - mix * 0.4) + out[M - N + i] * mix * 2;
  }
  // even out loudness (loudest 50 ms), then round off peaks
  function fin(s, lvl = 0.2) {
    const d = s.d, W = 2205; let top = 1e-9, e = 0;
    for (let i = 0; i < d.length; i++) { e += d[i] * d[i]; if (i >= W) e -= d[i - W] * d[i - W]; if (e > top) top = e; }
    const g = lvl / Math.sqrt(top / W), F = 260;
    for (let i = 0; i < d.length; i++) d[i] = tanh(d[i] * g * 1.05) * 0.95 * (s.wrap ? 1 : min(1, (d.length - 1 - i) / F));
    return d;
  }

  // ---- building blocks shared by several sounds
  const pipe = (f, k) => [[f, k, 1], [f * 2.76, k * 1.5, 0.6], [f * 5.4, k * 2.2, 0.35], [f * 8.93, k * 3.2, 0.16]];
  const metalStick = (s, at, g = 1, p = 1) => { hit(s, at, [[940 * p, 42, 0.8], [2380 * p, 50, 0.7], [3950 * p, 65, 0.4], [6100 * p, 90, 0.2]], g); nz(s, { at, len: 0.03, f: 4200, q: 0.6, e: ad(0.0005, 180), g: g * 1.1 }); };
  const woodStick = (s, at, g = 1, p = 1) => { hit(s, at, [[560 * p, 62, 1], [1290 * p, 80, 0.7], [2240 * p, 105, 0.45]], g); nz(s, { at, len: 0.025, f: 2300, q: 0.7, e: ad(0.0005, 200), g: g * 0.9 }); };
  const clap = (s, at, g = 1, f = 1500) => { for (const o of [0, 0.009, 0.019]) nz(s, { at: at + o, len: 0.09, f, q: 1.3, e: ad(0.001, o < 0.015 ? 170 : 48), g }); };
  const step = (s, at, g, soft) => { nz(s, { at, len: 0.09, f: glide(soft ? 900 : 1900, soft ? 260 : 700, 0.07), q: 0.7, e: ad(0.003, 55), g }); thud(s, at, 120, 65, 48, g * 0.45); };
  const crunch = (s, at, g) => { step(s, at, g * 0.8, true); for (let i = 0; i < 7; i++) nz(s, { at: at + s.r(0, 0.055), len: 0.012, f: s.r(2500, 6000), q: 1.5, e: ad(0.0005, 330), g: g * s.r(0.4, 1.1) }); };
  const peep = (s, at, len, f, g = 1, rate = 38) => {
    const a = t => gate(0.012, len, 0.05)(t) * (0.58 + 0.42 * sin(P * rate * t)), w = t => f * (0.94 + 0.06 * min(1, t / 0.035)) * (1 + 0.022 * sin(P * rate * t));
    osc(s, { at, len, f: w, e: a, g }); osc(s, { at, len, f: t => w(t) * 1.07, e: a, g: g * 0.45 }); osc(s, { at, len, f: t => w(t) * 2, e: a, g: g * 0.12 });
    nz(s, { at, len, f, q: 3, e: a, g: g * 0.5 });
  };
  const brass = (s, at, len, f, g = 1, o = {}) => { for (const c of [0.996, 1, 1.005]) osc(s, { at, len, f: t => f * c * (1 - 0.05 * exp(-t * 45)) * (o.bend ? o.bend(t) : 1), w: 'saw', lp: t => (o.bright || 2600) * (0.25 + 0.75 * min(1, t / 0.05)), e: gate(0.015, len, o.rel || 0.08), g: g / 3, ph: s.rnd() }); };
  const crowdSay = (s, n, o) => { for (let i = 0; i < n; i++) { const kid = s.rnd() < (o.kids ?? 0.3), f0 = kid ? s.r(230, 380) : s.r(105, 235), len = o.len * s.r(0.7, 1), up = o.up || 1.15; say(s, { at: s.r(0, o.late || 0.15), len, f: t => f0 * lerp(1, up, t / len * 1.6) * (1 + 0.012 * sin(P * 5.5 * t + i)), v: o.v, v2: o.v2, morph: 0.6, size: kid ? 1.2 : s.r(0.95, 1.08), breath: 0.3, e: o.e ? o.e(len) : hump(len, 0.7), g: s.r(0.4, 1) }); } };
  const babble = (s, len, n, g = 1) => { const vs = Object.keys(V); for (let i = 0; i < n; i++) { const f0 = s.r(100, 270); let t = s.r(0, 0.5); while (t < len) { const l = s.r(0.09, 0.26), f = f0 * s.r(0.88, 1.18); say(s, { at: t, len: l, f: x => f * (1 - 0.3 * x), v: vs[floor(s.rnd() * 7)], v2: vs[floor(s.rnd() * 7)], g: g * s.r(0.3, 1), breath: 0.2 }); t += l + (s.rnd() < 0.2 ? s.r(0.3, 1.1) : s.r(0, 0.06)); } } };
  const oof = (s, at, f, size, g = 1, len = 0.2) => { say(s, { at, len, f: t => f * (1.18 - 0.42 * t / len), v: 'uh', v2: 'oo', morph: 0.75, size, breath: 0.08, e: t => min(1, t / 0.012) * pow(max(0, 1 - t / len), 0.7), g }); nz(s, { at: at + len * 0.72, len: 0.09, f: 5200, q: 0.7, e: hump(0.09), g: g * 0.025 }); };
  const marimba = (s, at, m, g = 1, k = 9) => hit(s, at, [[hz(m), k, 1], [hz(m) * 3.93, k * 3, 0.28], [hz(m) * 9.5, k * 7, 0.09]], g);
  function pluck(s, at, m, len, g = 1, bright = 0.5) { const D = R / hz(m), n = floor(len * R), L = floor(D), b = new Float32Array(L), y = new Float32Array(n); let lp = 0; for (let i = 0; i < L; i++) { lp += bright * (s.rnd() * 2 - 1 - lp); b[i] = lp; } let j = 0, p = 0; for (let i = 0; i < n; i++) { const o = b[j]; b[j] = (o + p) * 0.498; p = o; y[i] = o * g * min(1, (n - i) / 600); j = (j + 1) % L; } put(s, at, y); }
  const bass = (s, at, m, len, g = 1) => osc(s, { at, len, f: hz(m), w: 'saw', lp: t => 180 + 900 * exp(-t * 14), q: 1.4, e: gate(0.005, len, 0.04), g });
  const kick = (s, at, g = 1) => { thud(s, at, 150, 48, 13, g); nz(s, { at, len: 0.01, f: 3000, e: ad(0.0005, 400), g: g * 0.3 }); };
  const snare = (s, at, g = 1) => { nz(s, { at, len: 0.16, f: 2600, q: 0.5, e: ad(0.001, 26), g: g * 0.8 }); hit(s, at, [[190, 28, 0.5], [330, 36, 0.3]], g); };
  const hat = (s, at, g = 1, k = 75) => nz(s, { at, len: 0.09, f: 7500, m: 'hp', e: ad(0.0008, k), g });
  const swish = (s, at, len, a, b, c, g = 1, q = 1.4) => nz(s, { at, len, f: t => t < len / 2 ? glide(a, b, len / 2)(t) : glide(b, c, len / 2)(t - len / 2), q, e: hump(len, 1.4), g });

  // ---- the sounds. [length, recipe, loudness, seed, loops]
  const X = {
    whistle: {
      now: [0.55, s => osc(s, { len: 0.55, f: t => 2900 + 90 * sin(P * 7 * t), e: t => gate(0.02, 0.55, 0.1)(t) * (0.65 + 0.35 * sin(P * 34 * t)), g: 0.45 }), 0],
      a: [0.8, s => { peep(s, 0, 0.55, 2750); room(s, 0.15, 0.5); }, 0.15],
      b: [0.75, s => { for (const [f, g] of [[2980, 1], [3230, 0.8], [3490, 0.6]]) osc(s, { len: 0.42, f: t => f * (1 - 0.06 * exp(-t * 60)), e: gate(0.006, 0.42, 0.03), g }); nz(s, { len: 0.42, f: 3300, q: 2, e: gate(0.006, 0.42, 0.03), g: 0.4 }); room(s, 0.18, 0.5); }, 0.15],
      c: [0.85, s => { peep(s, 0, 0.13, 2850, 1, 44); peep(s, 0.19, 0.4, 3050, 1, 44); room(s, 0.15, 0.5); }, 0.15]
    },
    horn: {
      now: [0.9, s => { for (const [m, g] of [[1, 1], [2, 0.6], [3, 0.4], [4, 0.25]]) osc(s, { len: 0.9, f: 150 * m, e: gate(0.03, 0.9, 0.2), g: g * 0.28 }); }, 0],
      a: [1.9, s => { for (const f of [233, 294, 349]) brass(s, 0, 1.25, f, 1, { bright: 3400 }); room(s, 0.3, 1.1); }, 0.25],
      b: [2.0, s => { for (const f of [98, 147, 196]) brass(s, 0, 1.4, f, 1, { bright: 1500, bend: t => (1 + 0.012 * sin(P * 6 * t) * min(1, t)) * (t > 1.1 ? 1 - 0.35 * (t - 1.1) : 1), rel: 0.2 }); room(s, 0.28, 1.2); }, 0.25],
      c: [2.0, s => { for (const [at, len, r] of [[0, 0.13, 1], [0.17, 0.13, 1], [0.34, 1, 4 / 3]]) for (const f of [220, 277, 330, 440]) brass(s, at, len, f * r, 0.8, { bright: 3000 }); room(s, 0.28, 1); }, 0.25]
    },
    whoosh: {
      now: [0.28, s => { let y = 0; for (let i = 0; i < s.d.length; i++) { const t = i / R; y += lerp(0.03, 0.3, t / 0.28) * (s.rnd() * 2 - 1 - y); s.d[i] = y * sin(Math.PI * t / 0.28); } }, 0],
      a: [0.26, s => { swish(s, 0, 0.25, 420, 2100, 700); swish(s, 0.03, 0.2, 1800, 5200, 2500, 0.35); }, 0.16],
      b: [0.32, s => { swish(s, 0, 0.2, 350, 3200, 1800); nz(s, { at: 0.13, len: 0.05, f: 3600, q: 0.7, e: ad(0.001, 85), g: 1.1 }); hit(s, 0.13, [[1100, 95, 0.5]], 0.6); }, 0.17],
      c: [0.3, s => { swish(s, 0, 0.27, 500, 2600, 1100); osc(s, { len: 0.24, f: glide(330, 1150, 0.22), w: 'tri', e: hump(0.24, 1.5), g: 0.16 }); }, 0.16]
    },
    crack: {
      now: [0.1, s => { let p = 0; for (let i = 0; i < s.d.length; i++) { const t = i / R, x = s.rnd() * 2 - 1; s.d[i] = (x - p) * 0.55 * exp(-t * 45) + sin(P * 1800 * t) * exp(-t * 60) * 0.3; p = x; } }, 0],
      a: [0.25, s => { metalStick(s, 0); hit(s, 0.004, [[420, 55, 0.5]]); room(s, 0.08, 0.25); }, 0.17],
      b: [0.22, s => { woodStick(s, 0); woodStick(s, 0.012, 0.5, 1.25); room(s, 0.07, 0.25); }, 0.18],
      c: [0.3, s => { metalStick(s, 0, 0.8, 0.9); woodStick(s, 0.002, 0.8); thud(s, 0, 330, 110, 26, 1); room(s, 0.1, 0.3); }, 0.2]
    },
    thump: {
      now: [0.25, s => { let y = 0; for (let i = 0; i < s.d.length; i++) { const t = i / R; y += 0.18 * (s.rnd() * 2 - 1 - y); s.d[i] = (y * 2.2 * exp(-t * 18) + sin(P * 70 * t) * exp(-t * 14)) * 0.8; } }, 0],
      a: [0.35, s => { thud(s, 0, 170, 62, 17); nz(s, { len: 0.16, f: glide(1100, 260, 0.1), m: 'lp', e: ad(0.002, 32), g: 1.7 }); }, 0.24],
      b: [0.3, s => { thud(s, 0, 300, 72, 20, 1.2); nz(s, { len: 0.05, f: 1700, q: 0.6, e: ad(0.0008, 90), g: 1 }); nz(s, { len: 0.12, f: 500, m: 'lp', e: ad(0.002, 35), g: 0.8 }); }, 0.27],
      c: [0.42, s => { thud(s, 0, 240, 70, 20, 1.1); nz(s, { len: 0.1, f: 700, m: 'lp', e: ad(0.002, 40), g: 0.8 }); osc(s, { at: 0.03, len: 0.36, f: t => 150 + 55 * t / 0.36 + 28 * sin(P * 15 * t), w: 'tri', e: ad(0.01, 13), g: 0.38 }); }, 0.24]
    },
    oops: {
      now: [0.22, s => { osc(s, { len: 0.09, f: 620, e: gate(0.008, 0.09, 0.02), g: 0.35 }); osc(s, { at: 0.11, len: 0.11, f: 390, e: gate(0.008, 0.11, 0.05), g: 0.35 }); }, 0],
      a: [0.5, s => { say(s, { len: 0.13, f: 330, v: 'uh', size: 1.18, e: gate(0.008, 0.13, 0.04) }); say(s, { at: 0.18, len: 0.26, f: t => 262 - 60 * t, v: 'oh', v2: 'oo', size: 1.18, e: gate(0.015, 0.26, 0.12) }); }, 0.17],
      b: [0.5, s => { for (const [at, len, f] of [[0, 0.14, 311], [0.17, 0.3, 247]]) osc(s, { at, len, f: t => f * (1 - 0.12 * t), w: 'saw', lp: t => 500 + 1500 * sin(Math.PI * min(1, t / len)), q: 3, e: gate(0.012, len, 0.07) }); }, 0.16],
      c: [0.45, s => { marimba(s, 0, 76, 1, 16); marimba(s, 0.11, 70, 1, 13); woodStick(s, 0, 0.12); }, 0.17]
    },
    ding: {
      now: [0.35, s => { for (const [f, g] of [[1320, 1], [1980, 0.6]]) osc(s, { len: 0.35, f, e: t => exp(-t * 11), g: g * 0.45 }); }, 0],
      a: [0.8, s => { metalStick(s, 0, 0.45); hit(s, 0.01, [[1568, 7, 1], [3136, 10, 0.4], [4240, 14, 0.25], [6590, 20, 0.1]]); room(s, 0.12, 0.6); }, 0.15],
      b: [0.7, s => { hit(s, 0, [[1175, 22, 1], [2350, 26, 0.35]]); hit(s, 0.075, [[1760, 7, 1], [3520, 11, 0.35], [5290, 16, 0.12]]); }, 0.15],
      c: [0.8, s => { woodStick(s, 0, 0.8); [79, 83, 86, 91].forEach((m, i) => hit(s, 0.03 + i * 0.045, [[hz(m), 11, 0.8], [hz(m) * 2.76, 20, 0.25]])); room(s, 0.12, 0.5); }, 0.15]
    },
    tap: {
      now: [0.08, s => { for (const [f, g] of [[520, 1], [780, 0.6]]) osc(s, { len: 0.08, f, e: t => exp(-t * 50), g: g * 0.35 }); }, 0],
      a: [0.12, s => metalStick(s, 0, 0.7, 1.25), 0.1],
      b: [0.12, s => { hit(s, 0, [[480, 70, 1], [1130, 95, 0.5]]); nz(s, { len: 0.015, f: 1800, e: ad(0.0005, 260), g: 0.6 }); }, 0.12],
      c: [0.14, s => { osc(s, { len: 0.12, f: glide(420, 640, 0.05), e: ad(0.002, 48) }); woodStick(s, 0, 0.35, 1.2); }, 0.12]
    },
    catch: {
      a: [0.2, s => { nz(s, { len: 0.06, f: glide(900, 4200, 0.05), q: 1.6, e: hump(0.06, 0.8), g: 1 }); thud(s, 0.05, 340, 170, 42, 0.8); nz(s, { at: 0.05, len: 0.05, f: 1300, e: ad(0.001, 75), g: 0.7 }); }, 0.18],
      b: [0.18, s => { nz(s, { len: 0.03, f: 2600, q: 0.8, e: ad(0.0008, 120), g: 1.2 }); thud(s, 0, 420, 150, 34, 1); }, 0.2],
      c: [0.3, s => { thud(s, 0, 300, 160, 40, 0.8); nz(s, { len: 0.07, f: glide(3500, 1500, 0.06), q: 1.2, e: ad(0.002, 50) }); for (const [t, g] of [[0.07, 0.4], [0.115, 0.28], [0.15, 0.16]]) { woodStick(s, t, g, 1.5); nz(s, { at: t, len: 0.02, f: 2400, e: ad(0.001, 180), g }); } }, 0.18]
    },
    scoop: {
      a: [0.36, s => { nz(s, { len: 0.2, f: glide(1100, 2600, 0.18), q: 0.9, e: t => hump(0.2, 0.9)(t) * (0.6 + 0.4 * sin(P * 62 * t)), g: 0.75 }); nz(s, { at: 0.17, len: 0.05, f: glide(1500, 4300, 0.04), q: 1.6, e: hump(0.05) }); thud(s, 0.21, 330, 165, 42, 0.8); }, 0.17],
      b: [0.3, s => { for (let i = 0; i < 14; i++) nz(s, { at: s.r(0, 0.13), len: 0.02, f: s.r(1800, 5200), q: 1.4, e: ad(0.001, 210), g: s.r(0.4, 1) }); nz(s, { len: 0.16, f: 750, e: hump(0.16), g: 0.8 }); metalStick(s, 0.02, 0.22); thud(s, 0.16, 380, 150, 36, 1); }, 0.18],
      c: [0.36, s => { nz(s, { len: 0.17, f: glide(900, 2800, 0.15), q: 1, e: hump(0.17), g: 0.7 }); osc(s, { at: 0.13, len: 0.17, f: glide(260, 780, 0.13), w: 'tri', e: hump(0.17, 0.7), g: 0.45 }); nz(s, { at: 0.27, len: 0.04, f: 2500, e: ad(0.001, 110), g: 0.7 }); }, 0.17]
    },
    post: {
      a: [1.3, s => { hit(s, 0, pipe(830, 5)); hit(s, 0, [[837, 6, 0.5]]); nz(s, { len: 0.02, f: 5000, e: ad(0.0005, 230), g: 0.8 }); room(s, 0.15, 0.8); }, 0.16],
      b: [1.5, s => { hit(s, 0, pipe(415, 4.5)); hit(s, 0, [[421, 5, 0.6], [1690, 11, 0.4]]); thud(s, 0, 210, 90, 20, 0.7); nz(s, { len: 0.03, f: 3500, e: ad(0.0005, 160), g: 1 }); room(s, 0.18, 0.9); }, 0.2],
      c: [1.2, s => { hit(s, 0, pipe(700, 5.5), 1, t => 1 + 0.05 * sin(P * 11 * t) * exp(-t * 2.5)); metalStick(s, 0, 0.5); room(s, 0.12, 0.6); }, 0.17]
    },
    net: {
      a: [0.5, s => { nz(s, { len: 0.42, f: glide(5200, 1900, 0.35), q: 0.9, e: t => ad(0.018, 9)(t) * (0.75 + 0.25 * sin(P * 27 * t)) }); }, 0.15],
      b: [0.6, s => { nz(s, { len: 0.04, f: 2300, q: 0.7, e: ad(0.0008, 95), g: 1.4 }); thud(s, 0, 260, 120, 34, 0.8); nz(s, { at: 0.03, len: 0.5, f: glide(3800, 1500, 0.4), q: 1.1, e: t => exp(-t * 7) * pow(0.5 + 0.5 * sin(P * 17 * t), 2), g: 0.8 }); }, 0.18],
      c: [0.65, s => { nz(s, { len: 0.3, f: glide(900, 240, 0.25), m: 'lp', e: hump(0.3, 0.8), g: 1.6 }); thud(s, 0.05, 180, 75, 16, 0.8); nz(s, { at: 0.03, len: 0.55, f: glide(4600, 1700, 0.5), e: ad(0.03, 8), g: 0.7 }); }, 0.19]
    },
    murmur: {
      a: [6, s => { babble(s, 6, 16); nz(s, { len: 6, f: 420, q: 0.5, e: 1, g: 0.25 }); room(s, 0.6, 1); }, 0.075, 3, 1],
      b: [6, s => { babble(s, 6, 6); for (const t of [1.4, 1.72, 2.05, 4.6]) clap(s, t, 0.5); room(s, 0.3, 0.5); }, 0.085, 5, 1],
      c: [6, s => { babble(s, 6, 20, 0.7); nz(s, { len: 6, f: 480, q: 0.45, e: t => 1 + 0.2 * sin(P * t / 3), g: 1.1 }); nz(s, { len: 6, f: 1100, q: 0.6, e: t => 1 + 0.3 * sin(P * t / 2), g: 0.5 }); room(s, 0.8, 1.9); }, 0.08, 9, 1]
    },
    swell: {
      a: [2.0, s => { crowdSay(s, 22, { len: 1.6, v: 'oo', v2: 'oh', up: 1.35, e: l => t => pow(min(1, t / (l * 0.75)), 1.6) * max(0, min(1, (l - t) / 0.3)) }); room(s, 0.4, 0.9); }, 0.15, 4],
      b: [1.1, s => { nz(s, { len: 0.35, f: glide(900, 2300, 0.3), q: 0.8, e: hump(0.35, 1.4), g: 0.35 }); crowdSay(s, 16, { len: 0.7, late: 0.1, v: 'oh', v2: 'oo', up: 0.85, e: l => t => ad(0.06, 3)(t) * max(0, min(1, (l - t) / 0.2)) }); room(s, 0.35, 0.7); }, 0.15, 6],
      c: [2.0, s => { let t = 0, d = 0.15; while (t < 1.6) { const g = 0.25 + 0.75 * t / 1.6; for (let i = 0; i < 3; i++) { const a = t + s.r(0, 0.02); thud(s, a, 190, 85, 26, g * 0.6); hit(s, a, [[s.r(230, 300), 40, 0.4], [s.r(520, 640), 60, 0.2]], g); } t += d; d = max(0.06, d * 0.93); } crowdSay(s, 10, { len: 1.6, v: 'oo', v2: 'ah', up: 1.3, e: l => t => 0.5 * pow(min(1, t / l * 1.2), 2) * max(0, min(1, (l - t) / 0.2)) }); room(s, 0.25, 0.6); }, 0.17, 8]
    },
    roar: {
      a: [3.4, s => { crowdSay(s, 30, { len: 2.8, late: 0.25, v: 'eh', v2: 'ah', up: 1.12, e: l => t => min(1, t / 0.12) * pow(max(0, 1 - t / l), 0.8) }); nz(s, { len: 3.2, f: 1100, q: 0.5, e: t => min(1, t / 0.15) * exp(-t * 1.1), g: 0.8 }); for (let i = 0; i < 70; i++) clap(s, s.r(0.3, 2.9), s.r(0.1, 0.35), s.r(1100, 2100)); room(s, 0.4, 1.1); }, 0.2, 3],
      b: [2.8, s => { crowdSay(s, 9, { len: 1.3, late: 0.12, kids: 0.6, v: 'ee', v2: 'eh', up: 1.25, e: l => t => min(1, t / 0.05) * pow(max(0, 1 - t / l), 0.6) }); for (let p = 0; p < 6; p++) { let t = s.r(0.3, 0.5); const d = s.r(0.17, 0.24); while (t < 2.4) { clap(s, t, 0.55 * (1 - t / 3), 1200 + p * 160); t += d * s.r(0.93, 1.07); } } osc(s, { at: 0.55, len: 0.5, f: t => t < 0.2 ? glide(1500, 2500, 0.2)(t) : glide(2500, 1300, 0.3)(t - 0.2), e: hump(0.5, 0.6), g: 0.14 }); room(s, 0.25, 0.6); }, 0.19, 5],
      c: [4, s => { crowdSay(s, 34, { len: 3.6, late: 0.3, v: 'oh', v2: 'ah', up: 1.2, e: l => t => min(1, t / 0.2) * pow(max(0, 1 - t / l), 0.6) }); nz(s, { len: 3.9, f: t => 700 + 700 * min(1, t / 0.4), q: 0.4, e: t => min(1, t / 0.25) * exp(-t * 0.75), g: 2 }); thud(s, 0, 110, 45, 5, 1.6); room(s, 0.7, 2); }, 0.23, 7]
    },
    steps: {
      a: [1.5, s => [0, 1, 2, 3].forEach(i => step(s, i * 0.34, i % 2 ? 0.85 : 1, true)), 0.1],
      b: [1.5, s => [0, 1, 2, 3].forEach(i => crunch(s, i * 0.34, i % 2 ? 0.85 : 1)), 0.1],
      c: [1.5, s => [0, 1, 2, 3].forEach(i => { step(s, i * 0.34, 0.6, true); osc(s, { at: i * 0.34, len: 0.07, f: glide(i % 2 ? 330 : 270, i % 2 ? 210 : 175, 0.05), w: 'tri', e: ad(0.002, 60), g: 0.5 }); }), 0.1]
    },
    sprint: {
      a: [1.5, s => { for (let i = 0; i < 8; i++) crunch(s, i * 0.175, i % 2 ? 0.8 : 1); }, 0.13],
      b: [1.5, s => { for (let i = 0; i < 8; i++) step(s, i * 0.175, i % 2 ? 0.8 : 1, false); nz(s, { len: 1.5, f: t => 600 + 500 * t, q: 0.8, e: t => hump(1.5, 0.6)(t) * (0.7 + 0.3 * sin(P * 5.7 * t)), g: 0.45 }); }, 0.13],
      c: [1.5, s => { for (let i = 0; i < 13; i++) { step(s, i * 0.108, 0.6, true); osc(s, { at: i * 0.108, len: 0.06, f: glide((i % 2 ? 400 : 320) * (1 + i * 0.025), 210, 0.045), w: 'tri', e: ad(0.002, 70), g: 0.5 }); } }, 0.13]
    },
    dodge: {
      a: [0.4, s => { crunch(s, 0, 1.2); nz(s, { at: 0.01, len: 0.12, f: glide(2600, 1100, 0.1), q: 0.8, e: hump(0.12), g: 0.6 }); swish(s, 0.09, 0.27, 400, 1900, 700, 0.9); }, 0.16],
      b: [0.32, s => { swish(s, 0, 0.13, 700, 2400, 1200); swish(s, 0.11, 0.18, 500, 3300, 900, 1.1); step(s, 0.1, 0.8, true); }, 0.16],
      c: [0.34, s => { swish(s, 0, 0.27, 500, 2400, 900, 0.8); osc(s, { len: 0.25, f: t => t < 0.12 ? glide(420, 1000, 0.12)(t) : glide(1000, 540, 0.13)(t - 0.12), w: 'tri', e: hump(0.25, 1.1), g: 0.3 }); step(s, 0, 0.7, true); }, 0.16]
    },
    grunt: {
      a: [0.32, s => oof(s, 0, 125, 1, 1, 0.21), 0.18],
      b: [0.28, s => oof(s, 0, 235, 1.22, 1, 0.17), 0.17],
      c: [0.26, s => { nz(s, { len: 0.05, f: 1500, q: 0.7, e: hump(0.05), g: 0.25 }); say(s, { at: 0.025, len: 0.15, f: t => 170 + 150 * t, v: 'uh', size: 1.12, e: gate(0.01, 0.15, 0.03) }); nz(s, { at: 0.18, len: 0.02, f: 1100, e: ad(0.001, 190), g: 0.3 }); }, 0.17]
    },
    knock: {
      a: [0.75, s => { thud(s, 0, 180, 58, 13, 1.2); nz(s, { len: 0.12, f: 600, m: 'lp', e: ad(0.002, 30), g: 1 }); nz(s, { at: 0.07, len: 0.6, f: glide(2100, 700, 0.5), q: 0.7, e: t => ad(0.04, 7)(t) * (0.7 + 0.3 * s.rnd()), g: 0.6 }); }, 0.24],
      b: [0.65, s => { for (const [t, g] of [[0, 1], [0.21, 0.5], [0.34, 0.24]]) { thud(s, t, 210, 64, 19, 1.2 * g); nz(s, { at: t, len: 0.1, f: 900, m: 'lp', e: ad(0.002, 36), g }); } oof(s, 0.05, 220, 1.2, 0.8, 0.16); }, 0.24],
      c: [0.85, s => { osc(s, { len: 0.27, f: glide(1250, 420, 0.27), e: hump(0.27, 0.5), g: 0.28 }); thud(s, 0.28, 260, 60, 15, 1.2); nz(s, { at: 0.28, len: 0.1, f: 1000, m: 'lp', e: ad(0.002, 34), g: 1 }); thud(s, 0.5, 190, 80, 24, 0.45); }, 0.23]
    },
    clatter: {
      a: [0.85, s => { [0, 0.15, 0.255, 0.33, 0.385, 0.425, 0.455].forEach((t, i) => metalStick(s, t, pow(0.76, i), s.r(0.82, 1.2))); step(s, 0, 0.7, true); room(s, 0.08, 0.3); }, 0.15],
      b: [0.8, s => { [0, 0.17, 0.28, 0.35, 0.4].forEach((t, i) => woodStick(s, t, pow(0.7, i), s.r(0.82, 1.15))); step(s, 0, 1, true); }, 0.16],
      c: [1, s => { let t = 0, d = 0.2; for (let i = 0; i < 9; i++) { metalStick(s, t, 0.8 * pow(0.8, i), 0.8 + i * 0.07); hit(s, t, [[hz(62 + i * 2), 24, 0.5]], pow(0.8, i)); t += d; d *= 0.76; } room(s, 0.08, 0.3); }, 0.15]
    },
    windup: {
      a: [1.2, s => { nz(s, { len: 1.2, f: glide(260, 2300, 1.15), q: 1.8, e: t => pow(t / 1.2, 1.3) * min(1, (1.2 - t) / 0.02) }); }, 0.15],
      b: [1.2, s => { let t = 0, d = 0.11; while (t < 1.12) { hit(s, t, [[300 + 520 * t, 95, 0.7], [820 + 900 * t, 130, 0.4]], 0.3 + 0.6 * t); t += d; d = max(0.022, d * 0.92); } nz(s, { len: 1.2, f: glide(300, 1300, 1.15), q: 2, e: t => pow(t / 1.2, 1.5) * min(1, (1.2 - t) / 0.02), g: 0.8 }); }, 0.16],
      c: [1.2, s => { osc(s, { len: 1.2, f: glide(150, 620, 1.15), w: 'tri', e: t => pow(t / 1.2, 0.9) * (0.65 + 0.35 * sin(P * (6 * t + 7 * t * t))) * min(1, (1.2 - t) / 0.02), g: 0.8 }); nz(s, { len: 1.2, f: glide(400, 2600, 1.15), q: 1.5, e: t => pow(t / 1.2, 1.8) * min(1, (1.2 - t) / 0.02), g: 0.7 }); }, 0.15]
    },
    click: {
      a: [0.75, s => { woodStick(s, 0, 0.5, 1.5); woodStick(s, 0.18, 0.5, 1.5); woodStick(s, 0.45, 0.9, 1.1); woodStick(s, 0.52, 1, 1.5); }, 0.11],
      b: [0.95, s => { metalStick(s, 0, 0.35, 1.3); metalStick(s, 0.18, 0.35, 1.3); metalStick(s, 0.45, 0.4, 1.1); marimba(s, 0.45, 79, 0.8); marimba(s, 0.53, 84, 0.8); }, 0.12],
      c: [0.8, s => { for (const t of [0, 0.18]) osc(s, { at: t, len: 0.05, f: glide(500, 850, 0.04), e: hump(0.05), g: 0.6 }); osc(s, { at: 0.45, len: 0.06, f: glide(420, 800, 0.05), e: hump(0.06) }); osc(s, { at: 0.52, len: 0.12, f: glide(700, 1250, 0.06), e: ad(0.004, 28) }); }, 0.12]
    },
    count: {
      a: [2.3, s => { for (let i = 0; i < 3; i++) osc(s, { at: i * 0.5, len: 0.14, f: 660, w: 'tri', e: gate(0.004, 0.14, 0.05), g: 0.8 }); osc(s, { at: 1.5, len: 0.5, f: 1320, w: 'tri', e: gate(0.004, 0.5, 0.25), g: 0.8 }); }, 0.14],
      b: [2.4, s => { for (let i = 0; i < 3; i++) { woodStick(s, i * 0.5, 1); woodStick(s, i * 0.5 + 0.012, 0.5, 1.3); } peep(s, 1.5, 0.45, 2850, 0.35); room(s, 0.12, 0.5); }, 0.15],
      c: [2.5, s => { [67, 67, 67].forEach((m, i) => { marimba(s, i * 0.5, m); kick(s, i * 0.5, 0.6); }); for (const m of [72, 76, 79, 84]) marimba(s, 1.5, m, 0.7, 5); clap(s, 1.5, 0.6); kick(s, 1.5, 0.8); room(s, 0.12, 0.6); }, 0.19]
    },
    buzzer: {
      a: [1.9, s => { for (const [f, g] of [[196, 1], [247, 0.8], [392, 0.4]]) osc(s, { len: 1.3, f, w: 'sq', lp: 2300, e: gate(0.006, 1.3, 0.03), g }); room(s, 0.35, 1.1); }, 0.2],
      b: [2.3, s => { for (const [at, len] of [[0, 0.22], [0.3, 0.22], [0.6, 1.1]]) for (const f of [311, 370, 466]) brass(s, at, len, f, 1, { bright: 3600 }); room(s, 0.3, 1.1); }, 0.22],
      c: [1.8, s => { osc(s, { len: 1.2, f: t => 185 * (t > 0.8 ? 1 - 0.5 * (t - 0.8) : 1) * (1 + 0.02 * sin(P * 9 * t)), w: 'sq', lp: t => 900 + 700 * sin(P * 4 * t), q: 2, e: gate(0.01, 1.2, 0.12) }); hit(s, 1.27, pipe(520, 7), 0.6); room(s, 0.2, 0.7); }, 0.2]
    },
    music: {
      a: [16 * 60 / 116 * 2, s => { // bouncy marimba in G
        const b = 60 / 116, ch = [[55, 59, 62], [52, 55, 59], [48, 52, 55], [50, 54, 57]], tune = [74, 0, 71, 74, 0, 79, 0, 76, 74, 0, 71, 0, 67, 69, 71, 0, 72, 0, 76, 72, 0, 79, 0, 76, 74, 0, 78, 0, 81, 0, 78, 0];
        for (let bar = 0; bar < 8; bar++) { const c = ch[bar % 4], t = bar * 4 * b; bass(s, t, c[0] - 12, b * 0.8, 0.7); bass(s, t + 1.5 * b, c[0] - 12, b * 0.4, 0.6); bass(s, t + 2 * b, c[2] - 24, b * 0.8, 0.7); for (const o of [0.5, 1.5, 2.5, 3.5]) for (const m of c) pluck(s, t + o * b, m + 12, 0.25, 0.4, 0.5); kick(s, t, 0.7); kick(s, t + 2 * b, 0.7); clap(s, t + b, 0.45); clap(s, t + 3 * b, 0.45); for (let i = 0; i < 8; i++) hat(s, t + i * b / 2, i % 2 ? 0.16 : 0.08); }
        for (let r = 0; r < 2; r++) tune.forEach((m, i) => m && marimba(s, (r * 32 + i) * b / 2, m + (r && i > 27 ? 5 : 0), 0.55, 7)); room(s, 0.12, 0.6); }, 0.15, 2, 1],
      b: [16 * 60 / 124 * 2, s => { // drumline and brass stabs in E minor
        const b = 60 / 124, q = b / 4, roots = [40, 40, 43, 45], line = [1, 0, 0.35, 0.35, 0.8, 0, 0.35, 0.8, 0.35, 0.35, 0.8, 0, 0.9, 0.35, 0.8, 0.35];
        for (let bar = 0; bar < 8; bar++) { const t = bar * 4 * b, r = roots[bar % 4]; line.forEach((g, i) => g && snare(s, t + i * q, g * 0.4)); for (const o of [0, 0.75, 1.5, 2, 3.5]) { kick(s, t + o * b, 0.9); bass(s, t + o * b, r, b * 0.4, 0.7); } clap(s, t + b, 0.7); clap(s, t + 3 * b, 0.7); if (bar % 2) for (const [o, l] of [[0, 0.3], [0.75, 0.3], [1.5, 0.9]]) for (const m of [24, 31, 36]) brass(s, t + o * b, l * b, hz(r + m), 0.35, { bright: 2400 }); if (bar > 3) for (let i = 0; i < 4; i++) marimba(s, t + (2.5 + i * 0.25) * b, r + 36 + [0, 3, 5, 7][i], 0.35, 10); }
        room(s, 0.15, 0.7); }, 0.16, 3, 1],
      c: [16 * 60 / 100 * 2, s => { // easy strummed groove in D
        const b = 60 / 100, ch = [[50, 57, 62, 66], [47, 54, 62, 66], [43, 55, 59, 62], [45, 52, 57, 61]], tune = [[0, 78], [1.5, 76], [2, 74], [3, 69], [4, 71], [5.5, 74], [6, 78], [8, 79], [9.5, 78], [10, 74], [11, 71], [12, 73], [13.5, 76], [14, 69]];
        for (let bar = 0; bar < 8; bar++) { const t = bar * 4 * b, c = ch[bar % 4]; for (const [o, g] of [[0, 1], [1, 0.6], [1.5, 0.5], [2.5, 0.7], [3, 0.6], [3.5, 0.5]]) c.forEach((m, i) => pluck(s, t + o * b + i * 0.011, m + 12, 0.85, 0.5 * g, 0.35)); bass(s, t, c[0] - 12, b * 1.4, 0.55); bass(s, t + 2.5 * b, c[0] - 12, b, 0.5); kick(s, t, 0.6); kick(s, t + 2.5 * b, 0.55); woodStick(s, t + b, 0.45, 0.9); woodStick(s, t + 3 * b, 0.45, 0.9); for (let i = 0; i < 8; i++) hat(s, t + (i + (i % 2 ? 0.08 : 0)) * b / 2, i % 2 ? 0.14 : 0.07, 110); }
        for (let r = 0; r < 2; r++) for (const [o, m] of tune) { osc(s, { at: (r * 16 + o) * b, len: b * 0.95, f: t => hz(m) * (1 + 0.006 * sin(P * 5 * t)), e: gate(0.03, b * 0.95, 0.15), g: 0.24 }); }
        room(s, 0.18, 0.8); }, 0.14, 4, 1]
    }
  };
  // ---- round two
  const cut = (s, f, m = 'lp', q = 0.7) => { s.d.set(filt(s.d, f, q, m)); };
  const jitter = (s, len, rate, amt) => { const a = Array.from({ length: Math.ceil(len * rate) + 3 }, () => s.r(-amt, amt)); return t => { const x = t * rate, i = floor(x), k = x - i; return a[i] + (a[i + 1] - a[i]) * k * k * (3 - 2 * k); }; };
  // a blown whistle: uneven pea trill, breath, and a scoop into the note
  const blow = (s, at, len, f, o = {}) => {
    const j = jitter(s, len, 19, 1), r = o.rate || 31, ph = t => P * (r * t + 0.22 * j(t)), depth = o.depth ?? 0.4;
    const w = t => f * (1 - 0.09 * exp(-t * 55) - (t > len - 0.05 ? 0.05 * (t - len + 0.05) / 0.05 : 0)) * (1 + 0.014 * sin(ph(t)) + 0.003 * j(t));
    const e = t => gate(0.014, len, 0.055)(t) * (1 - depth * (0.5 + 0.5 * sin(ph(t) + 1))) * (1 + 0.1 * j(t));
    osc(s, { at, len, f: w, e }); osc(s, { at, len, f: t => w(t) * 1.045, e, g: 0.35 }); osc(s, { at, len, f: t => w(t) * 2.01, e, g: 0.1 }); osc(s, { at, len, f: t => w(t) * 3.02, e, g: 0.04 });
    nz(s, { at, len, f: f * 1.1, q: 1.2, e, g: 0.45 }); nz(s, { at, len: 0.04, f: 4500, e: hump(0.04), g: 0.35 });
  };
  const airhorn = (s, at, len, f, bright = 3000) => { const j = jitter(s, len, 40, 1), w = c => t => f * c * (1 - 0.12 * exp(-t * 40)) * (1 + 0.003 * j(t)) * (t > len - 0.06 ? 1 - 1.2 * (t - len + 0.06) : 1), e = gate(0.012, len, 0.06); for (const [c, g] of [[1, 1], [1.006, 0.7], [1.26, 0.55]]) osc(s, { at, len, f: w(c), w: 'saw', lp: bright, q: 1.2, e, g }); osc(s, { at, len, f: w(2), w: 'sq', lp: bright, e, g: 0.25 }); nz(s, { at, len, f: 2600, q: 0.6, e, g: 0.25 }); };
  const grass = (s, at, len, n, g, lo = 1400, hi = 4200) => { for (let i = 0; i < n; i++) { const u = s.rnd(), l = s.r(0.012, 0.035); nz(s, { at: at + u * len, len: l, f: s.r(lo, hi), q: 1.1, e: hump(l), g: g * s.r(0.3, 1) * (0.4 + sin(Math.PI * u)) }); } };
  const pocket = (s, at, g = 1, f = 210) => { osc(s, { at, len: 0.13, f: t => f * (0.62 + 0.38 * exp(-t * 45)), e: ad(0.006, 36), g: g * 0.8 }); nz(s, { at, len: 0.09, f: glide(1100, 420, 0.07), m: 'lp', e: ad(0.006, 45), g: g * 0.9 }); };
  const turf = (s, at, g, f = 700) => { nz(s, { at, len: 0.11, f: glide(f, f * 0.45, 0.09), m: 'lp', e: ad(0.012, 42), g }); nz(s, { at: at + 0.008, len: 0.07, f: f * 3.2, q: 0.7, e: hump(0.07, 1.5), g: g * 0.22 }); };
  const run = (n, d, fn) => s => { for (let i = 0; i < n; i++) fn(s, i * d + s.r(0, 0.008), (i % 2 ? 0.82 : 1) * s.r(0.88, 1.05), i); };
  // light voices: pure and breathy, few of them
  const ooh = (s, n, len, o = {}) => { for (let i = 0; i < n; i++) { const f0 = (o.f || [196, 220, 247, 294, 330, 370])[i % 6] * s.r(0.97, 1.03), l = len * s.r(0.85, 1), j = jitter(s, l, 6, 1), e = t => pow(max(0, sin(Math.PI * pow(min(1, t / l), o.skew || 0.8))), 1.1); say(s, { at: s.r(0, o.late || 0.12), len: l, f: t => f0 * (1 + (o.rise ?? 0.14) * sin(Math.PI * min(1, t / l) * (o.turn || 0.75))) * (1 + 0.008 * j(t)), v: 'oo', v2: o.v2 || 'oo', size: 1.12, breath: 0.22, e, g: s.r(0.5, 1) }); } };
  const woo = (s, at, len, f, g) => say(s, { at, len, f: t => f * (1 + 0.45 * sin(Math.PI * min(1, t / len * 0.8))), v: 'oo', v2: 'oh', size: 1.15, breath: 0.12, e: t => min(1, t / 0.05) * pow(max(0, 1 - t / len), 0.6), g });
  const applause = (s, at, len, people, g) => { for (let p = 0; p < people; p++) { let t = at + s.r(0, 0.35); const d = s.r(0.19, 0.27), f = s.r(950, 1900), v = s.r(0.4, 1); while (t < at + len) { const k = (t - at) / len; clap(s, t, g * v * min(1, 4 * k + 0.3) * pow(1 - k, 0.7), f); t += d * s.r(0.92, 1.1); } } };
  const chord = (s, at, m, len, g = 1, o = {}) => { const n = floor(len * R), x = new Float32Array(n); for (const [i, c] of [[0, 1.002], [0, 0.997], [7, 1.001], [12, 0.999]]) { const y = wave(len, hz(m + i) * c, 'saw', s.rnd()); for (let k = 0; k < n; k++) x[k] += y[k] * 0.4; } for (let k = 0; k < n; k++) x[k] = tanh(x[k] * (o.drive || 3)); const y = filt(filt(x, t => (o.mute ? 500 + 1900 * exp(-t * 28) : o.lp || 3000), 0.9), 95, 0.7, 'hp'); put(s, at, shape(y, o.mute ? t => ad(0.003, 15)(t) * min(1, (len - t) / 0.01) : gate(0.004, len, 0.03), g)); };
  const sub = (s, at, m, len, g = 1) => { const y = wave(len, t => hz(m) * (1 + 1.2 * exp(-t * 45))); for (let i = 0; i < y.length; i++) y[i] = tanh(y[i] * 2.2); put(s, at, shape(y, t => gate(0.003, len, 0.05)(t) * exp(-t * 2), g)); };
  const lead = (s, at, m, len, g = 1, o = {}) => { for (const c of [0.994, 1, 1.006]) osc(s, { at, len, f: hz(m) * c, w: o.w || 'saw', lp: t => (o.lp || 2600) * (0.4 + 0.6 * exp(-t * 9)), q: 1.3, ph: s.rnd(), e: gate(0.004, len, min(0.05, len / 2)), g: g / 3 }); };
  const bigSnare = (s, at, g = 1) => { snare(s, at, g); clap(s, at, g * 0.6, 1700); thud(s, at, 280, 170, 26, g * 0.6); };
  const crash = (s, at, g = 1) => nz(s, { at, len: 1.4, f: 5200, m: 'hp', e: ad(0.001, 3.2), g });

  Object.assign(X.whistle, {
    d: [0.75, s => { blow(s, 0, 0.5, 2650); room(s, 0.07, 0.35); }, 0.14, 3],
    e: [0.75, s => { blow(s, 0, 0.12, 2700, { rate: 36 }); blow(s, 0.2, 0.3, 2700, { rate: 36 }); room(s, 0.07, 0.35); }, 0.14, 4],
    f: [0.85, s => { blow(s, 0, 0.55, 2350, { rate: 25, depth: 0.55 }); room(s, 0.14, 0.6); }, 0.14, 5]
  });
  Object.assign(X.horn, {
    d: [1.4, s => { airhorn(s, 0, 1.05, 415); room(s, 0.1, 0.5); }, 0.2, 3],
    e: [1.7, s => { airhorn(s, 0, 1.3, 311, 2400); room(s, 0.2, 0.9); }, 0.21, 4],
    f: [1.6, s => { airhorn(s, 0, 0.2, 415); airhorn(s, 0.29, 0.95, 415); room(s, 0.1, 0.5); }, 0.2, 5]
  });
  const air = (s, at, len, f, g = 1, peak = 0.6) => { const e = t => { const k = t / len; return k < peak ? pow(k / peak, 2.2) : pow(max(0, (1 - k) / (1 - peak)), 1.5); }, w = m => t => f * m * (0.45 + 0.75 * e(t)); nz(s, { at, len, f: w(1), q: 1.1, e, g }); nz(s, { at, len, f: w(2.7), q: 2, e, g: g * 0.4 }); nz(s, { at, len, f: w(0.4), q: 0.8, e, g: g * 0.7 }); };
  Object.assign(X.whoosh, {
    d: [0.3, s => air(s, 0, 0.26, 1250), 0.14, 3],
    e: [0.36, s => { air(s, 0, 0.3, 800, 1.1, 0.5); nz(s, { at: 0.15, len: 0.08, f: 1500, q: 0.7, e: ad(0.002, 50), g: 0.55 }); thud(s, 0.15, 190, 95, 32, 0.35); }, 0.17, 4],
    f: [0.3, s => { air(s, 0, 0.24, 1700, 0.8, 0.65); nz(s, { len: 0.24, f: t => 1150 + 900 * sin(Math.PI * t / 0.24), q: 14, e: hump(0.24, 2), g: 1.3 }); }, 0.14, 5],
    g: [0.24, s => { air(s, 0, 0.11, 1400, 0.45, 0.7); air(s, 0.07, 0.16, 2100, 1, 0.35); }, 0.15, 6]
  });
  const mix = (m, k) => s => { metalStick(s, 0, 1 - 0.2 * k, 1 - 0.1 * k); hit(s, 0.004, [[420, 55, 0.5 * (1 - k)]]); woodStick(s, 0.002, 0.8 * k); thud(s, 0, 330, 110, 28, 0.9 * k); room(s, 0.08, 0.28); };
  Object.assign(X.crack, { d: [0.27, mix(0, 0.25), 0.17], e: [0.28, mix(0, 0.45), 0.18], f: [0.29, mix(0, 0.65), 0.19] });
  const chime = p => s => { hit(s, 0, [[1175 * p, 22, 1], [2350 * p, 26, 0.3]]); hit(s, 0.075, [[1760 * p, 7, 1], [3520 * p, 11, 0.3], [5290 * p, 16, 0.09]]); };
  Object.assign(X.ding, { d: [0.7, chime(0.794), 0.15], e: [0.7, chime(0.667), 0.155], f: [0.75, chime(0.5), 0.16] });
  Object.assign(X.tap, { d: [0.14, s => metalStick(s, 0, 0.7, 1), 0.1], e: [0.15, s => metalStick(s, 0, 0.7, 0.8), 0.105], f: [0.16, s => { metalStick(s, 0, 0.6, 0.62); woodStick(s, 0, 0.2, 0.8); }, 0.11] });
  const wah = (o) => s => { for (const [at, len, f] of [[0, 0.15, 311], [0.18, 0.31, 247]]) osc(s, { at, len, f: t => f * (o.p || 1) * (1 - 0.1 * t), w: o.w || 'saw', lp: t => 350 + o.b * sin(Math.PI * min(1, t / len)), q: 1.6, e: t => gate(o.a, len, 0.1)(t) }); room(s, 0.08, 0.3); };
  Object.assign(X.oops, { d: [0.6, wah({ b: 900, a: 0.03 }), 0.115], e: [0.6, wah({ b: 550, a: 0.045 }), 0.1], f: [0.6, wah({ b: 800, a: 0.04, w: 'tri', p: 0.89 }), 0.115] });

  Object.assign(X.catch, {
    d: [0.2, s => pocket(s, 0), 0.13, 3],
    e: [0.22, s => { nz(s, { len: 0.06, f: glide(2600, 1300, 0.05), q: 0.8, e: hump(0.06), g: 0.35 }); pocket(s, 0.025, 1, 180); }, 0.13, 4],
    f: [0.2, s => { nz(s, { len: 0.13, f: glide(1700, 600, 0.1), m: 'lp', e: ad(0.012, 32), g: 1 }); osc(s, { len: 0.12, f: 150, e: ad(0.01, 40), g: 0.35 }); }, 0.12, 5],
    g: [0.28, s => { pocket(s, 0, 1, 235); pocket(s, 0.085, 0.3, 200); grass(s, 0.02, 0.12, 6, 0.16, 1800, 3200); }, 0.13, 6]
  });
  Object.assign(X.scoop, {
    d: [0.42, s => { grass(s, 0, 0.24, 34, 0.6); nz(s, { len: 0.24, f: glide(700, 1500, 0.22), q: 0.7, e: hump(0.24), g: 0.4 }); pocket(s, 0.24, 1.1); }, 0.13, 3],
    e: [0.32, s => { grass(s, 0, 0.14, 24, 0.7, 2000, 5200); nz(s, { len: 0.15, f: glide(1100, 2300, 0.14), q: 0.8, e: hump(0.15), g: 0.45 }); pocket(s, 0.15, 0.9, 230); }, 0.13, 4],
    f: [0.44, s => { turf(s, 0, 1, 520); grass(s, 0.01, 0.23, 30, 0.6, 900, 2900); nz(s, { len: 0.24, f: 480, q: 0.7, e: hump(0.24), g: 0.7 }); pocket(s, 0.25, 1.1, 180); }, 0.14, 5],
    g: [0.4, s => { grass(s, 0, 0.3, 46, 0.7, 2400, 6000); pocket(s, 0.23, 0.6, 210); }, 0.11, 6]
  });
  Object.assign(X.net, {
    d: [0.5, s => { nz(s, { len: 0.4, f: glide(2400, 900, 0.3), q: 0.6, e: ad(0.035, 11), g: 1 }); osc(s, { len: 0.15, f: 130, e: ad(0.012, 30), g: 0.2 }); }, 0.105, 3],
    e: [0.6, s => { nz(s, { len: 0.5, f: glide(1700, 700, 0.4), m: 'lp', e: t => ad(0.03, 8)(t) * (0.8 + 0.2 * sin(P * 11 * t)), g: 1 }); grass(s, 0.03, 0.3, 14, 0.18, 2200, 4200); }, 0.11, 4],
    f: [0.45, s => { pocket(s, 0, 0.8, 170); nz(s, { at: 0.02, len: 0.36, f: glide(3000, 1300, 0.3), q: 0.6, e: ad(0.05, 12), g: 0.5 }); }, 0.12, 5],
    g: [0.7, s => { nz(s, { len: 0.65, f: t => 1100 + 500 * sin(P * 3.2 * t), q: 0.6, e: t => ad(0.06, 6)(t), g: 1 }); }, 0.09, 6]
  });
  const few = (n, hpf, lpf, g) => s => { babble(s, 7, n); cut(s, hpf, 'hp'); cut(s, hpf, 'hp'); cut(s, lpf); room(s, 0.45, 0.7); };
  Object.assign(X.murmur, { d: [7, few(4, 330, 2600), 0.05, 5, 1], e: [7, few(2, 330, 2400), 0.045, 11, 1], f: [7, s => { few(3, 420, 1900)(s); nz(s, { len: 7, f: 1500, q: 0.5, e: t => 1 + 0.25 * sin(P * t / 3.5), g: 0.012 }); }, 0.045, 8, 1] });
  Object.assign(X.swell, {
    d: [1.7, s => { ooh(s, 6, 1.25); cut(s, 220, 'hp'); room(s, 0.35, 0.8); }, 0.09, 4],
    e: [2.0, s => { ooh(s, 7, 1.6, { rise: 0.32, turn: 0.5, skew: 1.5 }); cut(s, 220, 'hp'); room(s, 0.35, 0.8); }, 0.095, 5],
    f: [1.1, s => { ooh(s, 4, 0.7, { late: 0.07, rise: 0.1 }); cut(s, 240, 'hp'); room(s, 0.3, 0.6); }, 0.085, 6],
    g: [1.7, s => { ooh(s, 6, 1.2, { v2: 'ah', rise: 0.08, late: 0.2 }); cut(s, 240, 'hp'); room(s, 0.35, 0.8); }, 0.09, 7]
  });
  Object.assign(X.roar, {
    d: [2.8, s => { applause(s, 0, 2.5, 9, 0.6); woo(s, 0.1, 0.6, 330, 0.55); woo(s, 0.42, 0.7, 262, 0.45); woo(s, 0.95, 0.55, 392, 0.35); cut(s, 220, 'hp'); room(s, 0.25, 0.6); }, 0.12, 3],
    e: [3.0, s => { applause(s, 0, 2.8, 14, 0.6); cut(s, 300, 'hp'); room(s, 0.25, 0.6); }, 0.11, 4],
    f: [2.6, s => { nz(s, { len: 2.4, f: 950, q: 0.6, e: t => min(1, t / 0.18) * exp(-t * 1.5), g: 0.35 }); crowdSay(s, 7, { len: 1.3, late: 0.15, v: 'eh', v2: 'ah', up: 1.06, e: l => t => min(1, t / 0.12) * pow(max(0, 1 - t / l), 0.9) * 0.6 }); applause(s, 0.3, 2.1, 6, 0.4); cut(s, 220, 'hp'); cut(s, 3800); room(s, 0.4, 0.8); }, 0.12, 5],
    g: [2.2, s => { woo(s, 0, 0.55, 349, 0.8); woo(s, 0.12, 0.7, 277, 0.8); woo(s, 0.3, 0.6, 415, 0.55); applause(s, 0.25, 1.7, 5, 0.35); room(s, 0.25, 0.6); }, 0.11, 6]
  });
  Object.assign(X.steps, {
    d: [1.5, run(4, 0.34, (s, t, g) => turf(s, t, g, 480)), 0.038, 3],
    e: [1.5, run(4, 0.34, (s, t, g) => { turf(s, t, g * 0.6, 420); grass(s, t, 0.07, 6, 0.16 * g, 1500, 3400); }), 0.036, 4],
    f: [1.5, run(4, 0.34, (s, t, g) => nz(s, { at: t, len: 0.1, f: 1100, q: 0.6, e: hump(0.1, 1.3), g })), 0.03, 5]
  });
  Object.assign(X.sprint, {
    d: [1.5, run(8, 0.178, (s, t, g) => turf(s, t, g, 560)), 0.048, 3],
    e: [1.5, run(8, 0.178, (s, t, g) => { turf(s, t, g * 0.6, 480); grass(s, t, 0.06, 6, 0.18 * g, 1700, 3800); }), 0.045, 4],
    f: [1.5, run(8, 0.178, (s, t, g) => nz(s, { at: t, len: 0.085, f: 1300, q: 0.6, e: hump(0.085, 1.3), g })), 0.037, 5]
  });
  const zwip = (g, body) => s => { swish(s, 0, 0.27, 460, 2200, 800, 0.9); if (body) nz(s, { len: 0.22, f: 420, q: 0.8, e: hump(0.22, 1.3), g: body }); osc(s, { len: 0.25, f: t => t < 0.12 ? glide(380, 800, 0.12)(t) : glide(800, 480, 0.13)(t - 0.12), w: 'sin', e: hump(0.25, 1.4), g }); turf(s, 0, 0.7); };
  Object.assign(X.dodge, { d: [0.34, zwip(0.16, 0.2), 0.14], e: [0.34, zwip(0.08, 0.4), 0.14], f: [0.34, zwip(0.03, 0.7), 0.14] });
  const huh = (s, at, len, f, v, v2, o = {}) => { const j = jitter(s, len, 30, 1); if (o.h) nz(s, { at, len: 0.05, f: 1500, q: 0.6, e: hump(0.05), g: o.h }); say(s, { at: at + (o.h ? 0.02 : 0), len, f: t => f * ((o.a || 1.12) - (o.drop || 0.3) * t / len) * (1 + 0.012 * j(t)), v, v2, morph: o.morph || 0.8, size: o.size || 1.08, breath: o.breath ?? 0.16, e: t => min(1, t / 0.016) * pow(max(0, 1 - t / len), o.fade || 0.9) }); };
  Object.assign(X.grunt, {
    d: [0.3, s => { huh(s, 0, 0.19, 185, 'uh', 'oo', { h: 0.15 }); nz(s, { at: 0.15, len: 0.1, f: 3200, q: 0.5, e: hump(0.1), g: 0.05 }); }, 0.14, 3],
    e: [0.26, s => huh(s, 0, 0.17, 150, 'uh', 'uh', { h: 0.25, breath: 0.28 }), 0.14, 4],
    f: [0.34, s => { huh(s, 0, 0.15, 200, 'uh', 'oo', { h: 0.1 }); huh(s, 0.11, 0.14, 165, 'ng', 'ng', { breath: 0.05, drop: 0.15 }); nz(s, { at: 0.24, len: 0.05, f: 1400, e: hump(0.05), g: 0.12 }); }, 0.14, 5],
    g: [0.24, s => { nz(s, { len: 0.18, f: glide(1500, 800, 0.15), q: 0.8, e: ad(0.015, 20), g: 0.8 }); huh(s, 0, 0.12, 170, 'uh', 'oh', { breath: 0.5 }); }, 0.12, 6],
    h: [0.3, s => huh(s, 0, 0.21, 265, 'oh', 'oo', { size: 1.2, drop: 0.38, h: 0.1 }), 0.13, 7]
  });
  const drop = (m, w, tk) => s => { [0, 0.15, 0.25, 0.32, 0.37].forEach((t, i) => { const g = pow(0.66, i); if (m) metalStick(s, t, m * g, s.r(0.62, 0.85)); woodStick(s, t, w * g, s.r(0.6, 0.85)); turf(s, t, tk * g, 620); thud(s, t, 170, 90, 32, 0.5 * tk * g); }); };
  Object.assign(X.clatter, { d: [0.65, drop(0.4, 0.3, 0.8), 0.13, 3], e: [0.65, drop(0.18, 0.4, 1), 0.13, 4], f: [0.65, drop(0, 0.25, 1.2), 0.13, 5] });
  X.keeper = {
    d: [0.22, s => { nz(s, { len: 0.12, f: glide(1500, 450, 0.08), m: 'lp', e: ad(0.004, 38), g: 1.3 }); osc(s, { len: 0.12, f: glide(210, 130, 0.06), e: ad(0.004, 36), g: 0.6 }); }, 0.16, 3],
    e: [0.28, s => { thud(s, 0, 260, 105, 24, 1); nz(s, { len: 0.05, f: 1500, q: 0.6, e: ad(0.001, 80), g: 0.9 }); nz(s, { at: 0.01, len: 0.14, f: 600, m: 'lp', e: ad(0.004, 30), g: 0.8 }); }, 0.19, 4],
    f: [0.26, s => { woodStick(s, 0, 0.35, 0.8); pocket(s, 0.008, 1.1, 230); }, 0.16, 5]
  };
  X.bounce = {
    d: [0.18, s => { osc(s, { len: 0.14, f: t => 235 + 130 * exp(-t * 70), e: ad(0.002, 42), g: 1 }); nz(s, { len: 0.03, f: 1200, e: ad(0.001, 130), g: 0.6 }); }, 0.1, 3],
    e: [0.18, s => { osc(s, { len: 0.12, f: t => 150 + 70 * exp(-t * 60), e: ad(0.004, 42), g: 0.8 }); turf(s, 0, 1, 560); }, 0.09, 4],
    f: [0.2, s => { osc(s, { len: 0.17, f: t => 260 + 90 * min(1, t / 0.08), w: 'tri', e: ad(0.003, 32), g: 0.8 }); nz(s, { len: 0.05, f: 700, m: 'lp', e: ad(0.002, 70), g: 0.7 }); }, 0.1, 5]
  };
  const bars = (bpm, n) => 240 / bpm * n;
  Object.assign(X.music, {
    d: [bars(150, 16), s => { // sports rock: palm-muted riff, then open chords with a lead on top
      const b = 0.4, riff = [40, 0, 40, 40, 0, 43, 40, 0], roots = [40, 36, 43, 38], hook = [[0, 76], [0.5, 79], [1, 83], [2, 81], [2.5, 79], [3, 76], [4, 79], [5, 78], [5.5, 76], [6, 74], [7, 71]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, big = B > 7, r = roots[(big ? B : floor(B / 2)) % 4], fill = B % 8 === 7;
        if (!big) riff.forEach((m, i) => m && chord(s, t + i * b / 2, r + (m - 40), b / 2 * 0.95, 0.5, { mute: 1 })); else for (const [o, l] of [[0, 1.4], [1.5, 1], [2.5, 1.45]]) chord(s, t + o * b, r, l * b, 0.36);
        for (let i = 0; i < 8; i++) { osc(s, { at: t + i * b / 2, len: b / 2 * 0.9, f: hz(r - 12), w: 'saw', lp: 700, e: gate(0.004, b / 2 * 0.9, 0.03), g: 0.5 }); hat(s, t + i * b / 2, big ? 0.22 : 0.14, big ? 40 : 75); }
        for (const o of big ? [0, 0.5, 1.5, 2, 2.5] : [0, 1.5, 2]) kick(s, t + o * b, 0.95); bigSnare(s, t + b, 0.6); bigSnare(s, t + 3 * b, 0.6); if (fill) for (let i = 0; i < 8; i++) snare(s, t + (2 + i / 4) * b, 0.25 + i * 0.05); if (B % 8 === 0) crash(s, t, 0.3); }
      for (const p of [8, 12]) for (const [o, m] of hook) lead(s, (p * 4 + o) * b, m, b * 0.48, 0.42, { w: 'sq', lp: 3000 }); room(s, 0.1, 0.5); }, 0.17, 3, 1],
    e: [bars(144, 16), s => { // hype: half-time 808s, rolling hats, brass stabs
      const b = 60 / 144, roots = [29, 29, 32, 27], bell = [0, 77, 0, 80, 77, 0, 84, 0, 0, 82, 0, 80, 77, 0, 75, 0];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, r = roots[floor(B / 2) % 4], big = B > 3;
        for (const [o, l] of [[0, 1.3], [1.5, 0.45], [2.75, 1.1]]) { sub(s, t + o * b, r, l * b, 0.75); kick(s, t + o * b, 0.7); } bigSnare(s, t + 2 * b, 0.75);
        for (let i = 0; i < 16; i++) if (i % 2 === 0 || (B % 2 && i > 11)) hat(s, t + i * b / 4, 0.2); if (B % 4 === 3) for (let i = 0; i < 6; i++) hat(s, t + (3 + i / 6) * b, 0.12 + i * 0.03, 110);
        bell.forEach((m, i) => m && marimba(s, t + i * b / 4, m, 0.3, 8));
        if (big) for (const [o, l] of B % 2 ? [[0, 0.3], [0.75, 0.3], [1.5, 0.4], [3, 0.8]] : [[0, 0.8]]) for (const m of [24, 31, 36, 39]) brass(s, t + o * b, l * b, hz(r + m), 0.3, { bright: 3000 });
        if (B > 7) for (const o of [1, 3]) clap(s, t + o * b, 0.35); if (B % 8 === 0) crash(s, t, 0.28); }
      room(s, 0.12, 0.6); }, 0.17, 5, 1],
    f: [bars(172, 24), s => { // drum and bass: fast break, growling bass, rising arps
      const b = 60 / 172, roots = [45, 41, 36, 43], arp = [0, 7, 12, 15, 19, 15, 12, 7];
      for (let B = 0; B < 24; B++) { const t = B * 4 * b, r = roots[floor(B / 2) % 4], full = B > 7;
        kick(s, t, 1); kick(s, t + 2.5 * b, 0.95); bigSnare(s, t + b, 0.7); bigSnare(s, t + 3 * b, 0.7); for (const o of [1.75, 2.25, 3.75]) snare(s, t + o * b, 0.14); for (let i = 0; i < 8; i++) hat(s, t + i * b / 2, i % 2 ? 0.26 : 0.14, 60);
        if (full) for (const [o, l] of [[0, 1.4], [1.5, 0.45], [2, 0.9], [3, 0.9]]) osc(s, { at: t + o * b, len: l * b, f: hz(r - 12), w: 'saw', lp: x => 380 + 700 * (0.5 + 0.5 * sin(P * x / b * 2)), q: 3, e: gate(0.005, l * b, 0.03), g: 0.75 }); else osc(s, { at: t, len: 4 * b, f: hz(r - 12), w: 'tri', e: gate(0.01, 4 * b, 0.05), g: 0.5 });
        for (let i = 0; i < 16; i++) lead(s, t + i * b / 4, r + 24 + arp[i % 8], b / 4 * 0.85, B > 15 ? 0.36 : 0.24, { lp: 1200 + 90 * B }); if (B > 15) for (const m of [12, 19, 24]) lead(s, t, r + m, 3.9 * b, 0.22, { lp: 1800 }); if (B % 8 === 0) crash(s, t, 0.3); }
      room(s, 0.14, 0.6); }, 0.17, 7, 1],
    g: [bars(130, 16), s => { // stomp: four on the floor, claps, chant-like synth hook
      const b = 60 / 130, roots = [38, 38, 34, 36], hook = [[0, 74], [0.75, 74], [1.5, 77], [2, 74], [3, 72], [3.5, 74], [4.75, 74], [5.5, 79], [6, 77], [7, 74]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, r = roots[floor(B / 2) % 4], full = B > 3;
        for (let i = 0; i < 4; i++) { kick(s, t + i * b, 1.1); hat(s, t + (i + 0.5) * b, 0.28, 45); for (const q of [0.25, 0.5, 0.75]) osc(s, { at: t + (i + q) * b, len: b * 0.22, f: hz(r - (q === 0.5 ? 0 : 12)), w: 'saw', lp: 900, q: 1.6, e: gate(0.004, b * 0.22, 0.02), g: 0.6 }); }
        clap(s, t + b, 0.7); clap(s, t + 3 * b, 0.7); if (full) for (const o of [0.5, 1.5, 2.5, 3.25]) for (const m of [12, 15, 19, 24]) lead(s, t + o * b, r + m, b * 0.3, 0.26, { lp: 3200 });
        if (B % 8 === 7) for (let i = 0; i < 16; i++) snare(s, t + i * b / 4, 0.08 + i * 0.03); if (B % 8 === 0) crash(s, t, 0.28); }
      for (const p of [8, 10, 12, 14]) for (const [o, m] of hook) lead(s, (p * 4 + o) * b, m, b * 0.45, 0.5, { w: 'sq', lp: 2800 }); room(s, 0.12, 0.6); }, 0.17, 9, 1]
  });
  // ---- round three
  X.foul = { e: X.whistle.e };
  X.pass = { h: [0.3, s => { air(s, 0, 0.26, 1050); cut(s, 2600); }, 0.09, 3] };
  X.steps.g = [1.5, run(4, 0.34, (s, t, g) => nz(s, { at: t, len: 0.1, f: 950, q: 0.6, e: hump(0.1, 1.3), g })), 0.021, 5];
  X.sprint.g = [1.5, run(8, 0.178, (s, t, g) => nz(s, { at: t, len: 0.085, f: 1100, q: 0.6, e: hump(0.085, 1.3), g })), 0.026, 5];
  // canned air horn: one reed, sharp pulses, a small bell that rings high, uneven air
  const can = (s, at, len, f, o = {}) => {
    const n = floor(len * R), x = new Float32Array(n), j = jitter(s, len, 70, 1); let ph = 0, amp = 1;
    for (let i = 0; i < n; i++) { const t = i / R; ph += f * (1 - 0.22 * exp(-t * 60)) * (1 + 0.006 * j(t)) * (t > len - 0.09 ? 1 - 1.6 * (t - len + 0.09) : 1) / R; if (ph >= 1) { ph -= 1; amp = 1 + (o.rasp || 0.12) * (s.rnd() * 2 - 1); } x[i] = (exp(7 * (sin(P * ph) - 1)) - 0.15) * amp + 0.05 * (s.rnd() * 2 - 1); }
    const y = new Float32Array(n), b = o.bell || 1;
    for (const [c, q, g] of [[f * 1.1, 1, 0.5], [1250 * b, 3, 1], [2500 * b, 4, 0.9], [3700 * b, 5, 0.45]]) { const z = filt(x, c, q, 'bp'); for (let i = 0; i < n; i++) y[i] += z[i] * g; }
    for (let i = 0; i < n; i++) y[i] = tanh(y[i] * 2.4);
    put(s, at, shape(y, gate(0.008, len, 0.07), o.g || 1)); nz(s, { at: at + len - 0.05, len: 0.12, f: 3000, q: 0.5, e: hump(0.12), g: 0.06 });
  };
  Object.assign(X.horn, {
    g: [1.25, s => { can(s, 0, 0.95, 540); room(s, 0.06, 0.35); }, 0.18, 3],
    h: [1.6, s => { can(s, 0, 0.13, 540); can(s, 0.19, 0.13, 540); can(s, 0.38, 0.9, 540); room(s, 0.06, 0.35); }, 0.18, 4],
    i: [1.3, s => { can(s, 0, 1, 455, { rasp: 0.3, bell: 0.9 }); room(s, 0.06, 0.35); }, 0.18, 5],
    j: [1.4, s => { can(s, 0, 0.95, 540, { g: 0.7 }); can(s, 0.12, 0.95, 498, { g: 0.6, bell: 1.08 }); room(s, 0.12, 0.6); }, 0.18, 6]
  });
  const softPocket = (s, at, f, lp, a, g = 1) => { osc(s, { at, len: 0.15, f: t => f * (0.72 + 0.28 * exp(-t * 35)), e: ad(a, 32), g: g * 0.7 }); nz(s, { at, len: 0.12, f: glide(lp, lp * 0.5, 0.08), m: 'lp', e: ad(a, 36), g: g * 0.8 }); };
  Object.assign(X.catch, {
    h: [0.2, s => softPocket(s, 0, 245, 700, 0.012), 0.095, 3],
    i: [0.22, s => softPocket(s, 0, 210, 500, 0.018), 0.09, 4],
    j: [0.22, s => { softPocket(s, 0, 225, 800, 0.014, 0.8); nz(s, { len: 0.1, f: 1300, q: 0.6, e: hump(0.1, 1.4), g: 0.22 }); }, 0.085, 5]
  });
  const brush = (s, at, len, f, g = 1) => { nz(s, { at, len, f: t => f * (0.75 + 0.5 * sin(Math.PI * t / len)), m: 'lp', q: 0.6, e: hump(len, 1.3), g }); nz(s, { at, len, f: f * 1.9, q: 0.6, e: hump(len, 1.8), g: g * 0.3 }); };
  Object.assign(X.scoop, {
    h: [0.4, s => { brush(s, 0, 0.26, 1000); softPocket(s, 0.23, 200, 600, 0.012, 0.9); }, 0.09, 3],
    i: [0.32, s => { brush(s, 0, 0.17, 1200); softPocket(s, 0.14, 215, 650, 0.012, 0.9); }, 0.09, 4],
    j: [0.42, s => { brush(s, 0, 0.3, 650); osc(s, { at: 0.02, len: 0.22, f: 120, e: hump(0.22), g: 0.12 }); softPocket(s, 0.25, 170, 480, 0.016, 0.9); }, 0.09, 5]
  });
  Object.assign(X.net, {
    h: [0.28, s => nz(s, { len: 0.24, f: glide(1500, 600, 0.18), m: 'lp', q: 0.6, e: ad(0.022, 19) }), 0.085, 3],
    i: [0.24, s => { softPocket(s, 0, 150, 700, 0.014, 0.7); nz(s, { len: 0.2, f: glide(1800, 800, 0.15), m: 'lp', q: 0.6, e: ad(0.03, 24), g: 0.7 }); }, 0.09, 4],
    j: [0.34, s => nz(s, { len: 0.3, f: t => 900 + 400 * sin(Math.PI * t / 0.3), m: 'lp', q: 0.6, e: hump(0.3, 1.5) }), 0.075, 5]
  });
  Object.assign(X.keeper, {
    g: [0.3, s => { thud(s, 0, 190, 88, 20, 1); nz(s, { len: 0.16, f: 480, m: 'lp', e: ad(0.006, 28), g: 1.1 }); }, 0.15, 3],
    h: [0.24, s => { nz(s, { len: 0.05, f: 1100, q: 0.8, e: ad(0.002, 85), g: 0.9 }); softPocket(s, 0.006, 240, 900, 0.004, 1); }, 0.14, 4],
    i: [0.26, s => { hit(s, 0, [[410, 38, 1], [690, 48, 0.5], [1240, 70, 0.2]], 0.7); thud(s, 0, 220, 120, 34, 0.6); nz(s, { len: 0.03, f: 1400, e: ad(0.001, 140), g: 0.4 }); }, 0.14, 5],
    j: [0.36, s => { thud(s, 0, 230, 95, 24, 0.9); nz(s, { len: 0.1, f: 700, m: 'lp', e: ad(0.004, 38), g: 0.9 }); osc(s, { at: 0.02, len: 0.3, f: t => 170 + 60 * t / 0.3 + 14 * sin(P * 13 * t), w: 'tri', e: ad(0.012, 15), g: 0.22 }); }, 0.15, 6],
    k: [0.3, s => { metalStick(s, 0, 0.22, 0.75); woodStick(s, 0, 0.45, 0.75); softPocket(s, 0.01, 200, 700, 0.005, 0.9); }, 0.14, 7]
  });
  const palm = (s, at, g, f) => nz(s, { at, len: 0.09, f, q: 0.9, e: ad(0.003, 46), g });
  const hands = (s, at, len, people, g) => { for (let p = 0; p < people; p++) { let t = at + s.r(0, 0.4); const d = s.r(0.23, 0.32), f = s.r(650, 1050), v = s.r(0.5, 1); while (t < at + len) { const k = (t - at) / len; palm(s, t, g * v * pow(1 - k, 0.6), f * s.r(0.95, 1.05)); t += d * s.r(0.94, 1.08); } } };
  Object.assign(X.roar, {
    h: [2.5, s => { hands(s, 0, 2.1, 4, 0.5); woo(s, 0.05, 0.6, 311, 0.6); woo(s, 0.36, 0.7, 233, 0.5); woo(s, 0.85, 0.5, 370, 0.35); cut(s, 2800); room(s, 0.18, 0.45); }, 0.1, 3],
    i: [2.4, s => { hands(s, 0.1, 1.9, 2, 0.5); woo(s, 0, 0.7, 262, 0.7); woo(s, 0.2, 0.6, 349, 0.5); cut(s, 2800); room(s, 0.15, 0.4); }, 0.095, 4],
    j: [2.7, s => { hands(s, 0.2, 2.2, 5, 0.38); for (const [t, l, f, g] of [[0, 0.5, 294, 0.6], [0.18, 0.7, 220, 0.6], [0.5, 0.55, 392, 0.35], [0.95, 0.6, 262, 0.4]]) woo(s, t, l, f, g); cut(s, 2200); room(s, 0.3, 0.6); }, 0.095, 5]
  });
  // everyday voices: speaking pitch, out of tune with each other, dry, uneven
  const guys = (s, n, len, o = {}) => { for (let i = 0; i < n; i++) { const f0 = s.r(o.lo || 115, o.hi || 235), l = len * s.r(0.7, 1), j = jitter(s, l, 11, 1), pk = s.r(0.2, 0.4), top = s.r(1.12, 1.4); say(s, { at: s.r(0, o.late || 0.2), len: l, f: t => { const k = t / l; return f0 * (k < pk ? lerp(1, top, k / pk) : lerp(top, 0.88, (k - pk) / (1 - pk))) * (1 + 0.02 * j(t)); }, v: s.rnd() < 0.5 ? 'oo' : 'oh', v2: s.rnd() < 0.7 ? 'oo' : 'uh', size: s.r(0.94, 1.1), breath: 0.35, e: t => min(1, t / 0.07) * pow(max(0, 1 - t / l), 0.8) * (1 + 0.15 * j(t)), g: s.r(0.4, 1) }); } };
  Object.assign(X.swell, {
    h: [1.3, s => { guys(s, 5, 0.95); cut(s, 170, 'hp'); cut(s, 2800); room(s, 0.12, 0.3); }, 0.085, 3],
    i: [0.95, s => { guys(s, 4, 0.6, { late: 0.1 }); cut(s, 170, 'hp'); cut(s, 2800); room(s, 0.1, 0.3); }, 0.085, 4],
    j: [1.5, s => { guys(s, 4, 1, { late: 0.35, hi: 270 }); babble(s, 1.2, 2, 0.35); cut(s, 200, 'hp'); cut(s, 2600); room(s, 0.14, 0.35); }, 0.08, 5]
  });

  // music: live-band sports energy underneath, chip-style arcade lead on top
  const chip = (s, at, m, len, g = 1, w = 'sq') => { osc(s, { at, len, f: t => hz(m) * (1 + (t > 0.12 ? 0.006 * sin(P * 6 * t) : 0)), w, lp: 4200, e: t => gate(0.003, len, min(0.03, len / 3))(t) * (0.55 + 0.45 * exp(-t * 12)), g }); };
  const tune = (s, b, bar, list, g, w, up = 0) => { let t = bar * 4 * b; for (const [m, l] of list) { if (m) chip(s, t, m + up, l * b * 0.92, g, w); t += l * b; } };
  const slap = (s, at, m, len, g) => { osc(s, { at, len, f: hz(m), w: 'saw', lp: t => 260 + 1500 * exp(-t * 22), q: 2, e: gate(0.003, len, 0.03), g }); nz(s, { at, len: 0.012, f: 2600, e: ad(0.0005, 300), g: g * 0.35 }); };
  Object.assign(X.music, {
    h: [bars(156, 16), s => { // arcade arena: rock band with a big square-wave hook, in A
      const b = 60 / 156, R4 = [45, 41, 48, 43], A = [[76, .5], [76, .5], [0, .5], [76, .5], [74, .5], [76, 1], [79, 1], [81, 1.5], [79, .5], [76, 1], [72, .5]], B1 = [[79, .5], [79, .5], [0, .5], [79, .5], [76, .5], [79, 1], [84, 1], [83, 1.5], [79, .5], [74, 1], [79, .5]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, r = R4[B % 4], full = B > 3 && B < 12 || B > 13;
        if (full) for (const [o, l] of [[0, .9], [1, .45], [1.5, .95], [2.5, .45], [3, .95]]) chord(s, t + o * b, r, l * b, 0.3, { lp: 2400 }); else for (let i = 0; i < 8; i++) chord(s, t + i * b / 2, r, b * 0.45, 0.4, { mute: 1 });
        for (let i = 0; i < 8; i++) { slap(s, t + i * b / 2, r - 12, b * 0.42, 0.5); hat(s, t + i * b / 2, i % 2 ? 0.13 : 0.2, 55); }
        for (const o of [0, 1.5, 2, 2.5]) kick(s, t + o * b, 0.95); bigSnare(s, t + b, 0.55); bigSnare(s, t + 3 * b, 0.55); if (B % 4 === 3) for (let i = 0; i < 4; i++) snare(s, t + (3 + i / 4) * b, 0.35);
        for (let i = 0; i < 16; i++) chip(s, t + i * b / 4, r + 24 + [0, 7, 12, 7][i % 4], b * 0.2, 0.07, 'tri'); if (B % 8 === 4 || B === 0) crash(s, t, 0.22); }
      for (const p of [4, 8, 12]) { tune(s, b, p, A, 0.2); tune(s, b, p + 2, B1, 0.2); } room(s, 0.08, 0.4); }, 0.16, 3, 1],
    i: [bars(126, 16), s => { // game-day funk: slap bass, horn hits, claps, chip answer, in E minor
      const b = 60 / 126, R4 = [40, 40, 45, 43], line = [[0, 0, .4], [.75, 0, .2], [1, 12, .2], [1.75, 10, .2], [2.5, 0, .4], [3, 7, .2], [3.5, 10, .4]], q = [[0, .5], [83, .25], [83, .25], [86, .5], [83, .5], [81, .25], [79, .75], [76, 1], [0, .5], [79, .25], [79, .25], [81, .5], [79, .5], [76, .25], [74, .75], [76, 1]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, r = R4[B % 4];
        for (const [o, m, l] of line) slap(s, t + o * b, r - 12 + m, l * b, 0.8); for (const o of [0, 1.75, 2.5]) kick(s, t + o * b, 1); snare(s, t + b, 0.6); clap(s, t + b, 0.4, 1200); snare(s, t + 3 * b, 0.6); clap(s, t + 3 * b, 0.4, 1200);
        for (let i = 0; i < 16; i++) hat(s, t + (i + (i % 2 ? 0.12 : 0)) * b / 4, [0.2, 0.07, 0.15, 0.07][i % 4], 90);
        if (B > 3) for (const [o, l] of B % 2 ? [[.5, .2], [1, .2], [1.5, .45]] : [[0, .3], [3.5, .4]]) for (const m of [24, 27, 31, 34]) brass(s, t + o * b, l * b, hz(r + m), 0.26, { bright: 3200, rel: 0.03 });
        for (const o of [.5, 1.5, 2.5, 3.5]) for (const m of [24, 31, 34]) pluck(s, t + o * b, r + m, 0.1, 0.3, 0.8); if (B % 8 === 0) crash(s, t, 0.2); }
      for (const p of [2, 6, 8, 10, 12, 14]) tune(s, b, p, q, 0.19); room(s, 0.09, 0.4); }, 0.16, 5, 1],
    j: [bars(144, 16), s => { // stadium band: drumline, brass tune, chip counter-line, in G
      const b = 60 / 144, R4 = [43, 40, 36, 38], T = [[67, .75], [67, .25], [71, .5], [74, 1], [71, .5], [74, 1], [76, .75], [74, .25], [71, .5], [67, 1.5], [0, 1], [72, .75], [72, .25], [76, .5], [79, 1], [76, .5], [79, 1], [78, .75], [76, .25], [74, .5], [69, 1.5], [0, 1]], roll = [.9, .25, .3, .7, .25, .3, .8, .25, .9, .25, .7, .25, .8, .3, .7, .4];
      for (let B = 0; B < 16; B++) { const t = B * 4 * b, r = R4[B % 4]; roll.forEach((g, i) => snare(s, t + i * b / 4, g * 0.32)); for (const o of [0, 1, 2, 2.5, 3]) kick(s, t + o * b, o % 2 ? 0.6 : 1); clap(s, t + b, 0.4, 1200); clap(s, t + 3 * b, 0.4, 1200);
        for (const o of [0, 1, 2, 3]) { osc(s, { at: t + o * b, len: b * 0.55, f: hz(r - 12 + (o % 2 ? 7 : 0)), w: 'saw', lp: 520, e: gate(0.012, b * 0.55, 0.05), g: 0.8 }); for (const m of [24, 28 - (r === 40 ? 1 : 0), 31]) brass(s, t + (o + .5) * b, b * 0.25, hz(r + m), 0.16, { rel: 0.03 }); }
        if (B > 7) for (let i = 0; i < 16; i++) chip(s, t + i * b / 4, r + 36 + [0, 4 - (r === 40 ? 1 : 0), 7, 12][i % 4], b * 0.2, 0.09); if (B % 8 === 0) crash(s, t, 0.25); }
      for (const p of [0, 4, 8, 12]) { let t = p * 4 * b; for (const [m, l] of T) { if (m) { brass(s, t, l * b * 0.9, hz(m), 0.75, { bright: 3600, rel: 0.04 }); if (p > 3) chip(s, t, m + 12, l * b * 0.9, 0.13); } t += l * b; } } room(s, 0.16, 0.7); }, 0.16, 7, 1],
    k: [bars(176, 24), s => { // power-up punk: fast chords, chip melody, key lift for the last third, in D
      const b = 60 / 176, R4 = [38, 45, 47, 43], T1 = [[78, 1], [76, .5], [74, 1], [76, .5], [78, 1], [81, 1.5], [78, .5], [76, 2], [78, 1], [76, .5], [74, 1], [71, .5], [74, 1], [71, 1], [74, 1], [76, 2]];
      for (let B = 0; B < 24; B++) { const up = B > 15 ? 2 : 0, t = B * 4 * b, r = R4[B % 4] + up, brk = B > 5 && B < 8;
        for (let i = 0; i < 8; i++) { chord(s, t + i * b / 2, r, b * 0.47, 0.32, brk ? { mute: 1 } : { lp: 2300 }); osc(s, { at: t + i * b / 2, len: b * 0.45, f: hz(r - 12), w: 'saw', lp: 650, e: gate(0.004, b * 0.45, 0.03), g: 0.5 }); hat(s, t + i * b / 2, 0.2, 50); }
        for (const o of [0, .5, 2, 2.5]) kick(s, t + o * b, 0.95); snare(s, t + b, 0.75); snare(s, t + 3 * b, 0.75); if (B % 8 === 7) for (let i = 0; i < 8; i++) snare(s, t + (2 + i / 4) * b, 0.3 + i * 0.05); if (B % 8 === 0) crash(s, t, 0.25); }
      for (const p of [0, 4, 8, 12, 16, 20]) tune(s, b, p, T1, 0.24, 'sq', p > 15 ? 2 : 0); for (const p of [8, 12, 16, 20]) tune(s, b, p, T1, 0.1, 'tri', (p > 15 ? 2 : 0) + 12); room(s, 0.07, 0.4); }, 0.16, 9, 1]
  });
  // ---- round four
  // deeper canned horn: full brassy spectrum instead of a nasal buzz, lots of air, low end trimmed so it isn't a ship
  const blast = (s, at, len, f, o = {}) => {
    const n = floor(len * R), x = new Float32Array(n), j = jitter(s, len, 45, 1), w = t => f * (1 - 0.16 * exp(-t * 45)) * (1 + 0.004 * j(t)) * (t > len - 0.1 ? 1 - 1.3 * (t - len + 0.1) : 1);
    for (const [c, g] of o.reeds || [[1, 1], [1.004, 0.6]]) { const y = wave(len, t => w(t) * c, 'saw', s.rnd()); for (let i = 0; i < n; i++) x[i] += y[i] * g; }
    for (let i = 0; i < n; i++) x[i] = tanh(x[i] * 1.8 + 0.25) + 0.16 * (s.rnd() * 2 - 1);
    const a = filt(x, t => (o.lp || 3600) * (0.35 + 0.65 * min(1, t / 0.04)), 0.7), b = filt(x, o.bell || 900, 1, 'bp'), y = new Float32Array(n);
    for (let i = 0; i < n; i++) y[i] = a[i] + b[i] * 0.7;
    put(s, at, shape(filt(y, f * 0.8, 0.7, 'hp'), gate(0.012, len, 0.08), o.g || 1)); nz(s, { at, len: len + 0.08, f: 2400, q: 0.4, e: gate(0.005, len + 0.08, 0.15), g: 0.12 });
  };
  Object.assign(X.horn, {
    k: [1.35, s => { blast(s, 0, 1, 370); room(s, 0.08, 0.4); }, 0.19, 3],
    l: [1.45, s => { blast(s, 0, 1.05, 311); room(s, 0.1, 0.45); }, 0.19, 4],
    m: [1.45, s => { blast(s, 0, 1.05, 311, { reeds: [[1, 1], [1.26, 0.75], [1.005, 0.4]], lp: 4000 }); room(s, 0.12, 0.5); }, 0.19, 5],
    n: [1.65, s => { blast(s, 0, 0.14, 330); blast(s, 0.21, 0.14, 330); blast(s, 0.42, 0.9, 330); room(s, 0.08, 0.4); }, 0.19, 6]
  });
  // straight, driving 140 bpm: steady eighths, notes on the beat, no swing, no hopping bass
  const beat = 60 / 140, drive = (s, t, r, g = 0.6) => { for (let i = 0; i < 8; i++) osc(s, { at: t + i * beat / 2, len: beat * 0.47, f: hz(r - 12), w: 'saw', lp: 750, e: gate(0.004, beat * 0.47, 0.02), g }); };
  const held = (s, t, r, g = 0.3) => chord(s, t, r, 3.95 * beat, g, { lp: 2300 });
  const rock = (s, t, o = {}) => { kick(s, t, 1); kick(s, t + 2 * beat, 1); if (o.busy) kick(s, t + 2.5 * beat, 0.8); bigSnare(s, t + beat, 0.55); bigSnare(s, t + 3 * beat, 0.55); for (let i = 0; i < 8; i++) hat(s, t + i * beat / 2, 0.18, o.open ? 40 : 75); if (o.fill) for (let i = 0; i < 8; i++) snare(s, t + (2 + i / 4) * beat, 0.22 + i * 0.05); };
  const song = (s, at, list, g, w, up) => tune(s, beat, at, list, g, w, up);
  Object.assign(X.music, {
    l: [bars(140, 16), s => { // arena drive, A minor
      const C = [45, 41, 48, 43], T = [[69, 2], [72, 1], [76, 1], [77, 2], [76, 1], [72, 1], [79, 2], [76, 1], [72, 1], [74, 3], [71, 1]], T2 = [[81, 2], [79, 1], [76, 1], [77, 2], [81, 2], [79, 2], [76, 1], [79, 1], [74, 4]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * beat, r = C[B % 4]; drive(s, t, r); if (B < 4) for (let i = 0; i < 8; i++) chord(s, t + i * beat / 2, r, beat * 0.47, 0.4, { mute: 1 }); else held(s, t, r); rock(s, t, { busy: B > 7, open: B > 3, fill: B % 8 === 7 }); if (B > 7) for (let i = 0; i < 8; i++) chip(s, t + i * beat / 2, r + 24 + [0, 7, 12, 7][i % 4], beat * 0.4, 0.06, 'tri'); if (B % 8 === 0 || B === 4) crash(s, t, 0.22); }
      song(s, 4, T, 0.2); song(s, 8, T2, 0.2); song(s, 12, T, 0.2); song(s, 12, T, 0.1, 'tri', 12); room(s, 0.09, 0.45); }, 0.16, 3, 1],
    m: [bars(140, 16), s => { // rivalry: darker, sixteenth synth bass, toms, E minor
      const C = [40, 40, 36, 38], T = [[76, 3], [74, 1], [71, 4], [72, 3], [71, 1], [74, 4]], T2 = [[79, 3], [78, 1], [76, 4], [76, 2], [79, 2], [78, 4]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * beat, r = C[B % 4]; for (let i = 0; i < 16; i++) osc(s, { at: t + i * beat / 4, len: beat * 0.22, f: hz(r - (i % 4 ? 0 : 12)), w: 'saw', lp: 500 + 60 * B, q: 1.6, e: gate(0.003, beat * 0.22, 0.02), g: 0.5 }); rock(s, t, { busy: true, open: B > 7 }); if (B > 3) held(s, t, r, 0.28); if (B % 4 === 3) [260, 260, 200, 200, 150, 150, 110, 110].forEach((f, i) => thud(s, t + (2 + i / 4) * beat, f, f * 0.6, 14, 0.6)); if (B % 8 === 0) crash(s, t, 0.25); }
      song(s, 4, T, 0.2); song(s, 8, T2, 0.21); song(s, 12, T2, 0.21); song(s, 12, T, 0.1, 'tri', 0); room(s, 0.12, 0.6); }, 0.16, 5, 1],
    n: [bars(140, 16), s => { // final quarter: stomp-stomp-clap, big guitars, D minor
      const C = [38, 34, 41, 36], T = [[74, 1], [74, 1], [77, 2], [77, 1], [74, 1], [70, 2], [72, 1], [72, 1], [77, 2], [76, 2], [72, 2]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * beat, r = C[B % 4]; for (const o of [0, 2]) { kick(s, t + o * beat, 1.1); thud(s, t + o * beat, 130, 60, 14, 0.7); kick(s, t + (o + 0.5) * beat, 1); clap(s, t + (o + 1) * beat, 0.8, 1300); bigSnare(s, t + (o + 1) * beat, 0.4); } drive(s, t, r, 0.5); if (B > 3) { held(s, t, r, 0.33); for (let i = 0; i < 8; i++) hat(s, t + i * beat / 2, 0.17, 45); } if (B > 7) for (let i = 0; i < 16; i++) chip(s, t + i * beat / 4, r + 36 + [0, 7, 12, 7][i % 4], beat * 0.2, 0.06); if (B % 8 === 0 || B === 4) crash(s, t, 0.22); }
      song(s, 4, T, 0.21); song(s, 8, T, 0.21); song(s, 12, T, 0.21); song(s, 12, T, 0.1, 'tri', 12); room(s, 0.12, 0.6); }, 0.16, 7, 1],
    o: [bars(140, 16), s => { // shootout: four on the floor, guitars and brass, G major
      const C = [43, 40, 36, 38], T = [[74, 2], [79, 2], [78, 1], [76, 1], [74, 2], [76, 2], [79, 2], [78, 3], [74, 1]];
      for (let B = 0; B < 16; B++) { const t = B * 4 * beat, r = C[B % 4], min3 = r === 40 ? 27 : 28; for (let i = 0; i < 4; i++) kick(s, t + i * beat, 1); bigSnare(s, t + beat, 0.5); bigSnare(s, t + 3 * beat, 0.5); for (let i = 0; i < 8; i++) { hat(s, t + i * beat / 2, 0.18, 55); chord(s, t + i * beat / 2, r, beat * 0.48, 0.26, B > 3 ? { lp: 2200 } : { mute: 1 }); } drive(s, t, r, 0.45); if (B > 7) for (const m of [24, min3, 31]) brass(s, t, 3.8 * beat, hz(r + m), 0.22, { bright: 2200 }); if (B % 8 === 7) for (let i = 0; i < 8; i++) snare(s, t + (2 + i / 4) * beat, 0.22 + i * 0.05); if (B % 8 === 0) crash(s, t, 0.25); }
      for (const p of [4, 8, 12]) { let t = p * 4 * beat; for (const [m, l] of T) { if (p > 4) brass(s, t, l * beat * 0.94, hz(m - 12), 0.6, { bright: 3400, rel: 0.04 }); chip(s, t, m, l * beat * 0.94, 0.17); t += l * beat; } } room(s, 0.11, 0.5); }, 0.16, 9, 1]
  });
  // ---- round five: the same can, lower still and half as long
  Object.assign(X.horn, {
    p: [0.95, s => { blast(s, 0, 0.6, 247); room(s, 0.08, 0.35); }, 0.19, 4],
    q: [0.95, s => { blast(s, 0, 0.55, 208, { bell: 800 }); room(s, 0.08, 0.35); }, 0.19, 4],
    r: [0.95, s => { blast(s, 0, 0.6, 175, { bell: 720, lp: 3200 }); room(s, 0.08, 0.35); }, 0.19, 5],
    s: [1.05, s => { blast(s, 0, 0.12, 208, { bell: 800 }); blast(s, 0.18, 0.5, 208, { bell: 800 }); room(s, 0.08, 0.35); }, 0.19, 6]
  });
  // ---- the woods: what you hear during a game, in place of a crowd. A loop: wind in the leaves, a few birds, a far woodpecker
  const chirp = (s, at, f0, f1, len, g) => osc(s, { at, len, f: t => f0 * pow(f1 / f0, t / len), e: hump(len, 1.5), g });
  Object.assign(X, { woods: {
    a: [24, s => {
      for (let i = 0; i < 5; i++) nz(s, { at: i * 24 / 5, len: 11, f: s.r(230, 380), q: 0.45, e: hump(11, 1.4), g: s.r(0.27, 0.38) });         // a light breeze, slowly rising and falling
      for (let i = 0; i < 7; i++) nz(s, { at: s.r(0, 24), len: 4.5, f: s.r(2200, 3400), q: 0.5, e: hump(4.5, 2), g: s.r(0.04, 0.075) });           // leaves
      for (const at of [1.4, 9.8, 17.1]) for (let i = 0; i < 3; i++) chirp(s, at + i * 0.19, 3900, 3000, 0.11, 0.09);                   // one bird: three falling notes
      for (const at of [5.6, 20.4]) { chirp(s, at, 2500, 2650, 0.28, 0.07); chirp(s, at + 0.42, 2100, 2050, 0.36, 0.07); }              // another: two slow whistles
      for (const at of [12.6, 12.95]) for (let i = 0; i < 5; i++) chirp(s, at + i * 0.065, 4600, 5200, 0.04, 0.045);                    // a small chatter
      for (let i = 0; i < 9; i++) hit(s, 14.6 + i * 0.062, [[900, 90, 0.5], [1500, 140, 0.25]], 0.09 * (1 - i / 14));                   // woodpecker
      room(s, 0.16, 1.1);
    }, 0.02367, 23, 1]
  } });

  return {
    rate: R, table: X, loops: (id, o) => !!X[id][o][4],
    render(id, o) { const [len, make, lvl, seed, loop] = X[id][o], s = mk(len, seed || 7, !!loop); make(s); return lvl ? fin(s, lvl) : s.d; }
  };
}
