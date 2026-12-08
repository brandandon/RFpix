# RF-Hybrid: technical specification

**Version 2, for RFpix 0.9.0 and newer (December 2026).** Version 2 adds two weak-path speeds, DD20W and DD60W
(speed numbers 4 and 5); speeds 1 to 3 are unchanged from version 1 (RFpix 0.8.0 to 0.8.3), which ignores the new ones.

RF-Hybrid is RFpix's picture mode for HF (SSB). It is half digital and half analog: a picture's outline
(how strong each part of it is, its average colours, and who sent it) goes as tough, error-corrected
digital data, and its detail as analog levels on the tones of an OFDM signal. A weak or fading signal
gives a grainier picture rather than no picture, the way analog SSTV does, without sending every pixel
line by line. The idea comes from MIT's SoftCast (Jakubczak and Katabi, 2011).

This document describes it completely, so that anyone can recognize it on the air, see who is sending,
and receive the picture, without RFpix. It is the public documentation that FCC Part 97 asks for a new
digital technique (§97.309(a)(4)). Anyone may use it, in any program, free.

Everything here is checked against RFpix's own code:

- **The table** of sync and pilot values is in [rf-hybrid/sync-and-pilots.txt](rf-hybrid/sync-and-pilots.txt).
  The error-correction code is RF-FM+'s rate 1/2 code, [rfpix-fm/ldpc-rate-1-2.txt](rfpix-fm/ldpc-rate-1-2.txt).
- **A reference transmitter**, [rf-hybrid/rf_hybrid_encoder.py](rf-hybrid/rf_hybrid_encoder.py), written
  from this document (Python and numpy). Its sound matches RFpix's own to within rounding (about 3 parts in
  100 million of full scale at the first three speeds, on every picture tried; within one 16-bit step at the
  weak-path speeds, whose peak cut rounds slightly differently), and RFpix decodes the WAV files it
  makes.
- **An example transmission** made by the reference transmitter,
  [rf-hybrid/example-320x240.wav](rf-hybrid/example-320x240.wav) (section 12.3).
- **Tests** in RFpix's test suite ([HybridSpecTests.cs](../tests/RFpix.Tests/HybridSpecTests.cs)) fail if the
  code and this document ever differ: the table, the check values, and RFpix's own sound for the example
  against the example file.
- **RFpix's own transmitter and receiver** are open source (GPL-3.0), in [src/RFpix/Hybrid](../src/RFpix/Hybrid).

Sections 4 to 9 are the definition of the signal. Section 10 (receiving) is guidance only.

## Contents

1. [In brief](#1-in-brief)
2. [Recognizing it on the air](#2-recognizing-it-on-the-air)
3. [Station identification and callsigns](#3-station-identification-and-callsigns)
4. [The sound: tones and symbols](#4-the-sound-tones-and-symbols)
5. [The transmission: sync, pilots and data symbols](#5-the-transmission-sync-pilots-and-data-symbols)
6. [The speeds](#6-the-speeds)
7. [The picture as numbers](#7-the-picture-as-numbers)
8. [The digital part](#8-the-digital-part)
9. [The analog part, and onto the tones](#9-the-analog-part-and-onto-the-tones)
10. [Receiving (guidance)](#10-receiving-guidance)
11. [Notes on the rules](#11-notes-on-the-rules)
12. [Check values](#12-check-values)
- [Appendix A: the seeded random numbers](#appendix-a-the-seeded-random-numbers)
- [Appendix B: the range coder](#appendix-b-the-range-coder)
- [Appendix C: the files](#appendix-c-the-files)

## 1. In brief

| | |
| --- | --- |
| Kind of signal | OFDM (many tones side by side), carried as audio through an SSB voice transmitter |
| Audio band | 328 to 2672 Hz (tone centres): about **2.4 kHz** wide, an SSB filter's width |
| Tones | 51, one every 46.875 Hz; 3 always carry a known pilot (328, 1500, 2672 Hz), and every 4th of the rest in turn |
| Symbol | 25.3 ms (21.3 ms plus a 4 ms guard, for HF's echoes): **39.5 symbols a second on each tone** |
| What each tone carries | Digital part: QPSK. Analog part: two picture numbers a tone (its real and imaginary parts), not rounded to any grid |
| Error correction (digital part) | LDPC rate 1/2, 2880-bit blocks (RF-FM+'s code), the whole digital part sent 6 to 16 times on different tones |
| Picture coding | Brightness and colour (colour at half size), the CDF 9/7 wavelet (as JPEG 2000), in chunks; each chunk's strength digital, its detail analog |
| Speeds | DD20: 320 × 240 in 20 s; DD60: 640 × 496 in 60 s; DD90: 800 × 616 in 90 s (sizes of Robot 36, PD 120, PD 290); and for weak signals, DD20W: 320 × 240 in 40 s and DD60W: 640 × 496 in 2:00 |
| What it carries | One picture; the sender's callsign and the picture's name go in the digital part |
| Encryption | None. Every step is a published, fixed algorithm: nothing is secret, nothing depends on a key |
| Sound card rate | 48000 samples a second |

## 2. Recognizing it on the air

- **On a waterfall:** a flat-topped block of noise-like signal from about 330 Hz to 2.7 kHz, lasting 20,
  40, 60, 90 or 120 seconds, with three thin steady lines in it at about 328, 1500 and 2672 Hz (the pilots on
  every symbol). RFpix marks those three on its waterfall.
- **By ear:** a steady hiss, like other OFDM modes.
- **Automatically:** every symbol starts with a copy of its last 4 ms (the guard), so the sound matches
  itself 1024 samples later, in a pattern that comes round every 1216 samples (section 4). The speed is
  told by the pilots' signs, which change from symbol to symbol in each speed's own pattern (section 5).
- **Who it is:** the callsign is in the digital part (section 8.1), and RFpix sends it in CW after the
  picture too (section 3).

## 3. Station identification and callsigns

- **In the signal:** the digital part carries the sender's callsign (up to 10 characters) and the
  picture's name (up to 16), section 8.1. Anyone with this document can read them. They are sent 6 to 16
  times over with the rest of the digital part, so they come through on very weak signals.
- **In CW:** RFpix sends the operator's callsign in Morse code half a second after the picture (750 Hz,
  15 words per minute), unless the operator unticks it; for RF-Hybrid it is ticked to start with. This
  identifies the station by a method every listener can read without RFpix.

## 4. The sound: tones and symbols

The sound is made at **48000 samples a second**. A transmitter at another rate must resample it.

**Tones.** Tone number *k* is at *k* × 46.875 Hz (48000 / 1024). The signal uses tones *k* = 7 to 57
(328.1 to 2671.9 Hz), 51 in all.

**Symbols.** Each symbol gives every tone *k* a complex value *X*<sub>k</sub> (its amplitude and
phase). The symbol's 1024 samples are

> *x*[*n*] = (2 / 1024) × Re( Σ<sub>k=7..57</sub> *X*<sub>k</sub> e<sup>+j2πkn/1024</sup> ), for *n* = 0 to 1023

and it is sent as 1216 samples: its last 192 samples (the guard), then all 1024. That is, sample *i*
(0 to 1215) of the symbol is *x*[(*i* − 192) mod 1024]. Symbols follow one another with no gap, 25.33 ms
each.

**Level (not part of the definition).** RFpix scales each whole transmission so its RMS level is 0.175
of full scale, then clips the peaks at 8 dB above that (±0.4396 of full scale), which lets the
transmitter put out more average power. Other transmitters may set the level and peak limit as they
like; the receiver doesn't depend on them.

**Peak cut (not part of the definition).** At the weak-path speeds (DD20W, DD60W) RFpix also lowers each data
symbol's peaks before setting the level, so the average power can rise at the same peak power: with *P* the
average over the data symbols of Σ<sub>k</sub> |*X*<sub>k</sub>|<sup>2</sup> (pilots included), each data
symbol's samples *x*[*n*] are clipped at ±(√(2*P*) / 1024) × 10<sup>6/20</sup> (6 dB above their average
level); the clipped samples' FFT gives each tone's new value, Σ<sub>n</sub> *x*[*n*] e<sup>−j2πkn/1024</sup>;
tones outside 7 to 57 are dropped and the pilots put back exactly; and this is done three times, or until no
sample needs clipping. The distortion stays on the signal's own tones, so the signal is no wider. A receiver
doesn't need to know about it.

## 5. The transmission: sync, pilots and data symbols

A transmission is **2 sync symbols, then *S* data symbols** (*S* for each speed in section 6). The data
symbols are numbered *s* = 0 to *S* − 1.

**The known values** are all of the form e<sup>j(π/4 + *q*π/2)</sup>, that is (±1 ± j)/√2, for a
"quadrant" *q* = 0, 1, 2 or 3 (45°, 135°, 225°, 315°). The table
[rf-hybrid/sync-and-pilots.txt](rf-hybrid/sync-and-pilots.txt) gives, for every tone *k* from 7 to 57,
its sync quadrant and its pilot-base quadrant *P*<sub>k</sub>. (They come from .NET's seeded random
numbers, Appendix A: seed 9201 for the sync and 9202 for the pilot base, one `Next(4)` per tone from
*k* = 7 up. The table is the definition.)

**Sync symbols:** both carry the sync value on every tone 7 to 57.

**Pilots.** In data symbol *s*, tone *k* carries a pilot if

- *k* is 7, 32 or 57 (the **steady pilots**, on every symbol: the band's two edges and its middle), or
- (*k* − 7 − *s*) mod 4 = 0 (every 4th tone, moving one tone up each symbol: so each symbol has a pilot
  every 4 tones, for fast fading, and each tone one every 4 symbols, for slow fading).

A pilot's value is σ<sub>id</sub>(*s*) × *P*<sub>k</sub>: its pilot-base value times a sign that
changes from symbol to symbol in the speed's own pattern. σ<sub>id</sub>(*s*) for *s* = 0, 1, 2 … comes
from .NET's `Random(9205 + 7919 × id)` (Appendix A), *id* being the speed's number (section 6): one
`Next(2)` per symbol, **+1 for a 0 and −1 for a 1**. The pattern never repeats within a transmission,
so it also tells a receiver which symbol is which, and which speed.

**Data cells** are every (*s*, *k*) of the data symbols that isn't a pilot. Section 9.3 says what each
carries.

## 6. The speeds

| Speed | Number (*id*) | Picture | Nominal time | Data symbols (*S*) | Samples in all | Digital copies (*R*) | Chunks | Digital blocks (*B*) | Data cells (*C*) | Digital cells (*M*) | Analog numbers (*D*) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| DD20 | 1 | 320 × 240 | 20 s | 787 | 959424 (19.99 s) | 6 | 105 | 1 | 28332 | 8640 | 39384 |
| DD60 | 2 | 640 × 496 | 60 s | 2366 | 2879488 (59.99 s) | 8 | 384 | 1 | 85176 | 11520 | 147312 |
| DD90 | 3 | 800 × 616 | 90 s | 3550 | 4319232 (89.98 s) | 8 | 573 | 2 | 127800 | 23040 | 209520 |
| DD20W | 4 | 320 × 240 | 40 s | 1576 | 1918848 (39.98 s) | 12 | 105 | 1 | 56736 | 17280 | 78912 |
| DD60W | 5 | 640 × 496 | 120 s | 4734 | 5758976 (119.98 s) | 16 | 384 | 1 | 170424 | 23040 | 294768 |

- *S* = ⌊nominal seconds × 48000 / 1216⌋ − 2. Samples in all = (*S* + 2) × 1216.
- Chunks: section 7.5. *B* = max(1, ⌈(chunks × 3.5 + 51) / 1440⌉).
- *C*: the data cells of section 5. *M* = *R* × *B* × 1440 (each 2880-bit block on 1440 QPSK cells).
  *D* = 2 × (*C* − *M*).
- *R* was chosen so a picture comes through on very weak signals ("always a picture", Dan, Nov 22, 2026):
  8 at the two bigger sizes, 6 at 320 × 240, where the digital part takes a bigger share of the tones.
- **The weak-path speeds** (4 and 5, version 2) send DD20's and DD60's pictures in twice the time, with the
  digital part sent twice as often (*R* = 12 and 16) and a **fill** *f* = 0.75 (section 9.1): fewer chunks
  share the same power, so each comes through stronger. For speeds 1 to 3, *f* = 1. On RFpix's test bench
  (through a model of an SSB transmitter) they bring a picture through signals about 4 dB weaker than DD20
  and DD60, and a picture 1.5 to 3 dB cleaner wherever both arrive.
- Speed numbers 6 and up are spare. A receiver tells the speeds apart by their pilot signs.
- The names (DD20, DD20W, DD60, DD60W, DD90: the seconds on the air, W for weak-path) are what RFpix shows;
  they aren't sent. RFpix before 0.8.2 showed the first three as "320 x 240, 20 s", "640 x 496, 60 s" and
  "800 x 616, 90 s".

## 7. The picture as numbers

The picture must be exactly the speed's size, *w* × *h* pixels, each with red, green and blue values *R*,
*G*, *B* from 0 to 255. (How a picture of another shape is fitted to it, filling the frame or with
black bars, is up to the sender.)

### 7.1 Brightness and colour

Three planes, as JPEG makes them but centred on 0:

- **Y** (brightness), *w* × *h*: *Y* = 0.299 *R* + 0.587 *G* + 0.114 *B* − 128 for each pixel.
- **Cb** and **Cr** (colour), *w*/2 × *h*/2: each value is the average, over the 2 × 2 pixels at
  (2*i*, 2*j*) to (2*i* + 1, 2*j* + 1), of
  *Cb* = −0.168736 *R* − 0.331264 *G* + 0.5 *B* and *Cr* = 0.5 *R* − 0.418688 *G* − 0.081312 *B*.

The planes are taken in the order Y, Cb, Cr (planes 0, 1, 2). In each, value (*x*, *y*) is in column *x*
and row *y*.

### 7.2 The averages

For each plane, the average of all its values, *a*, is sent digitally as the whole number
*A* = round(64 *a*) (halves to the even number, as in all rounding here unless it says otherwise;
limited to −32768 … 32767). *A* / 64 is then taken off every value of the plane.

### 7.3 The wavelet

Each plane goes through the CDF 9/7 wavelet transform (the one JPEG 2000 uses), in two dimensions,
*L* levels deep:

- ***L***: the most levels, up to 5, such that after each level both sides are still whole numbers and at
  least 8. (In code: while *L* < 5 and *w* and *h* are both divisible by 2<sup>*L*+1</sup> and
  *w* / 2<sup>*L*+1</sup> ≥ 8 and *h* / 2<sup>*L*+1</sup> ≥ 8, add one to *L*.) Y at 320 × 240: 4 levels;
  its colour at 160 × 120: 3; at 640 × 496: 4 and 3; at 800 × 616: 3 and 2.
- **Level *l*** (*l* = 0 to *L* − 1) works on the top-left (*w* / 2<sup>*l*</sup>) × (*h* / 2<sup>*l*</sup>)
  of the plane: first each row of it, then each column, each with the one-dimensional transform below.
- **The one-dimensional transform** of *n* values *v*<sub>0</sub> … *v*<sub>n−1</sub> (*n* even): four
  lifting steps, then the two halves.
  1. every odd *i*: *v*<sub>i</sub> += α (*v*<sub>i−1</sub> + *v*<sub>i+1</sub>)
  2. every even *i*: *v*<sub>i</sub> += β (*v*<sub>i−1</sub> + *v*<sub>i+1</sub>)
  3. every odd *i*: *v*<sub>i</sub> += γ (*v*<sub>i−1</sub> + *v*<sub>i+1</sub>)
  4. every even *i*: *v*<sub>i</sub> += δ (*v*<sub>i−1</sub> + *v*<sub>i+1</sub>)
  5. out: *v*<sub>0</sub>/*K*, *v*<sub>2</sub>/*K*, … *v*<sub>n−2</sub>/*K* (the low half), then
     *v*<sub>1</sub>×*K*, *v*<sub>3</sub>×*K*, … *v*<sub>n−1</sub>×*K* (the high half).

  At the ends, a neighbour beyond the end is replaced by the neighbour on the other side
  (*v*<sub>−1</sub> = *v*<sub>1</sub>, *v*<sub>n</sub> = *v*<sub>n−2</sub>). Each step uses the values as the
  step before left them. α = −1.586134342059924, β = −0.052980118572961, γ = 0.882911075530934,
  δ = 0.443506852043971, *K* = 1.230174104914001.
- **The inverse** (for section 7.4 and for receiving) undoes it: levels *L* − 1 down to 0, each first the
  columns, then the rows; in one dimension, *v*<sub>2i</sub> = low<sub>i</sub> × *K* and
  *v*<sub>2i+1</sub> = high<sub>i</sub> / *K*, then steps 4 to 1 with −δ, −γ, −β, −α.

### 7.4 The bands, and their scales

The transform leaves the plane in **bands**, listed in this order: the small picture (*w* / 2<sup>*L*</sup>
× *h* / 2<sup>*L*</sup> at the top left); then for each level from the coarsest (*l* = *L*) to the finest
(*l* = 1), with *bw* = *w* / 2<sup>*l*</sup> and *bh* = *h* / 2<sup>*l*</sup>, three bands of *bw* × *bh*:
at (*bw*, 0) (horizontal detail), at (0, *bh*) (vertical detail) and at (*bw*, *bh*) (diagonal detail).

Every value in a band is multiplied by the band's **scale**: the size (the square root of the sum of the
squares) of the picture that the inverse transform makes from a single 1 at the middle of the band,
(*x*<sub>0</sub> + ⌊*bw*/2⌋, *y*<sub>0</sub> + ⌊*bh*/2⌋), with 0 everywhere else. (So an error of a given size
in any band makes the same size of error in the picture.) These scaled values are the plane's
**frequencies**.

### 7.5 The chunks

Each band of each plane (Y's bands first, in band order, then Cb's, then Cr's) is cut into rectangles,
**chunks**, of about 40 × 31 frequencies: *cx* = max(1, round(*bw* / 40)) across and
*cy* = max(1, round(*bh* / 31)) down (halves to even). Chunk (*i*, *j*) (rows *j* = 0 to *cy* − 1 in turn,
and in each, *i* = 0 to *cx* − 1) covers columns *x*<sub>0</sub> + ⌊*i* *bw* / *cx*⌋ up to (not including)
*x*<sub>0</sub> + ⌊(*i* + 1) *bw* / *cx*⌋, and rows *y*<sub>0</sub> + ⌊*j* *bh* / *cy*⌋ up to
*y*<sub>0</sub> + ⌊(*j* + 1) *bh* / *cy*⌋. The chunks are numbered in that order, from 0.

### 7.6 Each chunk's strength

A chunk's strength is the average of its frequencies' squares, λ. It is sent as a whole number *q*:
*q* = 0 if λ ≤ 10<sup>−9</sup>, otherwise *q* = round(2 log<sub>2</sub> λ) + 20, limited to 0 … 127 (so one
step is 1.5 dB). The strength it stands for is *S*(*q*) = 2<sup>(*q* − 20)/2</sup>, and 0 for *q* = 0.
A chunk with *q* = 0 isn't sent.

## 8. The digital part

### 8.1 What it holds

The digital part is *B* × 1440 bits (section 6), in this order, each number highest bit first:

| Bits | What |
| --- | --- |
| 3 × 16 | The three averages *A* (section 7.2), Y, Cb, Cr, in 16-bit two's complement |
| 3 | The step number (section 8.2) |
| 4 | The version: 0000 |
| 10 × 6 | The sender's callsign, 10 characters |
| 16 × 6 | The picture's name, 16 characters |
| 8 each | The packed strengths (section 8.2), byte by byte |
| the rest | 0 |

**Characters** are 6 bits each: the position (0 to 63) in the string
`` ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/-_.,+()&!?#@'=:;%$*<>[]^~" `` (it starts with a space). The text is
trimmed, lower case sent as upper case, any other character as `?`, cut to length, and padded with
spaces (0).

### 8.2 The strengths, packed tightly

The strengths are rounded to a **step** of *f* of their units, from the list
*f* = 1, 2, 3, 4, 6, 8, 12, 16 (step numbers 0 to 7; 1.5 dB to 24 dB), and packed with an adaptive binary
range coder (Appendix B). The packed bytes must fit in ⌊(*B* × 1440 − 51 − 160) / 8⌋ bytes (153 at the
two smaller speeds, 333 at 800 × 616).

1. **Rounding (the strengths as sent):** for each step in turn from the finest, round every strength:
   *q*′ = 0 if *q* = 0, otherwise max(1, round(*q* / *f*)) with **halves away from zero**; pack the *q*′
   (below). The first step whose packed bytes fit is the one: from here on every chunk's strength is
   *q*′ × *f* (both sender and receiver use these).
2. **Packing (what is sent):** for each step in turn from the finest, skipping any step that doesn't
   divide every rounded strength exactly, pack the strengths divided by *f*. The first that fits is sent:
   its step number, and its bytes. (Usually this is the step of 1, but where the strengths' changes are
   all even, a coarser step can be sent for the same strengths.)

**Packing** a list of whole numbers *v* (one per chunk, in chunk order), with the coder of Appendix B.
The coder keeps adaptive probabilities, each starting at 1024 (of 2048): for each class *c* (0 for a Y
chunk, 1 for a colour chunk), *zero*[*c*][0 and 1], *more*[*c*][0 to 15] and *sign*[*c*]. Start with
*last* = 10 and *lastZero* = 0. For each chunk:

1. Encode the bit (*v* = 0) with *zero*[*c*][*lastZero*], and set *lastZero* to it. If *v* = 0, go to the
   next chunk (*last* stays as it was).
2. *r* = *v* − *last*, *m* = |*r*|. For *k* = 0, 1, … 14: encode the bit (*m* > *k*) with *more*[*c*][*k*];
   stop after the first 0.
3. If all 15 were 1 (*m* ≥ 15): with *rest* = *m* − 15, let *n* = ⌊log<sub>2</sub>(*rest* + 1)⌋. Encode
   *n* direct bits 1 then a direct bit 0, then the low *n* bits of *rest* + 1, highest first, as direct bits.
4. If *m* ≠ 0, encode the bit (*r* < 0) with *sign*[*c*].
5. *last* = *v*.

Then flush the coder. The bytes it gives (the first is always 0) are the packed strengths.

### 8.3 Error correction and copies

The digital part's *B* blocks of 1440 bits are each error-corrected into 2880 bits with RF-FM+'s LDPC
code at rate 1/2: the 1440 data bits as they are, then 1440 parity bits *p*<sub>0</sub> … *p*<sub>1439</sub>,

> *p*<sub>m</sub> = *p*<sub>m−1</sub> ⊕ (the XOR of the data bits listed for check *m*), with *p*<sub>−1</sub> = 0

with the lists in [rfpix-fm/ldpc-rate-1-2.txt](rfpix-fm/ldpc-rate-1-2.txt) (line *m*, counting from 0
after the comment lines, lists the data bits in check *m*; see RF-FM+'s specification, section 7.2).
The blocks one after another make one copy of 2880 × *B* bits; the copy is repeated *R* times, giving the
coded bits *c*<sub>0</sub>, *c*<sub>1</sub>, … *c*<sub>2M−1</sub>. There is no CRC: a block is good when
every one of its checks sums to 0.

## 9. The analog part, and onto the tones

### 9.1 Which chunks, and their scales

From the strengths as sent (section 8.2, step 1):

1. **Which:** the chunks with *q* > 0, strongest first (*q* from high to low; equal ones by chunk number,
   low first). Take them in that order while the total of their sizes (frequencies) stays within
   ⌊*f* × *D*⌋ (*f* the speed's fill and *D* its analog numbers, section 6: all of *D* at speeds 1 to 3,
   three-quarters of it at the weak-path speeds); stop at the first that doesn't fit. These are the
   **kept** chunks.
2. **Scales:** *c* = √( 0.5 *D* / Σ<sub>kept</sub> *n*<sub>i</sub> √*S*(*q*<sub>i</sub>) ), where
   *n*<sub>i</sub> is chunk *i*'s size, and each kept chunk's scale is *g*<sub>i</sub> = *c* ×
   *S*(*q*<sub>i</sub>)<sup>−1/4</sup>. (Weak chunks boosted, strong ones held back: the best split of power
   for the least picture error; the analog numbers' average power is 1/2. *D* here is all of it, whatever
   the fill: with *f* below 1 the kept chunks share the whole power.)
3. **The numbers:** *x*<sub>0</sub>, *x*<sub>1</sub>, … *x*<sub>D−1</sub>: each kept chunk in that order,
   its frequencies row by row (top to bottom, and left to right in each row), each times the chunk's
   scale; then 0 for any left over.

### 9.2 Mixing

The numbers are mixed in groups of 32, strong with weak, so every tone carries an even share and no
fade or clipped peak can take out one number. With *G* = ⌊*D* / 32⌋ groups and **H** the 32 × 32
Hadamard matrix (Sylvester's: **H**<sub>1</sub> = [1], **H**<sub>2n</sub> = [[**H**<sub>n</sub>,
**H**<sub>n</sub>], [**H**<sub>n</sub>, −**H**<sub>n</sub>]]) divided by √32:

> *t*<sub>32*g* + *r*</sub> = Σ<sub>m=0..31</sub> **H**[*r*][*m*] × *x*<sub>*g* + *G* *m*</sub>, for *g* = 0 to *G* − 1, *r* = 0 to 31

and *t*<sub>32*G*</sub> … *t*<sub>D−1</sub> = 0. (Group *g* holds numbers *g*, *g* + *G*, *g* + 2*G* …: as the
numbers go strongest first, each group has strong and weak ones alike.)

### 9.3 The cells

The data cells (section 5) are listed in order: data symbol *s* = 0 to *S* − 1, and in each, tone *k* from 7
up, leaving out the pilots: *C* cells (section 6). They are put in a fixed shuffled order with .NET's
`Random(9203)` (Appendix A): start with the order 0, 1, … *C* − 1, then for *i* = *C* − 1 down to 1, swap
place *i* with place `Next(i + 1)`. Cell number *n* of the shuffled order (*n* = 0 to *C* − 1) is listed
cell *order*[*n*], and carries:

- *n* < *M*: **digital**, QPSK: ((1 − 2*c*<sub>2n</sub>) + j (1 − 2*c*<sub>2n+1</sub>)) / √2: a 0 bit
  is +, a 1 bit −.
- *n* ≥ *M*: **analog**: *t*<sub>2(n − M)</sub> + j *t*<sub>2(n − M) + 1</sub>.

The pilots carry their pilots (section 5), and the symbols are made as in section 4.

## 10. Receiving (guidance)

This section describes how RFpix receives the signal. It isn't part of the definition: any method that
gets the numbers will do, and a better receiver gets a better picture from the same signal.

1. **Find it:** while nothing is arriving, look every couple of seconds over the last 8 seconds for the
   guard's match with the sound 1024 samples later, folded every 1216 samples (the match comes round
   every symbol). When it's there, find the start and the speed from the sync symbols and the pilots'
   sign patterns (five speeds in version 2), and the tuning offset (RFpix finds it up to about ±400 Hz) and the sound cards' clock
   difference.
2. **Measure the path:** on every cell, from the nearest pilots (RFpix uses 16, weighted for how fast
   the path is fading), and the noise on each tone.
3. **The digital part:** turn each digital cell into two soft bits, add the *R* copies of each bit
   together, and decode each block's LDPC. With the strengths, work out the kept chunks and their scales
   exactly as the sender did (section 9.1).
4. **The analog part:** for each mixing group, make the least-mean-squared-error guess of its 32 numbers
   from its 32 tones, given each tone's measured path and noise and each number's expected size
   (*S*(*q*) × *g*<sup>2</sup>). Divide each number by its chunk's scale; the chunks not sent are 0.
5. **The picture:** divide each frequency by its band's scale, run the inverse wavelet, add *A* / 64, and
   turn the planes back into pixels: *Y*′ = *Y* + 128; Cb and Cr drawn smoothly (bilinear) at full size,
   pixel (*x*, *y*) taking the colour planes at ((*x* − 0.5) / 2, (*y* − 0.5) / 2), held within the plane;
   *R* = *Y*′ + 1.402 *Cr*, *G* = *Y*′ − 0.344136 *Cb* − 0.714136 *Cr*, *B* = *Y*′ + 1.772 *Cb*, rounded
   and held within 0 … 255.

Every part of the picture is spread over the whole transmission, so a receiver can decode early with the
cells not yet heard counted as noise: RFpix shows a grainy whole picture once about a quarter has
arrived, sharpening as the rest comes in.

## 11. Notes on the rules

These notes are the RFpix project's reading of the US rules, not legal advice.

- **Public documentation.** Like PACTOR, VARA and HamDRM, RF-Hybrid relies on §97.309(a)(4): a
  technique whose technical characteristics are documented publicly. This document, its table, the
  reference transmitter and the example are that documentation, and RFpix's full source is public too.
- **Not secret.** The shuffling, mixing and packing are fixed, published arithmetic, there to make the
  signal robust or compact; none of it hides anything. Anyone with RFpix (free), or this document, can
  receive every transmission.
- **Bandwidth.** The signal occupies about 2.4 kHz (tone centres 328 to 2672 Hz of audio), within an SSB
  voice filter. On HF data segments the limit has been 2.8 kHz since January 8, 2024.
- **Identification.** By CW (section 3).
- **What it's for.** RF-Hybrid is for pictures on HF, where analog SSTV and digital SSTV (HamDRM) are
  used, typically on the SSTV calling frequencies.

## 12. Check values

These let another implementation check itself step by step. The reference transmitter prints them with
`python3 rf_hybrid_encoder.py --vectors`, and RFpix's tests check them.

### 12.1 The pieces

| What | Value |
| --- | --- |
| .NET `Random(9201)`, the first eight `Next(4)` (the sync quadrants of tones 7 to 14) | 2, 2, 0, 1, 1, 1, 1, 1 |
| Pilot-base quadrants, tones 7 to 14 | 0, 3, 3, 2, 3, 0, 3, 3 |
| Pilot signs, speed 1, data symbols 0 to 31 | − + + − + + + + − − + + − + + + + − + − + − + + − + − − + + − + |
| Pilot signs, speed 2, data symbols 0 to 31 | − − − − − − − + + − + − + + + − − − − + + − + − + − + − − − − − |
| Pilot signs, speed 3, data symbols 0 to 31 | − + − + + − − − − + + + + + + + − + − + + − − + + + − + + + + − |
| Pilot signs, speed 4, data symbols 0 to 31 | − + + + + + − − − + − − + + − + − + + − − + + − + + − − + − − − |
| Pilot signs, speed 5, data symbols 0 to 31 | + − + − − − + − + + − + + − − − + − − − − + + + + − + − − − + − |
| The shuffled cell order, speed 1: *order*[0] to [7] | 23817, 4450, 12479, 15886, 14923, 10509, 19512, 21817 |
| The band scales, Y at 320 × 240 (13 bands in band order) | 16.935572, 8.534116, 8.534116, 4.300482, 4.183367, 4.183367, 2.079256, 1.996812, 1.996812, 0.967216, 1.011286, 1.011286, 0.520218 |
| The first chunks, speed 1 (plane, columns, rows) | (0, 0-20, 0-15), (0, 20-40, 0-15), (0, 0-20, 15-30), (0, 20-40, 15-30), (0, 40-80, 0-30), (0, 0-40, 30-60) |
| Strength *q* of λ = 10<sup>−10</sup>, 1, 2, 1000 | 0, 20, 22, 40 |
| Strengths 10, 12, 0, 0 (Y chunks) and 11, 40, 9, 0 (colour chunks), packed | 0, 26, 178, 186, 147, 124, 219, 124, 236, 147, 170, 235 |
| `n0call/p` as callsign characters | 14, 27, 3, 1, 12, 12, 37, 16, 0, 0 |

### 12.2 The speeds

The table in section 6 is itself a check.

### 12.3 A whole transmission

The picture: 320 × 240, pixel (*x*, *y*) has red *x* mod 256, green *y* mod 256 and blue (*x* + *y*) mod 256.
Sent at speed 1 from `N0CALL`, named `example`:

- The averages sent: −693, 407, −405.
- 959424 samples; before the level is set (section 4) their RMS is 0.009717, and the first four are
  −0.006891, −0.003426, −0.000230, 0.002328.
- The first data symbol (*s* = 0), tones 7 to 10: −0.707107 − 0.707107j (a steady pilot),
  −1.294431 − 1.306763j (analog), 0.707107 + 0.707107j and 0.707107 + 0.707107j (digital).
- [rf-hybrid/example-320x240.wav](rf-hybrid/example-320x240.wav) is this transmission, at RFpix's level
  (section 4), as 16-bit samples. RFpix receives it as a 320 × 240 picture from N0CALL named EXAMPLE, at
  about 33 dB PSNR against the picture sent (what the squeezing leaves: no noise).

## Appendix A: the seeded random numbers

The sync and pilot tables, the pilot signs and the cell order come from .NET's `System.Random` started
from a fixed seed (Knuth's subtractive generator, as .NET implements it for a given seed). The sync and
pilot tables are published, so only the pilot signs (section 5) and the cell order (9.3) need it. In
32-bit signed integers, with MBIG = 2147483647 and MSEED = 161803398:

```
start(seed):                      (seeds here are small and positive)
    a = array of 56 integers, all 0
    mj = MSEED − seed
    a[55] = mj
    mk = 1
    ii = 0
    for i = 1 to 54:
        ii = (ii + 21) mod 55
        a[ii] = mk
        mk = mj − mk;  if mk < 0: mk += MBIG
        mj = a[ii]
    repeat 4 times:
        for i = 1 to 55:
            a[i] −= a[1 + (i + 30) mod 55];  if a[i] < 0: a[i] += MBIG
    inext = 0
    inextp = 21

sample():
    inext += 1;  if inext ≥ 56: inext = 1
    inextp += 1; if inextp ≥ 56: inextp = 1
    r = a[inext] − a[inextp]
    if r = MBIG: r −= 1
    if r < 0: r += MBIG
    a[inext] = r
    return r

Next(n):                          (a whole number from 0 to n − 1)
    return floor(sample() × (1.0 / MBIG) × n)      (in double-precision floating point)
```

This is the same generator as in RF-FM+'s specification. The reference transmitter has it in Python
(class `NetRandom`), and the check values in 12.1 test it.

## Appendix B: the range coder

The strengths are packed with the adaptive binary range coder used by LZMA. Probabilities are 11-bit
(*p* of 2048 is the chance of a 0); *low* is a 33-bit-or-wider unsigned number, *range* a 32-bit one.

```
start:      low = 0, range = 0xFFFFFFFF, cache = 0, cacheSize = 1, out = (no bytes)

encode(bit, p):                   (p is updated where it is kept)
    bound = (range >> 11) × p
    if bit = 0:  range = bound;               p += (2048 − p) >> 5
    else:        low += bound; range −= bound; p −= p >> 5
    normalize()

direct(bit):                      (a bit with no probability: an even chance)
    range = range >> 1
    if bit = 1: low += range
    normalize()

normalize():
    while range < 2^24:  range = (range << 8) mod 2^32;  shiftLow()

shiftLow():
    if (low mod 2^32) < 0xFF000000 or low ≥ 2^32:
        temp = cache
        repeat:
            append the byte (temp + (low >> 32)) mod 256 to out
            temp = 0xFF
            cacheSize −= 1
        until cacheSize = 0
        cache = (low >> 24) mod 256
    cacheSize += 1
    low = (low mod 2^24) × 256

flush():    shiftLow() five times
```

A receiver decodes with LZMA's matching decoder (RFpix's is in
[src/RFpix/Hybrid/BaseLayer.cs](../src/RFpix/Hybrid/BaseLayer.cs), `RangeDecoder`): start with *range* =
0xFFFFFFFF and *code* = the first 5 bytes (taking 0 past the end); for each bit, *bound* = (*range* >> 11) ×
*p*; it's a 0 if *code* < *bound* (then *range* = *bound*), otherwise a 1 (*code* −= *bound*, *range* −= *bound*),
with the same update of *p*; while *range* < 2<sup>24</sup>, *range* <<= 8 and *code* = (*code* << 8) + the
next byte. A direct bit: *range* >>= 1; it's a 1 if *code* ≥ *range* (then *code* −= *range*).

## Appendix C: the files

| File | What |
| --- | --- |
| [rf-hybrid/sync-and-pilots.txt](rf-hybrid/sync-and-pilots.txt) | Each tone's sync and pilot-base quadrant (section 5) |
| [rfpix-fm/ldpc-rate-1-2.txt](rfpix-fm/ldpc-rate-1-2.txt) | The error-correction code (section 8.3), shared with RF-FM+ |
| [rf-hybrid/rf_hybrid_encoder.py](rf-hybrid/rf_hybrid_encoder.py) | The reference transmitter: `python3 rf_hybrid_encoder.py picture.png picture.wav --speed 2 --call N0CALL` (speeds 1 to 5) |
| [rf-hybrid/example-320x240.wav](rf-hybrid/example-320x240.wav) | The example transmission of section 12.3 |

**Changes to this document.** Any change to the signal gets a new version of this document, and a new
speed number (with its own pilot sign pattern) for any new speed, so older receivers ignore what they
can't read. The 4-bit version in the digital part (section 8.1) is there for changes to the digital
part's layout.
