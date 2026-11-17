#!/usr/bin/env python3
"""Synthesize placeholder sound effects (no samples, no AI). python3 Tools/gen_sfx.py
Every clip gets a 5 ms fade in/out so edges don't click. Output: Assets/Audio/*.wav (mono, 44.1 kHz, 16-bit).
"""
import wave
from pathlib import Path
import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/Audio"
rng = np.random.default_rng(2026)

def t(dur): return np.arange(int(SR * dur)) / SR

def sweep(f0, f1, dur, shape="sine"):
    tt = t(dur)
    f = np.geomspace(f0, f1, len(tt))
    phase = 2 * np.pi * np.cumsum(f) / SR
    if shape == "square": return np.sign(np.sin(phase)) * 0.6
    if shape == "tri": return 2 / np.pi * np.arcsin(np.sin(phase))
    return np.sin(phase)

def env(x, attack=0.005, decay_pow=2.0):
    n = len(x); e = (1 - np.linspace(0, 1, n)) ** decay_pow
    a = int(SR * attack); e[:a] *= np.linspace(0, 1, a)
    return x * e

def fade(x, ms=5):
    n = int(SR * ms / 1000); x = x.copy()
    x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n)
    return x

def noise(dur): return rng.uniform(-1, 1, int(SR * dur))

def lowpass(x, a=0.15):
    y = np.zeros_like(x); acc = 0.0
    for i, v in enumerate(x): acc += a * (v - acc); y[i] = acc
    return y

def mix(*parts):
    n = max(len(p) for p in parts); out = np.zeros(n)
    for p in parts: out[:len(p)] += p
    return out

def write(name, x, gain=0.8):
    if not name.startswith("music"):
        x = fade(x)
    x = x / (np.max(np.abs(x)) + 1e-9) * gain
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())

def notes(freqs, each=0.12, overlap=0.02, shape="square"):
    parts = []
    for i, f in enumerate(freqs):
        seg = env(sweep(f, f, each + overlap, shape), decay_pow=1.2)
        parts.append(np.concatenate([np.zeros(int(SR * i * each)), seg]))
    return mix(*parts)

def music_loop():
    """8-bar synthwave-ish loop in A minor (Am F C G), 112 bpm, exactly loopable."""
    bpm = 112
    beat = 60 / bpm
    bars = 8
    n = int(SR * beat * 4 * bars)
    out = np.zeros(n)
    tt = np.arange(n) / SR

    def place(sig, start):
        i = int(start * SR)
        j = min(n, i + len(sig))
        out[i:j] += sig[: j - i]

    def tone(f, dur, shape, decay=3.0):
        t = np.arange(int(SR * dur)) / SR
        ph = 2 * np.pi * f * t
        if shape == "tri":
            w = 2 / np.pi * np.arcsin(np.sin(ph))
        elif shape == "pulse":
            w = np.where(np.sin(ph) > 0.3, 1.0, -1.0) * 0.6
        else:
            w = np.sin(ph)
        e = np.exp(-decay * t)
        a = min(len(w), int(SR * 0.004))
        e[:a] *= np.linspace(0, 1, a)
        return w * e

    A2, F2, C3, G2 = 110.0, 87.31, 130.81, 98.0
    chords = [  # root, triad (Hz)
        (A2, [220.0, 261.63, 329.63]),
        (F2, [174.61, 220.0, 261.63]),
        (C3, [261.63, 329.63, 392.0]),
        (G2, [196.0, 246.94, 293.66]),
    ]
    for bar in range(bars):
        root, triad = chords[bar % 4]
        t0 = bar * 4 * beat
        # Bass: eighth notes on the root, octave pop on the off-beats.
        for k in range(8):
            f = root * (2 if k % 2 else 1)
            place(tone(f, beat * 0.45, "tri", 6) * 0.55, t0 + k * beat / 2)
        # Arp: sixteenths over the triad, up an octave.
        pattern = [0, 1, 2, 1, 0, 2, 1, 2]
        for k in range(16):
            f = triad[pattern[k % 8]] * 2
            place(tone(f, beat * 0.22, "pulse", 14) * 0.18, t0 + k * beat / 4)
        # Pad: soft sine chord across the bar.
        for f in triad:
            pad = tone(f, beat * 4, "sine", 0.4) * 0.07
            place(pad, t0)
        # Drums: kick on 1 and 3, snare on 2 and 4, hats on eighths.
        for b in range(4):
            if b % 2 == 0:
                kt = np.arange(int(SR * 0.25)) / SR
                kick = np.sin(2 * np.pi * (50 + 90 * np.exp(-kt * 30)) * kt) * np.exp(-kt * 12)
                place(kick * 0.9, t0 + b * beat)
            else:
                sn = lowpass(noise(0.18), 0.5) * np.exp(-np.arange(int(SR * 0.18)) / SR * 22)
                place(sn * 0.35, t0 + b * beat)
        for k in range(8):
            hat = noise(0.04) * np.exp(-np.arange(int(SR * 0.04)) / SR * 90)
            hat = hat - lowpass(hat, 0.3)
            place(hat * (0.18 if k % 2 else 0.1), t0 + k * beat / 2)
    # Tame clicks at the loop seam.
    f = int(SR * 0.003)
    out[:f] *= np.linspace(0, 1, f)
    out[-f:] *= np.linspace(1, 0, f)
    return out

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    write("sfx_shoot", env(sweep(1400, 500, 0.09, "square"), decay_pow=2.5), 0.45)
    write("sfx_hit", mix(env(lowpass(noise(0.07), 0.4), decay_pow=3), env(sweep(320, 180, 0.07), decay_pow=2) * 0.7), 0.6)
    write("sfx_enemy_die", mix(env(lowpass(noise(0.35), 0.12), decay_pow=2), env(sweep(600, 80, 0.3, "tri"), decay_pow=1.5) * 0.8), 0.75)
    write("sfx_player_hurt", env(sweep(260, 90, 0.25, "square"), decay_pow=1.3), 0.6)
    write("sfx_form_up", env(sweep(440, 880, 0.12, "tri"), decay_pow=1.5), 0.45)
    write("sfx_form_down", env(sweep(880, 440, 0.12, "tri"), decay_pow=1.5), 0.4)
    write("sfx_ui_click", env(lowpass(noise(0.02), 0.5), decay_pow=1.5), 0.4)
    write("sfx_win", notes([523.25, 659.25, 783.99, 1046.5], 0.12), 0.6)
    write("sfx_lose", notes([392.0, 329.63, 261.63], 0.18, shape="tri"), 0.6)
    # Symbols and pickups
    crushed = sweep(180, 950, 0.32, "square"); crushed = np.repeat(crushed[::12], 12)[:len(crushed)]
    write("sfx_symbol", env(crushed, attack=0.02, decay_pow=1.2), 0.55)
    wn = lowpass(noise(0.24), 0.25); write("sfx_swing", wn * np.sin(np.linspace(0, np.pi, len(wn))) ** 2, 0.6)
    write("sfx_zap", env(mix(sweep(110, 90, 0.16, "square") * 0.7, lowpass(noise(0.16), 0.6) * 0.5), decay_pow=1.5), 0.5)
    write("sfx_coin", notes([987.77, 1318.5], 0.07, shape="tri"), 0.5)
    write("sfx_steal", notes([1318.5, 659.25], 0.08, shape="square"), 0.5)
    dn = lowpass(noise(0.18), 0.35); write("sfx_dash", mix(dn * np.sin(np.linspace(0, np.pi, len(dn))), env(sweep(700, 200, 0.18), decay_pow=2) * 0.6), 0.55)
    write("sfx_summon", notes([220.0, 329.63, 440.0], 0.07, shape="tri"), 0.5)
    write("sfx_burst", env(sweep(700, 280, 0.12, "square"), decay_pow=2.2), 0.4)
    write("sfx_powerup", notes([523.25, 783.99, 1046.5, 1567.98], 0.06, shape="sine"), 0.6)

    write("music_loop", music_loop(), 0.55)

    # Ambient bed: brown noise room tone + slow low sine swell, loopable (crossfaded ends).
    dur = 6.0
    brown = np.cumsum(noise(dur)); brown -= np.convolve(brown, np.ones(4410) / 4410, mode="same")
    swell = np.sin(2 * np.pi * 55 * t(dur)) * (0.5 + 0.5 * np.sin(2 * np.pi * t(dur) / dur))
    bed = brown / np.max(np.abs(brown)) * 0.6 + swell * 0.25
    xf = int(SR * 0.5); bed[:xf] = bed[:xf] * np.linspace(0, 1, xf) + bed[-xf:] * np.linspace(1, 0, xf); bed = bed[:-xf]
    write("amb_bed", bed, 0.35)
    print("wrote", sorted(p.name for p in OUT.glob("*.wav")))

if __name__ == "__main__":
    main()
