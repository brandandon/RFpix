# make_test_pictures.py - draws the pictures RFpix's test transmissions send.
#
# Each picture states its own settings, so anyone receiving it (in RFpix, QSSTV or
# EasyPal) can see what was sent. The colour bars and fine stripes make damage easy to spot.
# Run:  python3 make_test_pictures.py <output folder> [test numbers]     (needs Pillow and the DejaVu fonts)
import sys
from PIL import Image, ImageDraw, ImageFont

TESTS = [  # number, mode, bandwidth, QAM, interleave, protection, repair data ("" = none), background
    # (Tests 3, 7, 8 and 9 were retired in RFpix 0.7.0, Nov 2026; their numbers aren't reused.)
    (1, "B", "2.5", 4, "long", "high", "", (20, 70, 140)),
    (2, "B", "2.5", 16, "long", "high", "", (110, 30, 120)),
    (4, "B", "2.5", 64, "long", "high", "", (20, 110, 70)),
    (5, "A", "2.5", 16, "long", "high", "", (120, 20, 40)),
    (6, "E", "2.5", 16, "long", "high", "", (30, 100, 120)),
    (10, "B", "2.5", 16, "long", "high", "RS2", (130, 45, 140)),
    (11, "B", "2.5", 16, "long", "high", "Fountain 20%", (150, 90, 20)),
    (12, "B", "2.5", 16, "long", "high", "Fountain 50%", (30, 120, 50)),
    (13, "B", "2.5", 16, "long", "high", "Fountain 75%", (20, 80, 130)),
    # RFpix 0.7.1: RFpix's own FM signal (mode "FM n", the QAM and error correction in place of
    # bandwidth and QAM; the interleave and protection unused), always with the fountain code.
    (14, "FM 2", "", "16-QAM 1/2", "", "", "Fountain 20%", (90, 60, 30)),
    (15, "FM 3", "", "16-QAM 2/3", "", "", "Fountain 20%", (40, 90, 100)),
    (16, "FM 4", "", "64-QAM 2/3", "", "", "Fountain 20%", (100, 40, 90)),
    (17, "FM 5", "", "64-QAM 3/4", "", "", "Fountain 20%", (40, 100, 40)),
    # RFpix 0.7.5: FM 6, the fastest (asked by Dan, Nov 27, 2026). Number 21: 18 to 20 are RF-Hybrid's.
    (21, "FM 6", "", "256-QAM 3/4", "", "", "Fountain 20%", (110, 70, 20)),
]
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_REG = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"

def draw(test, folder):
    n, mode, bw, qam, il, prot, repair, bg = test
    im = Image.new("RGB", (320, 240), bg)
    d = ImageDraw.Draw(im)
    big, mid, small = ImageFont.truetype(FONT, 30), ImageFont.truetype(FONT, 15), ImageFont.truetype(FONT_REG, 12)
    def centre(y, text, font):
        w = d.textlength(text, font=font)
        d.text(((320 - w) / 2, y), text, font=font, fill="white")
    centre(10, f"RFpix TEST {n}", big)
    fm = mode.startswith("FM")
    if fm:
        centre(52, f"RFpix {mode}  ·  {qam}", mid)
        line = f"{repair}  ·  RFpix only"
    else:
        centre(52, f"Mode {mode}  ·  {bw} kHz  ·  {qam}-QAM", mid)
        line = (f"{il}  ·  {prot}  ·  {repair}" if repair.startswith("Fountain")   # (longer: shortened to fit)
                else f"{il}  ·  {prot} protection  ·  {repair}" if repair else f"{il} interleave  ·  {prot} protection")
    centre(76, line, mid)
    colours = [(255, 255, 255), (255, 220, 0), (0, 220, 220), (0, 200, 0), (220, 0, 220), (230, 0, 0), (0, 0, 230), (0, 0, 0)]
    for i, c in enumerate(colours):
        d.rectangle([20 + i * 35, 108, 20 + i * 35 + 34, 168], fill=c)
    for x in range(20, 300, 8):   # fine stripes: smear easily if the picture is damaged
        d.rectangle([x, 176, x + 3, 196], fill="white")
    centre(212, "RFpix FM test transmission  ·  rfpix" if fm else "HamDRM test transmission  ·  rfpix", small)
    im.save(f"{folder}/rfpix-test-{n}.jpg", quality=35, optimize=True)

# RF-Hybrid (tests 18-20; built in RFpix-Fast in Nov 2026, public from RFpix 0.8.0): one test for each speed, drawn at the speed's own size and saved as PNG
# (the hybrid sends the picture's pixels, not a file, and the receiver scores what arrives against this).
# Smooth shading as well as bars, stripes and text: the hybrid's grain shows most on smooth areas.
HYBRID = [  # number, width, height, seconds, background
    (18, 320, 240, 20, (70, 40, 110)),
    (19, 640, 496, 60, (20, 90, 110)),
    (20, 800, 616, 90, (110, 60, 20)),
    # RFpix 0.9.0: the weak-path speeds DD20W and DD60W (Dan, Dec 7-8, 2026): the same sizes as tests 18 and 19,
    # their own numbers and colours, so a receiver knows which speed it scored.
    (22, 320, 240, 40, (40, 90, 50)),
    (23, 640, 496, 120, (90, 40, 70)),
]

def draw_hybrid(test, folder):
    n, w, h, secs, bg = test
    im = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(im)
    k = w / 320   # everything scales with the width
    big, mid, small = (ImageFont.truetype(FONT, int(28 * k)), ImageFont.truetype(FONT, int(14 * k)),
                       ImageFont.truetype(FONT_REG, int(11 * k)))
    def centre(y, text, font):
        tw = d.textlength(text, font=font)
        d.text(((w - tw) / 2, y * k), text, font=font, fill="white")
    centre(8, f"RFpix TEST {n}", big)
    centre(46, f"RF-Hybrid  ·  {w} × {h}  ·  {secs} s", mid)
    colours = [(255, 255, 255), (255, 220, 0), (0, 220, 220), (0, 200, 0), (220, 0, 220), (230, 0, 0), (0, 0, 230), (0, 0, 0)]
    bar = (w - 40 * k) / 8
    for i, c in enumerate(colours):
        d.rectangle([20 * k + i * bar, 74 * k, 20 * k + (i + 1) * bar - 1, 116 * k], fill=c)
    # A smooth grey ramp and a smooth colour wash: grain shows here.
    y0, y1 = int(124 * k), int(146 * k)
    for x in range(int(20 * k), int(w - 20 * k)):
        v = int(255 * (x - 20 * k) / (w - 40 * k))
        d.line([x, y0, x, y1], fill=(v, v, v))
    y0, y1 = int(150 * k), int(172 * k)
    for x in range(int(20 * k), int(w - 20 * k)):
        t = (x - 20 * k) / (w - 40 * k)
        d.line([x, y0, x, y1], fill=(int(255 * (1 - t)), int(160 + 60 * t), int(255 * t)))
    # Fine stripes, getting finer: how much detail came through.
    x = 20 * k
    for step in (8, 6, 4, 2):
        for _ in range(int(14 * k / step * 2)):
            d.rectangle([x, 180 * k, x + step / 2 - 1, 200 * k], fill="white")
            x += step
        x += 6 * k
    centre(210, f"RF-Hybrid test transmission  ·  RFpix only", small)
    im.save(f"{folder}/rfpix-test-{n}.png", optimize=True)

# Only the numbers given after the folder, if any (a test's picture never changes once released:
# receivers check what arrives against their own copy).
wanted = {int(a) for a in sys.argv[2:]}
for t in TESTS:
    if not wanted or t[0] in wanted:
        draw(t, sys.argv[1])
for t in HYBRID:
    if not wanted or t[0] in wanted:
        draw_hybrid(t, sys.argv[1])
