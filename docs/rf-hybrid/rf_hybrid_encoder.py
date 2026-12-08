#!/usr/bin/env python3
"""A reference transmitter for RF-Hybrid, written from docs/RF_HYBRID_SPEC.md.

It turns a picture into the sound RFpix sends in RF-Hybrid, as a 48 kHz WAV file. RFpix's own
transmitter is C# (src/RFpix/Hybrid); this one is independent, to show that the specification is
complete. Its sound matches RFpix's own to within rounding, and RFpix decodes the WAV files it makes.

    python3 rf_hybrid_encoder.py picture.png picture.wav --speed 2 --call N0CALL
    python3 rf_hybrid_encoder.py --vectors          # print the check values in the spec, section 12
    python3 rf_hybrid_encoder.py --example example.wav    # the example transmission (section 12.3)

Needs Python 3.8 or later, numpy, and Pillow to read the picture (pip install numpy pillow). The
picture is fitted to the speed's size first (filling the frame, the edges that don't fit cut off), as
RFpix's "Fill the frame" does roughly: RFpix's own fitting is not part of the signal. The error-
correction table (ldpc-rate-1-2.txt) is RF-FM+'s, read from ../rfpix-fm. Section numbers below are
the spec's.
"""
import argparse, math, os, sys, wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))

# ---- 4. The sound: tones and symbols ----
RATE, N, GUARD = 48000, 1024, 192
SYMBOL = N + GUARD
FIRST, LAST, MID = 7, 57, 32
CARRIERS = list(range(FIRST, LAST + 1))
SYNC_SYMBOLS = 2
LEVEL, CLIP_DB = 0.175, 8.0        # RFpix's average level and peak limit (section 4, not part of the definition)


def is_pilot(k, s):
    """5. Tone k carries a pilot in data symbol s."""
    return k in (FIRST, MID, LAST) or (k - FIRST - s) % 4 == 0


# ---- 6. The speeds: id -> (width, height, seconds, repeats) ----
SPEEDS = {1: (320, 240, 20, 6), 2: (640, 496, 60, 8), 3: (800, 616, 90, 8),
          4: (320, 240, 40, 12), 5: (640, 496, 120, 16)}
# The weak-path speeds (DD20W, DD60W; RFpix 0.9.0): id -> (fill, peak cut in dB). Fill is part of the signal
# (section 9.1); the peak cut is RFpix's own (section 4, not part of the definition). The others: (1, 0).
WEAK = {4: (0.75, 6.0), 5: (0.75, 6.0)}


def data_symbols(speed):
    return int(SPEEDS[speed][2] * RATE / SYMBOL) - SYNC_SYMBOLS


# ---- Appendix A: .NET's seeded System.Random ----
class NetRandom:
    MBIG, MSEED = 2147483647, 161803398

    def __init__(self, seed):
        sa = [0] * 56
        mj = self.MSEED - abs(seed)
        sa[55] = mj
        mk, ii = 1, 0
        for _ in range(1, 55):
            ii = (ii + 21) % 55
            sa[ii] = mk
            mk = mj - mk
            if mk < 0:
                mk += self.MBIG
            mj = sa[ii]
        for _ in range(4):
            for i in range(1, 56):
                sa[i] -= sa[1 + (i + 30) % 55]
                if sa[i] < 0:
                    sa[i] += self.MBIG
        self.sa, self.inext, self.inextp = sa, 0, 21

    def _sample(self):
        self.inext = self.inext + 1 if self.inext < 55 else 1
        self.inextp = self.inextp + 1 if self.inextp < 55 else 1
        r = self.sa[self.inext] - self.sa[self.inextp]
        if r == self.MBIG:
            r -= 1
        if r < 0:
            r += self.MBIG
        self.sa[self.inext] = r
        return r

    def next(self, n):
        """A whole number from 0 to n-1, as .NET's Random.Next(n)."""
        return int(self._sample() * (1.0 / self.MBIG) * n)


# ---- 5. Sync, pilots and their signs ----
def known_values(seed):
    r = NetRandom(seed)
    return {k: np.exp(1j * (np.pi / 4 + np.pi / 2 * r.next(4))) for k in CARRIERS}


SYNC = known_values(9201)
PILOT_BASE = known_values(9202)


def pilot_signs(speed, n=20000):
    r = NetRandom(9205 + 7919 * speed)
    return [1 if r.next(2) == 0 else -1 for _ in range(n)]


# ---- 7. The picture as numbers: brightness and colour, the wavelet, the chunks ----
def to_planes(rgb):
    """Brightness Y (full size, centred on 0) and colour Cb, Cr (half size: each the average of 2 x 2 pixels)."""
    r, g, b = (rgb[:, :, i].astype(float) for i in range(3))
    y = 0.299 * r + 0.587 * g + 0.114 * b - 128
    cb = -0.168736 * r - 0.331264 * g + 0.5 * b
    cr = 0.5 * r - 0.418688 * g - 0.081312 * b
    def half(p):
        return 0.25 * (p[0::2, 0::2] + p[0::2, 1::2] + p[1::2, 0::2] + p[1::2, 1::2])
    return [y, half(cb), half(cr)]


A, B, G, D, K = -1.586134342059924, -0.052980118572961, 0.882911075530934, 0.443506852043971, 1.230174104914001


def levels(w, h):
    l = 0
    while l < 5 and (w >> (l + 1)) << (l + 1) == w and (h >> (l + 1)) << (l + 1) == h and (w >> (l + 1)) >= 8 and (h >> (l + 1)) >= 8:
        l += 1
    return l


def _step(v, parity, c):
    """One lifting step along the last axis: every value of this parity gets c x (its two neighbours),
    the ends mirrored."""
    n = v.shape[-1]
    left = np.empty_like(v)
    right = np.empty_like(v)
    left[..., 1:] = v[..., :-1]
    left[..., 0] = v[..., 1]
    right[..., :-1] = v[..., 1:]
    right[..., -1] = v[..., -2]
    idx = np.arange(parity, n, 2)
    v[..., idx] += c * (left[..., idx] + right[..., idx])


def _lift(v, forward):
    n = v.shape[-1]
    if forward:
        _step(v, 1, A); _step(v, 0, B); _step(v, 1, G); _step(v, 0, D)
        return np.concatenate([v[..., 0::2] / K, v[..., 1::2] * K], axis=-1)
    t = np.empty_like(v)
    t[..., 0::2] = v[..., :n // 2] * K
    t[..., 1::2] = v[..., n // 2:] / K
    _step(t, 0, -D); _step(t, 1, -G); _step(t, 0, -B); _step(t, 1, -A)
    return t


def wavelet_raw(x, forward):
    x = x.copy()
    h, w = x.shape
    lv = levels(w, h)
    order = range(lv) if forward else range(lv - 1, -1, -1)
    for l in order:
        cw, ch = w >> l, h >> l
        part = x[:ch, :cw]
        if forward:
            part = _lift(part.copy(), True)            # rows
            part = _lift(part.T.copy(), True).T        # then columns
        else:
            part = _lift(part.T.copy(), False).T       # columns
            part = _lift(part.copy(), False)           # then rows
        x[:ch, :cw] = part
    return x


def bands(w, h):
    lv = levels(w, h)
    out = [(0, 0, w >> lv, h >> lv)]
    for l in range(lv, 0, -1):
        bw, bh = w >> l, h >> l
        out += [(bw, 0, bw, bh), (0, bh, bw, bh), (bw, bh, bw, bh)]
    return out


_NORMS = {}


def norms(w, h):
    """Each band's scale: the size of the picture made from a single 1 in the middle of the band."""
    if (w, h) not in _NORMS:
        n = np.zeros((h, w))
        for x0, y0, bw, bh in bands(w, h):
            c = np.zeros((h, w))
            c[y0 + bh // 2, x0 + bw // 2] = 1
            n[y0:y0 + bh, x0:x0 + bw] = math.sqrt(float(np.sum(wavelet_raw(c, False) ** 2)))
        _NORMS[(w, h)] = n
    return _NORMS[(w, h)]


def net_round(v):
    """.NET's Math.Round: halves to even (Python's round does the same)."""
    return int(round(v))


def forward(plane):
    """The plane's average, sent digitally as round(average x 64), and its scaled wavelet frequencies."""
    h, w = plane.shape
    q = max(-32768, min(32767, net_round(sum(plane.ravel().tolist()) / plane.size * 64)))
    return wavelet_raw(plane - q / 64.0, True) * norms(w, h), q


CHUNK_W, CHUNK_H = 40, 31


def chunks(speed):
    """(plane, x0, x1, y0, y1) for every chunk, in order (section 7.3)."""
    w, h = SPEEDS[speed][:2]
    out = []
    for p, (pw, ph) in enumerate([(w, h), (w // 2, h // 2), (w // 2, h // 2)]):
        for x0, y0, bw, bh in bands(pw, ph):
            cx, cy = max(1, net_round(bw / CHUNK_W)), max(1, net_round(bh / CHUNK_H))
            for j in range(cy):
                for i in range(cx):
                    out.append((p, x0 + i * bw // cx, x0 + (i + 1) * bw // cx, y0 + j * bh // cy, y0 + (j + 1) * bh // cy))
    return out


def quantize_strength(mean_square):
    if mean_square <= 1e-9:
        return 0
    return max(0, min(127, net_round(2 * math.log2(mean_square)) + 20))


def strength(q):
    return 0.0 if q == 0 else 2.0 ** ((q - 20) / 2)


# ---- 8.2 The strengths packed tightly: an adaptive binary range coder (LZMA's) ----
class RangeEncoder:
    def __init__(self):
        self.out, self.low, self.range, self.cache, self.cache_size = [], 0, 0xFFFFFFFF, 0, 1

    def bit(self, probs, i, bit):
        p = probs[i]
        bound = (self.range >> 11) * p
        if bit == 0:
            self.range = bound
            probs[i] = p + ((2048 - p) >> 5)
        else:
            self.low += bound
            self.range -= bound
            probs[i] = p - (p >> 5)
        self._normalize()
        return bit

    def direct(self, bit):
        self.range >>= 1
        if bit:
            self.low += self.range
        self._normalize()
        return bit

    def _normalize(self):
        while self.range < (1 << 24):
            self.range = (self.range << 8) & 0xFFFFFFFF
            self._shift_low()

    def _shift_low(self):
        if (self.low & 0xFFFFFFFF) < 0xFF000000 or (self.low >> 32) != 0:
            temp = self.cache
            while True:
                self.out.append((temp + (self.low >> 32)) & 0xFF)
                temp = 0xFF
                self.cache_size -= 1
                if self.cache_size == 0:
                    break
            self.cache = (self.low >> 24) & 0xFF
        self.cache_size += 1
        self.low = (self.low & 0x00FFFFFF) << 8

    def flush(self):
        for _ in range(5):
            self._shift_low()


def code_strengths(qc, planes):
    """The rounded strengths, each as the change from the last chunk's, packed (section 8.2)."""
    enc = RangeEncoder()
    zero = [[1024, 1024], [1024, 1024]]
    more = [[1024] * 16, [1024] * 16]
    sign = [1024, 1024]
    last, last_zero = 10, 0
    for v, plane in zip(qc, planes):
        cls = 0 if plane == 0 else 1
        z = enc.bit(zero[cls], last_zero, 1 if v == 0 else 0)
        last_zero = z
        if z == 1:
            continue
        r = v - last
        m = abs(r)
        k = 0
        while k < 15:
            if enc.bit(more[cls], k, 1 if m > k else 0) == 0:
                break
            k += 1
        if k == 15:
            rest, bits = m - 15, 0
            while (rest + 1) >> (bits + 1) != 0:
                bits += 1
            nb = 0
            while enc.direct(1 if nb < bits else 0) == 1:
                nb += 1
            for b in range(nb - 1, -1, -1):
                enc.direct(((rest + 1) >> b) & 1)
        if m != 0:
            enc.bit(sign, cls, 1 if r < 0 else 0)
        last = v
    enc.flush()
    return enc.out


STEPS = [1, 2, 3, 4, 6, 8, 12, 16]
HEADER_BITS = 4 + 6 * (10 + 16)


def compact_blocks(speed):
    return max(1, math.ceil((len(chunks(speed)) * 3.5 + 3 * 16 + 3) / 1440))


def compact_bytes(speed):
    return (compact_blocks(speed) * 1440 - 3 * 16 - 3 - HEADER_BITS) // 8


def away_from_zero(v):
    return int(math.floor(abs(v) + 0.5)) * (1 if v >= 0 else -1)


def compact(q, speed, exact_only=False):
    """The finest step whose packed strengths fit: (step number, packed bytes, the strengths as sent).
    exact_only: only steps that divide every strength exactly (the second pass, section 8.2)."""
    planes = [c[0] for c in chunks(speed)]
    for si, f in enumerate(STEPS):
        if exact_only and any(v % f for v in q):
            continue
        qc = [0 if v == 0 else max(1, away_from_zero(v / f)) for v in q]
        data = code_strengths(qc, planes)
        if len(data) <= compact_bytes(speed):
            return si, data, [v * f for v in qc]
    raise ValueError("the strengths don't fit even at the coarsest step")


# ---- 8.1 The header characters ----
CHARS = " ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/-_.,+()&!?#@'=:;%$*<>[]^~\""


def text_bits(text, n):
    text = (text or '').strip().upper()
    out = []
    for i in range(n):
        c = CHARS.find(text[i]) if i < len(text) else 0
        if c < 0:
            c = CHARS.index('?')
        out += [(c >> b) & 1 for b in range(5, -1, -1)]
    return out


# ---- 8.3 Error correction: RF-FM+'s LDPC code, rate 1/2 ----
def _table(path):
    with open(path) as f:
        return [list(map(int, line.split())) for line in f if line.strip() and not line.startswith('#')]


LDPC_CHECKS = None


def ldpc_encode(data):
    """The 2880-bit block: the 1440 data bits as they are, then the parity bits (a staircase)."""
    global LDPC_CHECKS
    if LDPC_CHECKS is None:
        LDPC_CHECKS = _table(os.path.join(HERE, '..', 'rfpix-fm', 'ldpc-rate-1-2.txt'))
    parity, before = [], 0
    for check in LDPC_CHECKS:
        p = before
        for i in check:
            p ^= data[i]
        parity.append(p)
        before = p
    return list(data) + parity


# ---- 9. Cells ----
def data_cells(speed):
    return [(s, k) for s in range(data_symbols(speed)) for k in CARRIERS if not is_pilot(k, s)]


def cell_order(count):
    p = list(range(count))
    r = NetRandom(9203)
    for i in range(count - 1, 0, -1):
        j = r.next(i + 1)
        p[i], p[j] = p[j], p[i]
    return p


def hadamard(n=32):
    h = np.ones((1, 1))
    while h.shape[0] < n:
        h = np.block([[h, h], [h, -h]])
    return h / math.sqrt(n)


def transmission(rgb, speed, callsign='N0CALL', name='picture'):
    """The sound for a picture already the speed's size (an h x w x 3 array of 0-255), before the level is set."""
    w, h, seconds, repeats = SPEEDS[speed]
    assert rgb.shape[:2] == (h, w), 'fit the picture to the speed first'
    planes = to_planes(rgb)
    freq, dc = zip(*(forward(p) for p in planes))
    ch = chunks(speed)
    q = []
    for p, x0, x1, y0, y1 in ch:
        block = freq[p][y0:y1, x0:x1]
        q.append(quantize_strength(sum((block * block).ravel().tolist()) / block.size))
    q = compact(q, speed)[2]                     # pass 1: the strengths as the receiver will have them
    step, data, _ = compact(q, speed, exact_only=True)   # pass 2: the step and packing sent

    # 8.1-8.3: the digital part.
    bits = []
    for v in dc:
        bits += [(v >> b) & 1 for b in range(15, -1, -1)]
    bits += [(step >> b) & 1 for b in range(2, -1, -1)]
    bits += [0, 0, 0, 0]
    bits += text_bits(callsign, 10) + text_bits(name, 16)
    for byte in data:
        bits += [(byte >> b) & 1 for b in range(7, -1, -1)]
    blocks = compact_blocks(speed)
    bits += [0] * (blocks * 1440 - len(bits))
    once = []
    for b in range(blocks):
        once += ldpc_encode(bits[b * 1440:(b + 1) * 1440])
    coded = once * repeats

    # 9.1: the analog part.
    cells = data_cells(speed)
    meta_cells = repeats * blocks * 2880 // 2
    dims = 2 * (len(cells) - meta_cells)
    order = sorted((i for i in range(len(ch)) if q[i] > 0), key=lambda i: (-q[i], i))
    fill, peak_cut = WEAK.get(speed, (1.0, 0.0))
    room = int(dims * fill)                      # the kept chunks' room: all of D, or 3/4 at the weak-path speeds
    kept, used = [], 0
    for i in order:
        count = (ch[i][2] - ch[i][1]) * (ch[i][4] - ch[i][3])
        if used + count > room:
            break
        kept.append(i)
        used += count
    total = sum((ch[i][2] - ch[i][1]) * (ch[i][4] - ch[i][3]) * math.sqrt(strength(q[i])) for i in kept)
    c = math.sqrt(0.5 * dims / max(total, 1e-12))
    analog = np.zeros(dims)
    d = 0
    for i in kept:
        p, x0, x1, y0, y1 = ch[i]
        values = freq[p][y0:y1, x0:x1].ravel() * (c * strength(q[i]) ** -0.25)
        analog[d:d + values.size] = values
        d += values.size
    groups = dims // 32
    mixed = np.zeros(dims)
    mixed[:32 * groups] = (hadamard() @ analog[:32 * groups].reshape(32, groups)).T.ravel()

    # 9.2: onto the tones.
    values = np.zeros((data_symbols(speed), N), complex)
    order = cell_order(len(cells))
    hq = math.sqrt(0.5)
    for n, cell in enumerate(order):
        s, k = cells[cell]
        if n < meta_cells:
            values[s, k] = complex(hq if coded[2 * n] == 0 else -hq, hq if coded[2 * n + 1] == 0 else -hq)
        else:
            m = n - meta_cells
            values[s, k] = complex(mixed[2 * m], mixed[2 * m + 1])
    signs = pilot_signs(speed)
    for s in range(data_symbols(speed)):
        for k in CARRIERS:
            if is_pilot(k, s):
                values[s, k] = signs[s % len(signs)] * PILOT_BASE[k]

    data = [{k: values[s, k] for k in CARRIERS} for s in range(data_symbols(speed))]
    if peak_cut > 0:
        # RFpix's peak cut (section 4): each data symbol clipped at peak_cut dB above the data symbols' average level,
        # its tones measured again (off-band ones dropped, the pilots put back), three rounds or until nothing clips.
        power = sum(abs(v) ** 2 for cells_of in data for v in cells_of.values()) / len(data)
        limit = math.sqrt(2 * power) / N * 10 ** (peak_cut / 20)
        data = [cut_peaks(cells_of, s, limit, signs) for s, cells_of in enumerate(data)]
    symbols = [SYNC] * SYNC_SYMBOLS + data
    return np.concatenate([symbol_sound(cells_of) for cells_of in symbols])


def cut_peaks(cells, s, limit, signs, rounds=3):
    """Clip and filter one data symbol: its 1024 samples clipped at +-limit, the FFT of the clipped samples gives
    each tone's new value; tones outside 7-57 dropped, pilots put back exactly."""
    cells = dict(cells)
    for _ in range(rounds):
        spectrum = np.zeros(N, complex)
        for k, v in cells.items():
            spectrum[k] = v
        x = 2 * np.real(np.fft.ifft(spectrum))
        if not np.any(np.abs(x) > limit):
            break
        y = np.fft.fft(np.clip(x, -limit, limit))
        cells = {k: (signs[s % len(signs)] * PILOT_BASE[k] if is_pilot(k, s) else y[k]) for k in CARRIERS}
    return cells


def symbol_sound(cells):
    """One symbol: x[n] = (2/N) Re sum X_k exp(+j 2 pi k n / N), the last 192 samples repeated in front."""
    spectrum = np.zeros(N, complex)
    for k, v in cells.items():
        spectrum[k] = v
    body = 2 * np.real(np.fft.ifft(spectrum))      # numpy's ifft already divides by N
    return np.concatenate([body[-GUARD:], body])


def set_level(sound):
    """RFpix's level: RMS 0.175 of full scale, peaks clipped at 8 dB above that (section 4)."""
    sound = sound * (LEVEL / np.sqrt(np.mean(sound ** 2)))
    limit = LEVEL * 10 ** (CLIP_DB / 20)
    return np.clip(sound, -limit, limit)


def write_wav(path, sound):
    pcm = np.clip(np.round(sound * 32767), -32768, 32767).astype('<i2')
    with wave.open(path, 'wb') as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(pcm.tobytes())


def fit(path, speed):
    """The picture, filling the speed's frame (edges cut off), as an h x w x 3 array."""
    from PIL import Image
    w, h = SPEEDS[speed][:2]
    im = Image.open(path).convert('RGB')
    scale = max(w / im.width, h / im.height)
    im = im.resize((max(w, round(im.width * scale)), max(h, round(im.height * scale))), Image.LANCZOS)
    left, top = (im.width - w) // 2, (im.height - h) // 2
    return np.asarray(im.crop((left, top, left + w, top + h)), dtype=np.uint8)


def example_picture():
    """The picture of section 12.3: 320 x 240, pixel (x, y) = (x, y, (x + y) mod 256) as red, green, blue."""
    y, x = np.mgrid[0:240, 0:320]
    return np.stack([x % 256, y % 256, (x + y) % 256], axis=2).astype(np.uint8)


def quadrant(v):
    return int(round((np.angle(v) - np.pi / 4) / (np.pi / 2))) % 4


def vectors():
    r = NetRandom(9201)
    print('Random(9201).Next(4), the first 8 (the sync quadrants of tones 7-14):', [r.next(4) for _ in range(8)])
    print('Pilot-base quadrants, tones 7-14:', [quadrant(PILOT_BASE[k]) for k in range(7, 15)])
    for speed in SPEEDS:
        w, h, seconds, repeats = SPEEDS[speed]
        cells = len(data_cells(speed))
        blocks = compact_blocks(speed)
        meta = repeats * blocks * 1440
        print(f'Speed {speed} ({w} x {h}, {seconds} s): {data_symbols(speed)} data symbols, '
              f'{(SYNC_SYMBOLS + data_symbols(speed)) * SYMBOL} samples, {len(chunks(speed))} chunks, '
              f'{compact_bytes(speed)} bytes for the strengths, {cells} data cells, {blocks} digital block(s) x {repeats} '
              f'= {meta} cells, {2 * (cells - meta)} analog numbers')
        print(f'  pilot signs, data symbols 0-31: ' + ''.join('+' if v > 0 else '-' for v in pilot_signs(speed, 32)))
    print('Cell order (speed 1), the first 8:', cell_order(len(data_cells(1)))[:8])
    q, planes = [10, 12, 0, 0, 11, 40, 9, 0], [0, 0, 0, 0, 1, 1, 1, 1]
    print('Strengths', q, 'on planes', planes, 'packed:', code_strengths(q, planes))
    print('"n0call/p" as header characters:', [int(''.join(map(str, text_bits('n0call/p', 10)[6 * i:6 * i + 6])), 2) for i in range(10)])
    rgb = example_picture()
    planes = to_planes(rgb)
    print('Example picture (section 12.3): averages sent', [forward(p)[1] for p in planes])
    sound = transmission(rgb, 1, 'N0CALL', 'example')
    print('  %d samples; RMS before the level %.6f; samples 0-3:' % (len(sound), np.sqrt(np.mean(sound ** 2))),
          ', '.join('%.6f' % v for v in sound[:4]))
    first = sound[2 * SYMBOL + GUARD:][:N]
    x = np.fft.fft(first)       # the FFT of a symbol's N samples after its guard gives back X_k exactly
    print('  first data symbol, tones 7-10:', ', '.join('%.6f%+.6fj' % (v.real, v.imag) for v in x[7:11]))


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='RF-Hybrid reference transmitter')
    ap.add_argument('input', nargs='?', help='the picture to send (any format Pillow reads)')
    ap.add_argument('output', nargs='?', help='the WAV file to write')
    ap.add_argument('--speed', type=int, default=2, choices=sorted(SPEEDS), help='1: DD20 (320 x 240, 20 s); 2: DD60 (640 x 496, 60 s, the default); 3: DD90 (800 x 616, 90 s); '
                    '4: DD20W (320 x 240, 40 s, weak-path); 5: DD60W (640 x 496, 2:00, weak-path)')
    ap.add_argument('--call', default='N0CALL', help="the sender's callsign, sent in the digital part")
    ap.add_argument('--name', help="the picture's name, sent in the digital part (default: the file's name)")
    ap.add_argument('--raw', action='store_true', help="the input is already the speed's size: raw RGB bytes, no header")
    ap.add_argument('--vectors', action='store_true', help="print the spec's check values")
    ap.add_argument('--example', metavar='WAV', help="write the example transmission of section 12.3")
    a = ap.parse_args()
    if a.example:
        write_wav(a.example, set_level(transmission(example_picture(), 1, 'N0CALL', 'example')))
        print(f'{a.example}: the example, RF-Hybrid speed 1 (320 x 240), from N0CALL, named "example"')
        sys.exit(0)
    if a.vectors or not a.input:
        vectors()
        sys.exit(0)
    if not a.output:
        ap.error('give an output .wav file')
    w, h = SPEEDS[a.speed][:2]
    if a.raw:
        rgb = np.frombuffer(open(a.input, 'rb').read(), dtype=np.uint8).reshape(h, w, 3)
    else:
        rgb = fit(a.input, a.speed)
    name = a.name if a.name is not None else os.path.splitext(os.path.basename(a.input))[0]
    sound = set_level(transmission(rgb, a.speed, a.call, name))
    write_wav(a.output, sound)
    print(f'{a.output}: {len(sound) / RATE:.1f} seconds, RF-Hybrid speed {a.speed} ({w} x {h})')
