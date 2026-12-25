#!/usr/bin/env python3
"""Генератор звуков-заготовок игры: короткие эффекты и три зацикленных фона.

Звуки синтезируются: шум с огибающей, тоны с глиссандо, простые аккорды. Это заготовки до подбора готовых
бесплатных паков (DESIGN.md, 10): замена — подмена файлов и строк в data/audio/sound_bank.tres, без правки кода.

Только стандартная библиотека Python 3. Результат детерминирован: у каждого звука своё зерно (crc32 имени),
повторный запуск даёт байт-в-байт те же файлы.

Запуск из корня репозитория:
    python3 tools/gen_audio.py              # записать все файлы в assets/own/audio/
    python3 tools/gen_audio.py --out DIR    # записать в другую папку (для сравнения хешей)

После записи новых файлов: godot-mono --headless --path . --import (зацикливание музыки задано в её .import).
"""

import argparse
import math
import os
import random
import struct
import wave
import zlib

SR = 22050  # частота дискретизации, Гц: моно, 16 бит
TWO_PI = 2.0 * math.pi


# ---------------------------------------------------------------- основа

class Buf:
    """Буфер отсчётов. loop=True — запись за концом заворачивается в начало (бесшовный повтор музыки)."""

    def __init__(self, seconds, loop=False):
        self.n = int(round(seconds * SR))
        self.data = [0.0] * self.n
        self.loop = loop

    def add(self, i, v):
        if self.loop:
            self.data[i % self.n] += v
        elif 0 <= i < self.n:
            self.data[i] += v


def midi(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def env(t, dur, attack, decay, release=0.005):
    """Огибающая: линейная атака, экспоненциальный спад с постоянной decay (0 — без спада), короткий хвост в конце."""
    if t < 0.0 or t >= dur:
        return 0.0
    a = t / attack if attack > 0.0 and t < attack else 1.0
    d = math.exp(-(t - attack) / decay) if decay > 0.0 and t >= attack else 1.0
    r = (dur - t) / release if dur - t < release else 1.0
    return a * d * r


def wave_value(kind, phase):
    s = math.sin(phase)
    if kind == "sine":
        return s
    if kind == "soft_square":
        return math.tanh(3.0 * s) / math.tanh(3.0)
    if kind == "saw":
        # Несколько гармоник: мягкая пила без лишнего звона.
        return (s + math.sin(2 * phase) / 2 + math.sin(3 * phase) / 3 + math.sin(4 * phase) / 4
                + math.sin(5 * phase) / 5) * 0.6
    if kind == "organ":
        return (s + 0.5 * math.sin(2 * phase) + 0.25 * math.sin(3 * phase)) / 1.75
    raise ValueError(kind)


def tone(buf, start, dur, f0, f1=None, amp=0.5, kind="sine", attack=0.005, decay=0.0,
         vibrato=0.0, vib_rate=6.0, curve=1.0, release=0.01, tremolo=0.0, trem_rate=8.0):
    """Тон от f0 к f1 (глиссандо, curve — изгиб), с огибающей env."""
    if f1 is None:
        f1 = f0
    i0 = int(round(start * SR))
    count = int(round(dur * SR))
    phase = 0.0
    for k in range(count):
        t = k / SR
        x = t / dur
        f = f0 + (f1 - f0) * (x ** curve)
        if vibrato:
            f *= 1.0 + vibrato * math.sin(TWO_PI * vib_rate * t)
        phase += TWO_PI * f / SR
        e = env(t, dur, attack, decay, release)
        if tremolo:
            e *= 1.0 - tremolo * (0.5 + 0.5 * math.sin(TWO_PI * trem_rate * t))
        buf.add(i0 + k, amp * e * wave_value(kind, phase))


def noise(buf, rng, start, dur, amp=0.5, attack=0.002, decay=0.0, lowpass=1.0, highpass=False,
          sweep=None, release=0.01):
    """Шум с огибающей. lowpass — доля однополюсного фильтра (1 — без фильтра, меньше — глуше);
    sweep=(a, b) — фильтр меняется от a к b; highpass — оставить только верх (шум минус низ)."""
    i0 = int(round(start * SR))
    count = int(round(dur * SR))
    low = 0.0
    for k in range(count):
        t = k / SR
        a = lowpass if sweep is None else sweep[0] + (sweep[1] - sweep[0]) * (t / dur)
        w = rng.uniform(-1.0, 1.0)
        low += a * (w - low)
        v = (w - low) if highpass else low
        buf.add(i0 + k, amp * env(t, dur, attack, decay, release) * v)


def chord(buf, start, dur, notes, amp, kind="sine", attack=0.01, decay=0.0, release=0.05, detune=0.0):
    for i, m in enumerate(notes):
        f = midi(m) * (1.0 + detune * (i % 2 * 2 - 1))
        tone(buf, start, dur, f, amp=amp / len(notes) ** 0.5, kind=kind, attack=attack, decay=decay,
             release=release)


def finish(buf, peak):
    """Нормирует пик к peak (доля полной шкалы) и возвращает 16-битные отсчёты."""
    top = max(1e-9, max(abs(v) for v in buf.data))
    k = peak / top
    out = bytearray()
    for v in buf.data:
        s = int(round(v * k * 32767.0))
        s = max(-32768, min(32767, s))
        out += struct.pack("<h", s)
    return bytes(out)


def write_wav(path, frames):
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(frames)


def rng_for(name):
    # crc32, а не hash(): у строк hash() меняется от запуска к запуску.
    return random.Random(zlib.crc32(name.encode("utf-8")))


# ---------------------------------------------------------------- эффекты

def sfx_hit(r):
    b = Buf(0.18)
    tone(b, 0, 0.16, 140, 70, amp=0.8, attack=0.002, decay=0.05)
    noise(b, r, 0, 0.12, amp=0.6, decay=0.03, lowpass=0.35)
    return b


def sfx_hit_critical(r):
    b = Buf(0.4)
    tone(b, 0, 0.22, 160, 60, amp=0.9, attack=0.002, decay=0.07)
    noise(b, r, 0, 0.18, amp=0.7, decay=0.05, lowpass=0.5)
    for f, a in ((1250, 0.25), (1870, 0.18), (2630, 0.12)):
        tone(b, 0.01, 0.38, f, amp=a, attack=0.002, decay=0.12)
    return b


def sfx_arrow_hit(r):
    b = Buf(0.14)
    noise(b, r, 0, 0.1, amp=0.7, decay=0.025, lowpass=0.25)
    tone(b, 0, 0.08, 320, 180, amp=0.5, decay=0.03)
    return b


def sfx_magic_hit(r):
    b = Buf(0.32)
    tone(b, 0, 0.3, 1300, 520, amp=0.5, attack=0.003, decay=0.1, vibrato=0.02, vib_rate=30)
    tone(b, 0, 0.3, 650, 260, amp=0.35, attack=0.003, decay=0.1)
    noise(b, r, 0, 0.12, amp=0.25, decay=0.04, lowpass=0.6)
    return b


def sfx_bow_shot(r):
    b = Buf(0.3)
    tone(b, 0, 0.2, 230, 215, amp=0.5, kind="saw", attack=0.001, decay=0.05)
    noise(b, r, 0.01, 0.26, amp=0.45, attack=0.03, decay=0.08, sweep=(0.08, 0.5))
    return b


def sfx_magic_cast(r):
    b = Buf(0.45)
    tone(b, 0, 0.42, 380, 1150, amp=0.45, attack=0.03, decay=0.25, vibrato=0.03, vib_rate=11, curve=0.7)
    tone(b, 0.05, 0.38, 760, 2300, amp=0.18, attack=0.03, decay=0.2, curve=0.7)
    for k in range(6):
        tone(b, 0.05 + 0.055 * k, 0.08, 1800 + 250 * k, amp=0.12, attack=0.003, decay=0.03)
    return b


def sfx_shield_block(r):
    b = Buf(0.42)
    noise(b, r, 0, 0.04, amp=0.6, decay=0.01, lowpass=0.7)
    for f, a, d in ((520, 0.5, 0.12), (1240, 0.35, 0.09), (2110, 0.25, 0.06), (3020, 0.12, 0.04)):
        tone(b, 0, 0.4, f, amp=a, attack=0.001, decay=d)
    return b


def sfx_shield_break(r):
    b = Buf(0.75)
    noise(b, r, 0, 0.7, amp=0.8, decay=0.18, lowpass=0.55)
    tone(b, 0, 0.6, 300, 90, amp=0.6, kind="saw", decay=0.2)
    for f in (610, 1430, 2390):
        tone(b, 0, 0.5, f, f * 0.93, amp=0.2, decay=0.1)
    return b


def sfx_dodge_roll(r):
    # Короткий свист рывка: шум с открывающимся фильтром и низкий «шорох» снизу.
    b = Buf(0.34)
    noise(b, r, 0, 0.32, amp=0.7, attack=0.04, decay=0.09, sweep=(0.08, 0.55))
    tone(b, 0, 0.26, 180, 120, amp=0.25, attack=0.02, decay=0.08)
    return b


def sfx_barrier_raise(r):
    # Барьер поднят: восходящее мерцание и мягкий аккорд.
    b = Buf(0.6)
    tone(b, 0, 0.55, 420, 1260, amp=0.35, attack=0.04, decay=0.3, vibrato=0.02, vib_rate=14, curve=0.6)
    chord(b, 0.04, 0.52, [69, 76, 81], amp=0.35, kind="sine", attack=0.04, decay=0.25, release=0.08)
    noise(b, r, 0, 0.3, amp=0.12, attack=0.05, decay=0.1, lowpass=0.7, highpass=True)
    return b


def sfx_barrier_hit(r):
    # Удар о барьер: стеклянный звон без металла щита.
    b = Buf(0.36)
    noise(b, r, 0, 0.03, amp=0.35, decay=0.008, lowpass=0.8, highpass=True)
    for f, a, d in ((880, 0.4, 0.1), (1760, 0.3, 0.07), (2640, 0.18, 0.05)):
        tone(b, 0, 0.34, f, f * 0.98, amp=a, attack=0.001, decay=d, vibrato=0.01, vib_rate=20)
    return b


def sfx_barrier_break(r):
    # Барьер разбит: осыпающееся стекло и нисходящий тон.
    b = Buf(0.8)
    t = 0.0
    for k in range(8):
        tone(b, t, 0.12, r.uniform(1500, 3200), amp=0.18, attack=0.001, decay=0.04)
        t += r.uniform(0.03, 0.07)
    noise(b, r, 0, 0.6, amp=0.5, decay=0.15, lowpass=0.75, highpass=True)
    tone(b, 0, 0.7, 900, 240, amp=0.35, decay=0.25, curve=0.7)
    return b


def sfx_hero_hurt(r):
    b = Buf(0.26)
    tone(b, 0, 0.24, 190, 120, amp=0.7, kind="saw", attack=0.005, decay=0.09)
    noise(b, r, 0, 0.1, amp=0.4, decay=0.03, lowpass=0.3)
    return b


def sfx_hero_death(r):
    b = Buf(1.3)
    tone(b, 0, 1.25, 300, 70, amp=0.6, kind="saw", attack=0.01, decay=0.5, curve=0.6)
    chord(b, 0.1, 1.15, [57, 60, 64], amp=0.4, kind="organ", attack=0.05, decay=0.5, release=0.2)
    noise(b, r, 0, 0.2, amp=0.3, decay=0.06, lowpass=0.3)
    return b


def sfx_hero_revive(r):
    b = Buf(0.95)
    for k, m in enumerate((60, 64, 67, 72, 76)):
        tone(b, 0.08 * k, 0.6, midi(m), amp=0.35, kind="organ", attack=0.01, decay=0.25)
    tone(b, 0, 0.9, 400, 1600, amp=0.15, attack=0.2, decay=0.4, curve=0.5)
    return b


def sfx_enemy_death(r):
    b = Buf(0.6)
    t = 0.0
    for k in range(7):
        noise(b, r, t, 0.05, amp=0.55 - 0.05 * k, decay=0.012, lowpass=0.6)
        tone(b, t, 0.05, r.uniform(700, 1300), amp=0.25, decay=0.015)
        t += r.uniform(0.04, 0.08)
    tone(b, 0, 0.35, 160, 70, amp=0.45, decay=0.1)
    return b


def sfx_enemy_dash(r):
    b = Buf(0.42)
    noise(b, r, 0, 0.4, amp=0.7, attack=0.15, decay=0.12, sweep=(0.05, 0.35))
    tone(b, 0, 0.35, 110, 160, amp=0.3, attack=0.1, decay=0.12)
    return b


def sfx_ability_cast(r):
    b = Buf(0.55)
    noise(b, r, 0, 0.45, amp=0.35, attack=0.08, decay=0.12, sweep=(0.1, 0.6))
    chord(b, 0.03, 0.5, [64, 68, 71, 76], amp=0.45, kind="organ", attack=0.03, decay=0.2, release=0.08)
    return b


def sfx_coin(r):
    b = Buf(0.28)
    tone(b, 0, 0.08, midi(83), amp=0.45, kind="soft_square", decay=0.05)
    tone(b, 0.07, 0.2, midi(88), amp=0.45, kind="soft_square", decay=0.07)
    return b


def sfx_potion(r):
    b = Buf(0.42)
    t = 0.0
    for k in range(6):
        f = 400 + 90 * k + r.uniform(-30, 30)
        tone(b, t, 0.07, f, f * 1.6, amp=0.45, attack=0.005, decay=0.03)
        t += 0.055
    return b


def sfx_buff(r):
    b = Buf(0.62)
    tone(b, 0, 0.6, 300, 900, amp=0.3, attack=0.05, decay=0.3, curve=0.6)
    chord(b, 0.05, 0.55, [67, 71, 74, 79], amp=0.45, kind="organ", attack=0.05, decay=0.25, release=0.1)
    return b


def sfx_item_pickup(r):
    b = Buf(0.42)
    for k, m in enumerate((72, 76, 79)):
        tone(b, 0.06 * k, 0.3, midi(m), amp=0.45, kind="organ", attack=0.003, decay=0.1)
    return b


def sfx_level_up(r):
    b = Buf(1.25)
    for k, m in enumerate((60, 64, 67, 72)):
        tone(b, 0.1 * k, 0.35, midi(m), amp=0.4, kind="soft_square", attack=0.005, decay=0.15)
    chord(b, 0.42, 0.8, [72, 76, 79, 84], amp=0.55, kind="organ", attack=0.02, decay=0.35, release=0.2)
    return b


def sfx_ability_chosen(r):
    b = Buf(0.55)
    tone(b, 0, 0.3, midi(76), amp=0.45, kind="organ", decay=0.12)
    tone(b, 0.1, 0.45, midi(83), amp=0.45, kind="organ", decay=0.18)
    return b


def sfx_wave_start(r):
    b = Buf(1.05)
    tone(b, 0, 0.45, midi(50), amp=0.55, kind="saw", attack=0.06, decay=0.0, release=0.08)
    tone(b, 0.45, 0.6, midi(57), amp=0.6, kind="saw", attack=0.06, decay=0.4, release=0.15)
    tone(b, 0, 1.0, midi(38), amp=0.35, kind="organ", attack=0.05, decay=0.5, release=0.2)
    noise(b, r, 0, 0.15, amp=0.3, decay=0.05, lowpass=0.15)
    return b


def sfx_wave_cleared(r):
    b = Buf(0.95)
    chord(b, 0, 0.9, [65, 69, 72], amp=0.5, kind="organ", attack=0.02, decay=0.35, release=0.2)
    tone(b, 0.15, 0.7, midi(77), amp=0.3, kind="sine", decay=0.3)
    return b


def sfx_victory(r):
    b = Buf(1.6)
    for k, m in enumerate((60, 64, 67)):
        tone(b, 0.14 * k, 0.3, midi(m), amp=0.45, kind="soft_square", decay=0.12)
    chord(b, 0.45, 1.1, [60, 64, 67, 72], amp=0.6, kind="saw", attack=0.03, decay=0.6, release=0.3)
    tone(b, 0.45, 1.1, midi(48), amp=0.35, kind="organ", decay=0.6, release=0.3)
    return b


def sfx_defeat(r):
    b = Buf(1.6)
    for k, m in enumerate((64, 62, 60)):
        tone(b, 0.25 * k, 0.4, midi(m), amp=0.45, kind="organ", decay=0.2)
    chord(b, 0.75, 0.82, [45, 48, 52], amp=0.6, kind="saw", attack=0.03, decay=0.5, release=0.3)
    return b


def sfx_ui_click(r):
    b = Buf(0.05)
    tone(b, 0, 0.045, 1500, 1100, amp=0.6, attack=0.001, decay=0.012)
    noise(b, r, 0, 0.01, amp=0.25, decay=0.003, lowpass=0.8)
    return b


def sfx_ui_hover(r):
    b = Buf(0.05)
    tone(b, 0, 0.045, 880, amp=0.5, attack=0.002, decay=0.015)
    return b


def sfx_shop_buy(r):
    b = Buf(0.45)
    noise(b, r, 0, 0.08, amp=0.4, decay=0.02, highpass=True, lowpass=0.3)
    tone(b, 0.03, 0.12, midi(84), amp=0.4, kind="soft_square", decay=0.05)
    tone(b, 0.12, 0.3, midi(91), amp=0.4, kind="soft_square", decay=0.1)
    return b


def sfx_shop_sell(r):
    b = Buf(0.4)
    tone(b, 0, 0.12, midi(88), amp=0.4, kind="soft_square", decay=0.05)
    tone(b, 0.1, 0.28, midi(81), amp=0.4, kind="soft_square", decay=0.1)
    noise(b, r, 0.1, 0.1, amp=0.25, decay=0.03, highpass=True, lowpass=0.3)
    return b


def sfx_item_move(r):
    b = Buf(0.14)
    noise(b, r, 0, 0.12, amp=0.6, attack=0.01, decay=0.03, lowpass=0.12)
    tone(b, 0, 0.08, 220, 160, amp=0.3, decay=0.03)
    return b


# Комнаты бесконечного режима (шаг 14). Все три — в нижней полосе (шум с глухим фильтром, тоны не выше 160 Гц), чтобы не
# сливаться с тональными звуками хода захода (зачистка, выбор способности, начало волны) на 350–1000 Гц.

def sfx_doors_open(r):
    # Двери открылись: каменный скрежет створок и глухой удар, когда они встали.
    b = Buf(0.85)
    noise(b, r, 0, 0.62, amp=0.55, attack=0.12, decay=0.0, lowpass=0.05, release=0.12)
    for k in range(10):
        noise(b, r, 0.04 + 0.055 * k, 0.07, amp=0.22, decay=0.03, lowpass=0.18)
    tone(b, 0, 0.62, 68, 54, amp=0.3, kind="organ", attack=0.1, release=0.12)
    tone(b, 0.62, 0.22, 100, 45, amp=0.6, attack=0.002, decay=0.06, curve=0.4)
    noise(b, r, 0.62, 0.18, amp=0.4, decay=0.05, lowpass=0.12)
    return b


def sfx_doors_close(r):
    # Двери за спиной закрылись: тяжёлый короткий удар и дребезг.
    b = Buf(0.45)
    tone(b, 0, 0.4, 110, 40, amp=0.9, attack=0.002, decay=0.09, curve=0.4)
    noise(b, r, 0, 0.3, amp=0.6, decay=0.07, lowpass=0.12)
    noise(b, r, 0.07, 0.12, amp=0.2, decay=0.03, lowpass=0.3)
    return b


def sfx_room_transition(r):
    # Шаг в дверь: глухой порыв, который тянется под затемнением экрана.
    b = Buf(0.5)
    noise(b, r, 0, 0.48, amp=0.6, attack=0.22, decay=0.12, sweep=(0.03, 0.3))
    tone(b, 0, 0.45, 160, 90, amp=0.18, attack=0.18, decay=0.15)
    return b


SFX = {
    "hit": sfx_hit,
    "hit_critical": sfx_hit_critical,
    "arrow_hit": sfx_arrow_hit,
    "magic_hit": sfx_magic_hit,
    "bow_shot": sfx_bow_shot,
    "magic_cast": sfx_magic_cast,
    "shield_block": sfx_shield_block,
    "shield_break": sfx_shield_break,
    "dodge_roll": sfx_dodge_roll,
    "barrier_raise": sfx_barrier_raise,
    "barrier_hit": sfx_barrier_hit,
    "barrier_break": sfx_barrier_break,
    "hero_hurt": sfx_hero_hurt,
    "hero_death": sfx_hero_death,
    "hero_revive": sfx_hero_revive,
    "enemy_death": sfx_enemy_death,
    "enemy_dash": sfx_enemy_dash,
    "ability_cast": sfx_ability_cast,
    "coin": sfx_coin,
    "potion": sfx_potion,
    "buff": sfx_buff,
    "item_pickup": sfx_item_pickup,
    "level_up": sfx_level_up,
    "ability_chosen": sfx_ability_chosen,
    "wave_start": sfx_wave_start,
    "wave_cleared": sfx_wave_cleared,
    "doors_open": sfx_doors_open,
    "doors_close": sfx_doors_close,
    "room_transition": sfx_room_transition,
    "victory": sfx_victory,
    "defeat": sfx_defeat,
    "ui_click": sfx_ui_click,
    "ui_hover": sfx_ui_hover,
    "shop_buy": sfx_shop_buy,
    "shop_sell": sfx_shop_sell,
    "item_move": sfx_item_move,
}


# ---------------------------------------------------------------- музыка

def kick(b, t):
    tone(b, t, 0.18, 120, 45, amp=0.9, attack=0.001, decay=0.06, curve=0.4)


def snare(b, r, t, amp=0.45):
    noise(b, r, t, 0.14, amp=amp, decay=0.04, lowpass=0.7)
    tone(b, t, 0.08, 210, 180, amp=amp * 0.6, decay=0.03)


def hat(b, r, t, amp=0.12):
    noise(b, r, t, 0.035, amp=amp, decay=0.01, highpass=True, lowpass=0.25)


def tom(b, t, f, amp=0.6):
    tone(b, t, 0.3, f, f * 0.6, amp=amp, attack=0.002, decay=0.1)


def music_menu(r):
    # Спокойный фон меню и лагеря: 80 ударов в минуту, 8 тактов по 4 доли = 24 с.
    beat = 60.0 / 80.0
    bar = 4 * beat
    b = Buf(8 * bar, loop=True)
    chords = [(57, [57, 60, 64]), (53, [53, 57, 60]), (48, [55, 60, 64]), (55, [55, 59, 62]),
              (57, [57, 60, 64]), (53, [53, 57, 60]), (50, [53, 57, 62]), (52, [56, 59, 64])]
    for i, (root, notes) in enumerate(chords):
        t0 = i * bar
        # Пэд: длинный аккорд, хвост переходит в следующий такт (и через конец — в начало).
        chord(b, t0, bar * 1.15, notes, amp=0.32, kind="organ", attack=0.7, decay=0.0,
              release=0.9)
        tone(b, t0, bar * 0.95, midi(root - 24), amp=0.3, kind="sine", attack=0.05, decay=2.0, release=0.4)
        pattern = [0, 1, 2, 1, 0, 2, 1, 2]
        for k, p in enumerate(pattern):
            m = notes[p] + 12
            tone(b, t0 + k * beat / 2, 0.6, midi(m), amp=0.13, kind="sine", attack=0.005, decay=0.25,
                 release=0.05)
    return b


def music_battle(r):
    # Боевой фон: 120 ударов в минуту, 12 тактов = 24 с.
    beat = 0.5
    bar = 4 * beat
    b = Buf(12 * bar, loop=True)
    prog = [(50, [62, 65, 69]), (46, [62, 65, 70]), (48, [60, 64, 67]), (45, [61, 64, 69])]
    for i in range(12):
        root, notes = prog[i % 4]
        t0 = i * bar
        chord(b, t0, bar, notes, amp=0.2, kind="saw", attack=0.02, decay=1.2, release=0.1, detune=0.003)
        for k in range(8):
            octave = 12 if k % 4 == 3 else 0
            tone(b, t0 + k * beat / 2, beat / 2 * 0.9, midi(root - 12 + octave), amp=0.4, kind="saw",
                 attack=0.003, decay=0.12, release=0.02)
        for k in range(4):
            if k % 2 == 0:
                kick(b, t0 + k * beat)
            else:
                snare(b, r, t0 + k * beat)
        for k in range(8):
            hat(b, r, t0 + k * beat / 2, amp=0.1 if k % 2 else 0.14)
        # Мотив на втором такте каждой пары.
        if i % 2 == 1:
            line = [notes[2] + 12, notes[1] + 12, notes[2] + 12, notes[0] + 12 + 2]
            for k, m in enumerate(line):
                tone(b, t0 + k * beat, beat * 0.9, midi(m), amp=0.16, kind="soft_square", attack=0.01,
                     decay=0.25, release=0.03)
    return b


def music_boss(r):
    # Фон босса: 140 ударов в минуту, 12 тактов ≈ 20,6 с, тяжелее и тревожнее.
    beat = 60.0 / 140.0
    bar = 4 * beat
    b = Buf(12 * bar, loop=True)
    prog = [(40, [52, 55, 59]), (40, [52, 55, 58]), (36, [48, 52, 55]), (35, [47, 51, 54])]
    for i in range(12):
        root, notes = prog[i % 4]
        t0 = i * bar
        chord(b, t0, bar, [n + 12 for n in notes], amp=0.18, kind="saw", attack=0.05, decay=2.0, release=0.1,
              detune=0.004)
        tone(b, t0, bar, midi(notes[0] + 30), amp=0.06, kind="sine", attack=0.1, release=0.1,
             tremolo=0.8, trem_rate=4.0 / beat)
        for k in range(8):
            m = root - 12 + (12 if k % 2 else 0)
            tone(b, t0 + k * beat / 2, beat / 2 * 0.85, midi(m), amp=0.45, kind="saw", attack=0.002,
                 decay=0.1, release=0.02)
        for k in range(4):
            kick(b, t0 + k * beat)
            if k % 2 == 1:
                snare(b, r, t0 + k * beat, amp=0.5)
        for k in range(8):
            hat(b, r, t0 + k * beat / 2, amp=0.09)
        if i % 4 == 3:
            for k, f in enumerate((180, 150, 120, 95)):
                tom(b, t0 + 2 * beat + k * beat / 2, f)
    return b


MUSIC = {
    "music_menu": music_menu,
    "music_battle": music_battle,
    "music_boss": music_boss,
}


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    parser = argparse.ArgumentParser(description="Звуки-заготовки игры.")
    parser.add_argument("--out", default=os.path.join(root, "assets", "own", "audio"),
                        help="папка, внутри неё sfx/ и music/")
    args = parser.parse_args()

    for sub, table, peak in (("sfx", SFX, 0.89), ("music", MUSIC, 0.7)):
        folder = os.path.join(args.out, sub)
        os.makedirs(folder, exist_ok=True)
        for name, make in table.items():
            frames = finish(make(rng_for(name)), peak)
            path = os.path.join(folder, name + ".wav")
            write_wav(path, frames)
            print(f"{sub}/{name}.wav: {len(frames) // 2 / SR:.2f} с, {len(frames) + 44} байт")


if __name__ == "__main__":
    main()
