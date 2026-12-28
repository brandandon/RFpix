<p align="center">
  <img src="src/RFpix/Assets/RFpix-logo.png" alt="RFpix: images over the air" width="480">
</p>

<p align="center">
  <a href="https://www.facebook.com/groups/4781981872031221"><b>Join The Facebook Group</b></a>
</p>

# RFpix

Pictures over ham radio: send and receive them in four modes: **analog SSTV** (as MMSSTV and QSSTV),
**DRM** (HamDRM, the digital image mode used by EasyPal and QSSTV), and RFpix's own **RF-FM+** (for FM radios)
and **RF-Hybrid** (for HF: half digital, half analog, so a weak signal gives a grainier picture rather than none).

RFpix is a free, open-source replacement for EasyPal, built first for our SSTV net.
It aims to be easy to install, easy to use, and compatible with stations still
running EasyPal or QSSTV.

> **Status:** beta, for on-air testing, on Windows, and (new, not yet tried with a radio) the Mac and Linux. Download the newest test release from
> [Releases](https://github.com/brandandon/RFpix/releases/latest); how to test it is in
> [docs/TESTING.md](docs/TESTING.md). The user manual is in
> [docs/USER_MANUAL.md](docs/USER_MANUAL.md). RFpix's own modes are documented publicly:
> RF-FM+ (called RFpix FM before 0.8.0) in [docs/RFPIX_FM_SPEC.md](docs/RFPIX_FM_SPEC.md), and RF-Hybrid in
> [docs/RF_HYBRID_SPEC.md](docs/RF_HYBRID_SPEC.md).

**System requirements:** Windows 10 or 11, 64-bit. Receiving RF-Hybrid needs a fairly fast processor;
older or budget PCs may fall behind and miss pictures. *(Researching requirements.)*

## Progress

| Date (2026) | Done |
| --- | --- |
| Dec 6 | The user manual reorganized by task (setting up, receiving, sending, gallery and website, help), with a section for each mode; RF-Hybrid's speeds named DD20, DD60 and DD90; the website's server remembered the first time (FTPS and SFTP), so RFpix won't send your password to one that has changed; a Split template ("CQ de" your callsign, "Listening on" a frequency from a new Send tab box) and circles in the template editor, with round received pictures. |
| Dec 5 | Doubling: a louder station found without its VIS code no longer cuts the first picture short; voice on the frequency isn't taken for VIS codes; Auto slant and Weak signals only with Analog SSTV; the repeater time-out and lead-in always for RF-FM+, for DRM and analog with a box on Settings; a new Operator tab and a Help page (version, the log, your files, troubleshooting); an estimated P report on every RF-Hybrid picture; new screenshots (v0.8.1 beta) |
| Dec 5 | RF-Hybrid, RFpix's HF picture mode (half digital, half analog), comes to the public RFpix from RFpix-Fast, with its public technical specification ([docs/RF_HYBRID_SPEC.md](docs/RF_HYBRID_SPEC.md)) and tests 18-20; four mode choices, Analog SSTV, DRM, RF-FM+ and RF-Hybrid, shown on both the Send and Receive tabs and kept in step, each page showing only its mode's options and Receive decoding only that mode (Digital is now DRM, and RFpix FM is RF-FM+); waterfall marks for each mode (v0.8.0 beta) |
| Nov 29 | Two stations at once: when a picture starts while another is arriving, both pictures are received to their end, the first marked doubled (before, the first just stopped); an earlier picture picked with ‹ Earlier stays on the screen while new ones arrive (v0.7.6 beta) |
| Nov 28 | Record each picture: a tick box on the Receive tab that records each picture by itself (kept 1 to 7 days, up to a size you set); Weak signals: choose how weak analog pixels are drawn (Shorter guessing, Own share or No smoothing) and redraw any of the last 5 analog pictures, with weak color fading to gray instead of green; weak VIS codes read right (a Martin 1 was being read as Robot 36 or 72); the black-and-white modes B/W 8 and B/W 12; a picture whose sender's timing jumps during a fade stays one picture; test 21 (FM 6); the FM treble boost only in data mode; the same file received again counts as received; more detail in the log (v0.7.5 beta) |
| Nov 23 | Analog pictures no longer streak on weak or fading signals (sharper and less speckled too); an analog picture whose sync pulses are lost keeps being drawn on its timing, as in MMSSTV, instead of stopping, and its start is checked against its first lines' syncs; the Receive tab decodes the kind of picture picked on the Send tab, so noise or the start of a digital transmission can't pass for an analog picture; FM 6 on the Send tab, for very clean signals; a Level check on the Send tab that finds the best transmit level for FM, with every listening RFpix showing which of six steps came through best (v0.7.4 beta) |
| Nov 23 | The analog Auto slant tick box moves to the Receive tab, under the picture, where it takes effect (v0.7.3 beta) |
| Nov 22 | A much better analog receiver: the VIS start code read through heavy noise and fading (down to about 8 dB on HF fading paths), a narrower filter for much less speckle on weak signals, and lines lost in a fade drawn from the lines above instead of as random color (on the test bench it now beats MMSSTV on all eight test recordings); an Auto slant tick box on Settings > Misc, as in MMSSTV; a CW ID after digital pictures (Send my callsign in CW after the picture) (v0.7.2 beta) |
| Nov 20 | RFpix FM's public technical specification ([docs/RFPIX_FM_SPEC.md](docs/RFPIX_FM_SPEC.md)), for the FCC's rule that a new digital mode be documented publicly: the whole signal, its tables, check values, and a reference transmitter in Python that RFpix decodes |
| Nov 20 | RFpix FM, RFpix's own signal for FM radios (simplex or a repeater): about twice as fast as HamDRM for the same signal, at five speeds (FM 1 to FM 5), always with the fountain code; received automatically beside HamDRM, with missing-piece requests answered by new repair pieces; test transmissions 14-17 (FM 2 to FM 5); no analog picture starts by mistake at the end of a digital one; the waterfall marks follow the FM signal; the FT-991A's SSB data settings in the manual (v0.7.1 beta) |
| Nov 18 | The fountain code, RFpix's own repair data (Fountain 20%, 50%, 75%): it rebuilds missing pieces wherever the gaps fall, sends no repeats (Fountain 20% is quicker than no repair data at all) and answers requests for missing pieces with new repair pieces that fill every station's gaps at once; a repeater's sub-audible tone (CTCSS) in the received sound is found and removed; on FM, RFpix adds the treble boost radios leave out in data mode; test transmissions 11-13 (Fountain), and tests sent from Beta Testing can be asked for their missing pieces; the Receive tab's boxes no longer lose the last picture's details to noise (v0.7.0 beta) |
| Nov 8 | Reliability tidy-up from two reviews: settings saved safely (with a backup), damaged data checked before it's read, size limits on received files, frames that partly arrived before a long dropout kept for the error correction, un-keying retried when closing (and a warning if the radio won't release), safer recording start and picture naming, the long code files split up; test results to kd9dd@qsl.net (v0.6.3 beta) |
| Nov 1 | Log QSO: contacts sent to HRD Logbook (or another logger, as WSJT-X does) and kept in an ADIF file; analog pictures that fade and come back stay one picture; the Receive tab's boxes keep the last picture's details; FT-991A Data VOX in the manual; every download's name says its system (v0.6.2 beta) |
| Oct 31 | A log for help with problems (Save log for help on Settings > Misc); RFpix's own picture viewer (double-click the Receive tab's picture); waterfall marks follow the kind of picture being received; a Gallery setting for analog pictures without their VIS code; fixes from three code reviews: un-keying retried, safer sound stops on Windows and Linux, the Mac starts listening after Allow, stricter build checks (v0.6.1 beta) |
| Oct 25 | The Linux version: AppImage and .deb for 64-bit PCs and the Raspberry Pi, with Hamlib inside and PipeWire/PulseAudio sound; the Gallery's pictures can be moved to another folder; templates can show a received picture to send back with the report; uploading no-VIS analog pictures only when enough arrived; the Gallery's file hidden (v0.6.0 beta) |
| Oct 24 | Receive level slider on the Receive tab (sets the radio's recording level in Windows or on the Mac); the Level bar turns yellow when too quiet for pictures; new-version notices on Windows too (v0.5.3 beta) |
| Oct 23 | The Mac version: installers for Intel and Apple Silicon Macs with Hamlib inside, the Mac's own sound system (Core Audio), Trash and Finder in the Gallery, and a check for new versions at start-up (v0.5.2 beta) |
| Oct 22 | Beta: sharing the radio with Ham Radio Deluxe (PTT, frequency, data mode); analog pictures found without their VIS code; the Alpha Testing page is now Beta Testing (v0.5.2 beta) |
| Oct 22 | Every page shrinks to fit a small window (down to 60%, then scrolls); Receive boxes show only while a picture arrives (v0.5.1) |
| Oct 21 | Analog SSTV sent as MMSSTV does (tone preamble, FSK ID callsign, optional CW after); FSK ID read on receive; analog waterfall marks; Receive tab boxes for digital or analog; Gallery split into Digital and Analog; separate website picture counts; grid square and %qth; sound devices moved to the Radio tab (v0.5.0) |
| Oct 21 | Digital and analog pictures kept apart: separate Received folders, website copy folders and server folders; signal boxes always showing on the Receive tab (v0.4.5) |
| Oct 20 | Overlay templates: callsign bars, CQ and reply cards, logos and borders drawn on pictures as they go out, at any size; a picker and an editor (v0.4.2 to v0.4.4) |
| Oct 20 | Analog SSTV: send and receive Martin, Scottie, Robot and PD (14 modes); JPEG copies stamped with the time, and uploading them to a website by FTP, FTPS or SFTP (v0.4.0) |
| Oct 20 | Your own text (WF TXT) and pictures (WF PIC) on the waterfall; the Receive tab can pop out into its own window; signal readings in boxes, quality green or red (v0.3.7) |
| Oct 20 | Missing-piece repair (BSR), working with EasyPal and QSSTV: ask for the pieces a picture is missing, or send them when asked; the Gallery of received and sent pictures (v0.3.6) |
| Oct 19 | Sound-card calibration (milestone 1 complete); IC-9700 data mode by CI-V; repeater time-out and adjustable lead-in in send profiles; received settings shown in boxes; faster page switching; window size remembered (v0.3.5) |
| Oct 18 | Waterfall text before and after each picture; CW and ID buttons; Settings in Audio, Radio and Misc tabs; Send tab laid out to fit any window size (v0.3.4) |
| Oct 18 | Sending your own pictures (v0.3.3): image optimizer fits a picture to the transmit time (Auto or Manual), original and as-sent side by side with zoom, JPEG 2000, JPEG or AVIF (RFpix-only, smaller), settings drop-downs and saved profiles; test transmissions on their own Alpha Testing page; transparent logo; key frequency marks on the waterfall |
| Oct 17 | TX/RX page with Receive and Send tabs; sound devices on the Settings page; wider picture area; logo above the menu (v0.3.0) |
| Oct 17 | Tests 9 and 10 with Reed-Solomon for weak paths; each test sending judged on its own; test log joins a transmission split by a dropout |
| Oct 17 | First on-air tests with a second station (W9BED): every test came through on the repeater |
| Oct 17 | Windows installer with uninstaller, and public test releases (v0.2.0, v0.2.1) |
| Oct 16 | Test results recognized on the Receive page and saved to a test log (opens in Excel) |
| Oct 16 | Transmit level in dB, adjustable while sending; sound gaps from Windows filled so the decoder keeps its timing |
| Oct 15 | Send page with the built-in test transmissions; HamDRM transmitter whose sound matches QSSTV's sample for sample |
| Oct 13 | Decoder toughened with off-air recordings: signal-quality figure, multi-stage decoding, frame prediction |
| Oct 11 | Radio control through Hamlib: CAT, RTS, DTR or VOX keying, IC-9700 data-mode switching, transmit time limit |
| Oct 11 | Record button; JPEG 2000 pictures shown; the RFpix icon |
| Oct 11 | HamDRM receiver complete: all 15 test recordings decode to files identical to the originals, including RS1–RS4 |
| Oct 10 | Waterfall display, sound device picker and recording playback |

## Built with

- C# and .NET
- [Avalonia](https://avaloniaui.net/) for the user interface
- NAudio (WASAPI) for sound on Windows, the Mac's own Core Audio on the Mac, and PulseAudio (or PipeWire) on Linux.
- [CoreJ2K](https://github.com/cinderblocks/CoreJ2K) (BSD license) for JPEG 2000 pictures.
- [Magick.NET](https://github.com/dlemstra/Magick.NET) (ImageMagick, Apache license) for opening pictures and for JPEG and AVIF.
- [Hamlib](https://hamlib.github.io/) (LGPL license) for radio control (CAT and PTT).
- [Inno Setup](https://jrsoftware.org/isinfo.php) for the Windows installer.

HamDRM support follows the open-source [QSSTV](https://github.com/ON4QZ/QSSTV)
implementation by Johan Maes, ON4QZ.
