# Off-air recordings

Real HamDRM transmissions recorded with RFpix's Record button, kept so the decoder is
tested against real radio conditions as well as the clean recordings one folder up.

| File | What it is |
|---|---|
| `offair1_modeE_2p5khz_qam16_long_low_rs0_fm70cm.wav` | KD9DD, Oct 11, 2026: QSSTV on an IC-9700 (into a dummy load, minimum power) to an FT-991A, FM on 70 cm. Mode E, 2.5 kHz, 16-QAM, long interleave (QSSTV's menu said "short"; its labels are swapped), low protection, no Reed-Solomon. Signal quality about 14–15 dB. Trimmed to the transmission plus a few seconds each side. |
| `offair1_qsstv_decoded.jp2` | The picture as QSSTV's own receiver decoded it from that recording (QSSTV's trailing padding removed). |
| `analog_bw8_offair.wav` | Nov 28, 2026, on 20 m, the same session: 11 seconds holding a whole B/W 8 picture (black and white, 160 × 120, VIS code 2) sent just after a Martin 2. MMSSTV saved it; RFpix 0.7.4 didn't have the mode. |
| `analog_vis_martin1_weak_a.wav`, `analog_vis_martin1_weak_b.wav` | Nov 28, 2026, on 20 m, recorded with RFpix's Record button beside MMSSTV: 5 seconds around the VIS code of two weak Martin 1 pictures (08:18 and 08:03). MMSSTV read both as Martin 1; RFpix 0.7.4 read the first as Robot 36 and the second as Robot 72, and drew noise. |
| `analog_doubling_scottie2_then_martin2.wav` | Nov 28, 2026, on 20 m, from RFpix's "Record each picture": 98 seconds holding a Scottie 2 (a car) with another station's Martin 2 starting on top of it at line 129. Both stations carry on until the Scottie 2 ends. MMSSTV showed the doubling; RFpix 0.7.5 stopped the Scottie 2 at line 129. |
| `analog_doubling_weak_scottie2_under_strong.wav` | Nov 28, 2026, on 20 m, the same way: 85 seconds holding a weak Scottie 2, then another station's Scottie 2, about 20 dB louder, starting at its line 32. The weak one carries on for at least 10 seconds after, then is lost under the loud one. |
| `analog_doubling_late_scottie2_over_scottie1.wav` | Dec 5, 2026, on 20 m, the same way: 117 seconds holding N3CHX's Scottie 1, with K1LNF's Scottie 2 starting on top of it about 16 s in, louder, its VIS code lost under the Scottie 1. MMSSTV kept the Scottie 1 whole; RFpix 0.8.0 lost its syncs, found the Scottie 2 from its syncs alone and cut the Scottie 1 off at line 75. |
| `analog_voice_over_weak_scottie2.wav` | Dec 5, 2026, on 20 m, the same way: 80 seconds holding KB3RCO's weak Scottie 2, with someone talking over it. RFpix 0.8.0 read the voice as three VIS codes (PD 240, Scottie DX, B/W 12), each starting a picture of noise and cutting the Scottie 2 off. |

The three doubling clips check that when another station starts partway through a picture, both pictures are
received to their end, whether or not the second one's VIS code is heard.

The two analog VIS clips taught RFpix to compare the VIS code's tones as they were sent (its input filter takes
8 dB off the 1100 Hz "1" but only 2 dB off the 1300 Hz "0"), and to read the code again once its end is pinned down.

Recording 1 taught RFpix to read a frame where it's due when the frame finder has a lapse:
before that, one skipped frame spoiled 5 packets and the picture fell 9 pieces short.
