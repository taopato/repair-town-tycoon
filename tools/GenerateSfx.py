"""Generates Repair Town's original UI and gameplay sound effects (V42).

All sounds are synthesised here from sine partials, filtered noise and envelopes: no samples or recordings.
Output: game/Assets/_Game/Resources/Audio/Sfx*.wav (44.1 kHz, 16-bit mono).
Usage: python tools/GenerateSfx.py
"""
import math
import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "game", "Assets", "_Game", "Resources", "Audio")


def t_axis(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def env(t, attack, decay):
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / decay)


def bell(freq, seconds, decay, partials=((1, 1.0), (2.0, 0.45), (3.01, 0.22), (4.2, 0.12)), attack=0.002):
    t = t_axis(seconds)
    s = np.zeros_like(t)
    for ratio, amp in partials:
        s += amp * np.sin(2 * math.pi * freq * ratio * t) * np.exp(-t / (decay / ratio ** 0.6))
    return s * np.clip(t / attack, 0, 1)


def noise(seconds, seed=1):
    return np.random.default_rng(seed).standard_normal(int(RATE * seconds))


def lowpass(x, cutoff):
    # One-pole low-pass, applied twice for a softer slope.
    k = math.exp(-2 * math.pi * cutoff / RATE)
    for _ in range(2):
        y = np.empty_like(x)
        acc = 0.0
        for i, v in enumerate(x):
            acc = (1 - k) * v + k * acc
            y[i] = acc
        x = y
    return x


def place(track, clip, at):
    start = int(at * RATE)
    end = min(len(track), start + len(clip))
    track[start:end] += clip[: end - start]


def save(name, signal, peak=0.82):
    signal = signal - np.mean(signal)
    m = np.max(np.abs(signal)) or 1.0
    signal = signal / m * peak
    fade = int(0.004 * RATE)
    signal[-fade:] *= np.linspace(1, 0, fade)
    data = (signal * 32767).astype("<i2").tobytes()
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print("wrote", os.path.normpath(path), round(len(signal) / RATE, 2), "s")


def button_tap():
    # A soft wooden "tok": short filtered click plus a quick high body.
    t = t_axis(0.09)
    body = np.sin(2 * math.pi * 1180 * t) * env(t, 0.001, 0.012)
    click = lowpass(noise(0.09, 3), 3500) * env(t, 0.0005, 0.006) * 0.8
    return body * 0.7 + click


def door_bell():
    # Two-note shop bell (E6 then C#6) with metallic partials.
    track = np.zeros(int(RATE * 0.9))
    place(track, bell(1318.5, 0.8, 0.28), 0.0)
    place(track, bell(1108.7, 0.75, 0.30) * 0.85, 0.11)
    return track


def coin():
    # Bright clink: two detuned high bells and a tiny noise tick.
    track = np.zeros(int(RATE * 0.5))
    place(track, bell(2093.0, 0.45, 0.10, ((1, 1), (2.76, 0.5), (5.4, 0.25))), 0.0)
    place(track, bell(2637.0, 0.4, 0.09, ((1, 1), (2.76, 0.4), (5.4, 0.2))) * 0.8, 0.045)
    tick = lowpass(noise(0.02, 7), 6000) * env(t_axis(0.02), 0.0003, 0.004)
    place(track, tick * 0.5, 0.0)
    return track


def repair_done():
    # Rising sparkle: C6 E6 G6 quick bells.
    track = np.zeros(int(RATE * 0.75))
    for i, f in enumerate((1046.5, 1318.5, 1568.0)):
        place(track, bell(f, 0.55, 0.16) * (0.75 + 0.12 * i), i * 0.065)
    return track


def milestone():
    # Short fanfare: arpeggio G5 C6 E6 G6 then a held C7 chord shimmer.
    track = np.zeros(int(RATE * 1.4))
    notes = (783.99, 1046.5, 1318.5, 1568.0)
    for i, f in enumerate(notes):
        place(track, bell(f, 0.6, 0.18), i * 0.085)
    t = t_axis(1.0)
    chord = sum(np.sin(2 * math.pi * f * t) for f in (1046.5, 1318.5, 1568.0, 2093.0))
    chord *= env(t, 0.03, 0.35) * 0.35 * (1 + 0.08 * np.sin(2 * math.pi * 6 * t))
    place(track, chord, 0.36)
    return track


def chest_open():
    # Airy whoosh up, a wooden thump, then a glittering chime.
    track = np.zeros(int(RATE * 1.2))
    t = t_axis(0.35)
    sweep = lowpass(noise(0.35, 11), 1800) * np.sin(math.pi * t / 0.35) ** 2 * 0.9
    place(track, sweep, 0.0)
    thump_t = t_axis(0.18)
    thump = np.sin(2 * math.pi * 140 * thump_t * (1 - 0.4 * thump_t)) * env(thump_t, 0.002, 0.05)
    place(track, thump, 0.30)
    for i, f in enumerate((1568.0, 2093.0, 2637.0, 3136.0)):
        place(track, bell(f, 0.6, 0.14) * 0.55, 0.34 + i * 0.05)
    return track


def whoosh():
    # Panel slide: brief soft air sweep.
    t = t_axis(0.22)
    s = lowpass(noise(0.22, 5), 2500) * np.sin(math.pi * t / 0.22) ** 1.5
    return s


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    save("SfxTap", button_tap(), 0.55)
    save("SfxDoorBell", door_bell(), 0.6)
    save("SfxCoin", coin(), 0.7)
    save("SfxRepairDone", repair_done(), 0.7)
    save("SfxMilestone", milestone(), 0.75)
    save("SfxChest", chest_open(), 0.75)
    save("SfxWhoosh", whoosh(), 0.45)
