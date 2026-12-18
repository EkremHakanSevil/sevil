// S.E.V.I.L efekt seslerini (assets/sounds/*.wav) bagimliliksiz uretir. Gemini taslagi, Claude gozden gecirdi. Kullanim: node scripts/make-sounds.mjs
import fs from "node:fs";
import path from "node:path";

const SAMPLE_RATE = 44100;
const MAX_PEAK = 0.6;
const OUT_DIR = path.resolve("assets", "sounds");

function envelope(t, duration, attack = 0.008, release = 0.04) {
  if (t < 0 || t > duration) return 0;
  const fadeIn = t < attack ? t / attack : 1;
  const fadeOut = t > duration - release ? (duration - t) / release : 1;
  return Math.max(0, Math.min(1, fadeIn * fadeOut));
}

function synthTone(duration, renderSample) {
  const length = Math.floor(duration * SAMPLE_RATE);
  const samples = new Float64Array(length);
  let peak = 0;

  for (let i = 0; i < length; i++) {
    const t = i / SAMPLE_RATE;
    const v = renderSample(t, duration);
    samples[i] = v;
    const abs = Math.abs(v);
    if (abs > peak) peak = abs;
  }

  if (peak > MAX_PEAK) {
    const scale = MAX_PEAK / peak;
    for (let i = 0; i < length; i++) {
      samples[i] *= scale;
    }
  }

  return samples;
}

function encodeWavMono16(samples) {
  const dataSize = samples.length * 2;
  const buffer = Buffer.alloc(44 + dataSize);

  buffer.write("RIFF", 0);
  buffer.writeUInt32LE(36 + dataSize, 4);
  buffer.write("WAVE", 8);
  buffer.write("fmt ", 12);
  buffer.writeUInt32LE(16, 16);
  buffer.writeUInt16LE(1, 20);
  buffer.writeUInt16LE(1, 22);
  buffer.writeUInt32LE(SAMPLE_RATE, 24);
  buffer.writeUInt32LE(SAMPLE_RATE * 2, 28);
  buffer.writeUInt16LE(2, 32);
  buffer.writeUInt16LE(16, 34);
  buffer.write("data", 36);
  buffer.writeUInt32LE(dataSize, 40);

  for (let i = 0; i < samples.length; i++) {
    const clamped = Math.max(-MAX_PEAK, Math.min(MAX_PEAK, samples[i]));
    buffer.writeInt16LE(Math.round(clamped * 32767), 44 + i * 2);
  }

  return buffer;
}

function fmSine(t, carrierFreq, modFreq, modIndex) {
  return Math.sin(
    2 * Math.PI * carrierFreq * t + modIndex * Math.sin(2 * Math.PI * modFreq * t)
  );
}

const sounds = {
  // Yükselen iki tonlu parlak açılış
  "open.wav": synthTone(0.34, (t, dur) => {
    const n1 = envelope(t, 0.16, 0.008, 0.06) * Math.exp(-t * 8) *
      fmSine(t, 587.33, 1174.66, 0.25);
    const t2 = t - 0.11;
    const n2 = t2 >= 0
      ? envelope(t2, dur - 0.11, 0.008, 0.08) * Math.exp(-t2 * 7) *
        (0.75 * fmSine(t2, 880, 1760, 0.2) + 0.25 * Math.sin(2 * Math.PI * 1318.5 * t2))
      : 0;
    return 0.45 * (n1 + n2);
  }),

  // Çok kısa hafif blip
  "think.wav": synthTone(0.16, (t, dur) => {
    const env = envelope(t, dur, 0.006, 0.05) * Math.exp(-t * 18);
    const freq = 720 + 160 * (t / dur);
    return 0.42 * env * Math.sin(2 * Math.PI * freq * t);
  }),

  // Yükselen tatlı iki nota
  "success.wav": synthTone(0.38, (t, dur) => {
    const n1 = envelope(t, 0.18, 0.008, 0.06) * Math.exp(-t * 9) *
      Math.sin(2 * Math.PI * 659.25 * t);
    const t2 = t - 0.12;
    const n2 = t2 >= 0
      ? envelope(t2, dur - 0.12, 0.008, 0.09) * Math.exp(-t2 * 6.5) *
        (0.8 * Math.sin(2 * Math.PI * 987.77 * t2) + 0.2 * Math.sin(2 * Math.PI * 1975.53 * t2))
      : 0;
    return 0.48 * (n1 + n2);
  }),

  // Alçalan yumuşak iki nota
  "error.wav": synthTone(0.42, (t, dur) => {
    const n1 = envelope(t, 0.19, 0.01, 0.07) * Math.exp(-t * 7) *
      fmSine(t, 392.0, 196.0, 0.25);
    const t2 = t - 0.14;
    const n2 = t2 >= 0
      ? envelope(t2, dur - 0.14, 0.01, 0.1) * Math.exp(-t2 * 6) *
        fmSine(t2, 293.66, 146.83, 0.2)
      : 0;
    return 0.46 * (n1 + n2);
  }),

  // Dikkat çeken ama sert olmayan tek ping
  "confirm.wav": synthTone(0.28, (t, dur) => {
    const env = envelope(t, dur, 0.006, 0.09) * Math.exp(-t * 10);
    return 0.5 * env * fmSine(t, 1046.5, 2093.0, 0.18 * Math.exp(-t * 14));
  }),
};

fs.mkdirSync(OUT_DIR, { recursive: true });

for (const [filename, samples] of Object.entries(sounds)) {
  const filePath = path.join(OUT_DIR, filename);
  fs.writeFileSync(filePath, encodeWavMono16(samples));
}
