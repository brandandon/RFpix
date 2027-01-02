# Testing RFpix on the air

Thanks for helping test RFpix (now in beta), an SSTV program (analog SSTV, DRM, and RFpix's own RF-FM+ and RF-Hybrid) for Windows, the Mac and Linux by KD9DD.
RFpix has seventeen built-in **test transmissions**: fixed pictures sent with fixed settings,
and each picture says what its settings are. When you receive one, RFpix checks it against
its own copy of the original and writes down how it came through.

## Getting it

Download one of these (below, under *Assets*). For a Mac, see **On a Mac** below; for Linux, **On Linux**.

- **RFpix-Setup-x.y.z-beta-windows.exe** (recommended) installs RFpix. You choose the folder (no administrator
  rights needed), and it adds RFpix to the Start menu. Uninstall it from Windows' Settings > Apps
  like any other program. Running a newer installer updates RFpix in place.
- **RFpix-x.y.z-beta-windows-portable.exe** runs without installing: one file, run it from anywhere. (It unpacks a copy of
  its parts into a hidden temporary folder the first time each version runs.)

Windows may say *"Windows protected your PC"* the first time, because RFpix isn't
signed. Click **More info**, then **Run anyway**.

Your settings live in %AppData%\RFpix, and your received pictures, recordings and test results
in Documents\RFpix. Uninstalling asks whether to remove the settings, and never removes your files.

## Help in two tabs, a Quick start, and more on website copies (new in v0.9.6 beta)

- **Help:** the first time you open it, does it show **Quick start**? Open another section, close RFpix, reopen it: does Help
  open where you left it? Are the tabs and buttons large enough to read, and does **A+** still enlarge the manual?
- **Help > Logs and updates:** **Check for new versions now**, **Save log for help**, **Open log folder** and each **Open**
  under **Your files** should all work.
- **Website copies** (**Settings > FTP server**): tick **Band**, **Frequency** and **Mode**, type a few words of your own,
  click **Save**, then receive a picture. Is each part right on the copy? With the radio disconnected, band and frequency
  should be left off. A long line goes onto a second one.
- **Level check** (RF-FM+): if step 1 or step 6 comes out best, **Run the level check again** should appear under
  **Use this level**, and run a new check around the new level.
- **RF-Hybrid on a slower computer:** looking for a picture now takes much less of the processor, and a search that's given
  up on stops. Are RF-Hybrid pictures found as before? On an older or budget computer, does it keep up now? Please send the
  log either way (**Help > Logs and updates > Save log for help**): it now says the processor and memory.
- **Yaesu in C4FM:** with RFpix connected, switch the radio to C4FM. RFpix should stay connected and show **mode unknown**,
  and **Send** should ask you to switch to FM or SSB. The log says once per connection that the mode couldn't be read.
- **If your computer falls behind** ("The sound processing is about N s behind" in the log): the line after it now says
  where the time went. Please send the log, and say what else was running.
- **The end of an RF-Hybrid picture on a slower computer:** receive a **DD90** and keep listening. The finished picture
  should show and be saved, even if it takes a few minutes. Please send the log: it says how long the last decode took.
- **An RF-Hybrid picture from a recording** (**Play recording**): it should finish and be saved, even when the recording
  ends right after the picture.
- **Your files after Change folder…:** pick a new pictures folder on the **Gallery** page, then look at **Help > Logs and
  updates**: **Pictures** should show the new folder, and its **Open** button should open it.
- **Analog pictures on a slower computer:** receiving one now takes much less of the processor, so the waterfall and the
  picture should keep up with the radio. Do they, right to the end of a Martin 1 or Scottie 1? Please send the log.
- **Weak Robot 36 pictures** (ISS passes, for one): where the signal fades, the picture should turn to plain speckle,
  without the blue stripes running down it that it had before, and a weak picture should hold its colors better. Please
  send the pictures and the log, and a recording if you had **Record each picture** on.
- **Watch for other picture types** (**Settings > Misc**): ticked, as it starts, **Analog Signal Detected** and the like
  show as before. Untick it: no note, and the mode you're listening for is received as before. RFpix also pauses this by
  itself when it falls more than 5 seconds behind, and the log says so.
- **Decode while sending** (**Settings > Misc**): ticked, as it starts, your own signal from another receiver should be
  decoded as before. Untick it and send again: nothing of yours should be decoded, and receiving should carry on by itself
  when the send ends. On a slower computer, does sending run more smoothly unticked?

## RF-Hybrid through sound that skips, and a radio link that stays busy (new in v0.9.5 beta)

**RF-Hybrid when the sound skips:** a web receiver's stream that stutters, or a busy computer, can lose or repeat a few
milliseconds of sound. RF-Hybrid now finds its place again after each skip, where before one could spoil or lose the picture.
- Listen to RF-Hybrid pictures through a web receiver (a KiwiSDR or WebSDR, with **This PC's sound**): are they found within
  about 10 seconds, and do they come out about as clean as the signal deserves?
- Pictures straight from the radio should be the same as in 0.9.4. If one is worse, or isn't found while the waterfall shows
  it, please send its recording and the log.

**The radio's link stays busy** (for radios on another computer): RFpix now asks the radio its frequency every second whichever
page is open, and while sending.
- Start RFpix, don't open **Settings**, and send a picture longer than your remote's time limit for a quiet link (30 seconds on
  KD9DD's): it should go out whole.
- Then open **Settings > Radio**: it should show the radio connected, with its frequency.
- Turn the radio or the remote program off while nothing is being sent: RFpix should notice and say it lost contact.

**A Kenwood's A/B button** (GitHub issue 63, a TS-570S): connect on **Settings > Radio**, then press the radio's A/B button. The
frequency shown should follow to the other VFO, as the mode does, and the tuning knob should change it there too. Other makes with
two VFOs aren't changed: if yours shows the wrong VFO's frequency, please say which radio it is.

## Sending to a radio on another computer (new in v0.9.4 beta)

RFpix can now send through a radio on another computer, over the network, if that computer runs a remote-control program that takes transmit sound over a WebSocket (such as KD9DD's FT-991A remote). In **Settings > Radio**, pick **Network: send to a remote radio (WebSocket)** in the **Send** list, type the remote program's address and password under it, and click **Test**. RFpix keys the remote radio through Hamlib: at the top of the same page, pick **Shared through rigctld** with the remote computer's address. To receive, pick **This PC's sound** for the browser showing the remote program. Please check:

- **Test** says it connected, and a wrong password says so (without keying the radio).
- **Connect** on **Settings > Radio**: with a wrong address or port, or a remote program that doesn't allow this computer, the message says what to check on the network, and doesn't mention a COM port.
- Pictures sent this way decode at the other end, analog and digital, with no gaps (the log says how much was played and any gaps).
- **Stop** in the middle unkeys the radio and stops the sound at once.
- Unkeying at the remote program stops RFpix's send with its message.

See *Sending to a radio on another computer* in the manual (Help page).

**An OK button on errors (new in v0.9.4 beta):** make an error appear (for example **Connect** on **Settings > Radio** with a wrong
address, or un-key at the remote while sending). A small **OK** beside it clears it. Leave an error on the Send tab and send again,
from any page: the old error goes as the new transmission starts. Ordinary messages have no OK.

**Larger text on the Help page (new in v0.9.4 beta):** the manual now fills the window, its usual text is a little larger, and
**A−** and **A+** at the top change its size, up to three times. Please check that it's easy to read on your screen, that
nothing is cut off at large sizes, and that the size is kept when you reopen RFpix.

**Also in 0.9.4, from a code review:**

- **The radio isn't left transmitting when it stops answering:** if the answer to the key command is lost, RFpix un-keys
  the radio; and while the radio is keyed, RFpix stays connected and keeps trying to un-key it, rather than disconnecting.
  If you can do it safely (low power, a dummy load, your hand near the radio), pull the network link while sending, put it
  back, and check the radio stops by itself.
- **This PC's sound:** the log now says when Windows marks breaks in it. If an RF-Hybrid picture is missed while the
  waterfall shows it, please send the log.
- **Two stations asking for missing pieces:** if a second station asks after the first answer has gone out, RFpix now
  sends new pieces. Before, while the first answer's bar still showed, it could send the same ones again.
- **Uploading to a website by FTPS or SFTP:** if RFpix's file of remembered servers can't be read, it now stops and says
  so, rather than trust whatever server answers. Uploads should otherwise work as before.
- **Changing the pictures folder** while listening: a picture that arrives during the move now comes along too.
- **Templates from other hams:** a damaged template or logo no longer closes RFpix. If one won't show, please send the file.
- **On a Mac:** if the radio's sound device goes away while sending, RFpix now stops and says so within a few seconds.

## Sound at any rate, the whole manual on the Help page, and a stricter P (new in v0.9.3 beta)

- **Sound at any rate:** RFpix now converts the radio's sound to the 48000 Hz its receivers use, so a card set to
  44100 Hz in Windows (or any other rate) decodes analog, RF-FM+ and RF-Hybrid too. Before, those got nothing at
  44100 and said nothing (KF5KWO's SignaLink, Dec 19, 2026). If your radio's device is set to 44100 Hz, please try
  receiving every mode, and check the log says *The sound comes at 44100 Hz: RFpix converts it to 48000 Hz*.
- **The whole manual on the Help page:** the contents on the left (a section at a time), **Search the manual**, the
  manual's pictures, links inside it going to that part of it, and the buttons to the sections either side. Close and
  reopen RFpix: the Help page opens where you left it. Tell us anything that shows wrongly (a table, a list, a picture).
- **RF-Hybrid pictures not found:** if one is on the waterfall but never shows *Receiving RF-Hybrid*, click **Record**
  before the next one and send the recording with your log. The log now notes how each RF-Hybrid search went, and when
  This PC's sound stops and starts.
- **RF-Hybrid's P is a step stricter** from P2 up (P5 36 dB PSNR and up, P4 30, P3 26, P2 22, P1 13): what RFpix called
  P2 should now look P1 to you, and P3 P2. Tell us how the "about P" on received pictures compares with what you'd give.

## RF-Hybrid's own folder and Video ID, and listening to this PC's sound (new in v0.9.2 beta)

- **RF-Hybrid's Video ID:** with RF-Hybrid picked on the Send tab, tick **Write RF-Hybrid on the waterfall before the
  picture**. "RF-Hybrid" is written on everyone's waterfall just before the picture (nothing else: RFpix stations get
  your callsign and the speed with the picture). Please check it reads on MMSSTV's or an SDR's waterfall, that the
  time box counts it, and that RFpix stations still find and decode the picture after it.
- **RF-Hybrid pictures in their own folder:** received RF-Hybrid pictures go to `Received\RF-Hybrid`, with a third
  list, **RF-Hybrid**, on the Gallery's Received tab; sent ones are marked RF-Hybrid. Pictures 0.9.1 kept in
  `Received\Analog` (and 0.9.0 in `Received\Digital`) move there when RFpix starts. Please check yours moved, with
  their details.
- **Website upload for RF-Hybrid:** website copies go to the copies folder's **RF-Hybrid** folder, and Settings > FTP
  server has a folder and **Pictures shown** for RF-Hybrid, starting as the analog ones (so your site doesn't change).
  Or tick **Upload all pictures to one folder** for one folder and one numbering. Please try both, and **Test the
  connection**.
- **This PC's sound:** in Settings > Radio, tick **Show this PC's sound** (unticking it goes back to the radio's input), and the **Receive** list offers **This PC's sound** choices: an output (every
  program played there) or, on Windows 11, one program (Chrome, say). Play a WebSDR or KiwiSDR with an SSTV, DRM or
  RF-Hybrid picture in your browser, pick it, and **Start listening**. Please tell us whether pictures decode, whether
  the waterfall keeps moving while nothing plays, and which Windows version you have. (Linux: the "Monitor of" inputs,
  listed the same way.)

## RF-Hybrid further down, the QSL card and log as one, a Tune button and a suggested report (new in v0.9.1 beta)

- **A Tune button on the Send tab,** beside **CW**: a steady 750 Hz tone at the Transmit level, to tune an antenna,
  until you click it again (it says **Stop** meanwhile), or for at most 30 seconds. RFpix leaves the radio's power to
  you, as WSJT-X does. Please try it with your tuner, and check Stop releases the transmitter at once.
- **RF-Hybrid pictures are kept with the analog ones:** received RF-Hybrid pictures now go to `Received\Analog` and the
  Gallery's analog list (it's mostly analog), and sent ones are marked Analog; website copies and uploads go to the
  Analog folders too. RF-Hybrid pictures that 0.9.0 saved in `Received\Digital` move to `Received\Analog` when RFpix
  starts. Please check yours moved, with their details, and that a new one lands in Analog.
- **RF-Hybrid on uneven noise:** the receiver now weighs each tone by its own noise when the noise isn't even
  (a birdie, splatter, a tilted receive filter). Nothing to set. Please note whether weak RF-Hybrid pictures come
  through more often on a noisy band, and that strong ones look as before.
- **Weak RF-Hybrid found further down:** when the receiver hears something like RF-Hybrid but can't tell its speed from
  the last 8 seconds, it now looks back over 40 seconds. Weak DD20W and DD60W pictures are found 1 to 2 dB further
  down, 20 to 45 seconds after they start. Please note whether weak pictures that were missed before now come through,
  and that noise alone still doesn't start one.
- **Received picture thumbnails on the Send tab:** with a template that shows a received picture (such as **Reply with
  their picture**), the **Received picture** button shows the chosen one small; click it for the last 5 as thumbnails,
  or **Older…** to pick an earlier one. The newest is chosen until you pick another, and a new arrival takes over until
  then. Please check that picking one fills in **To**, and that a picture arriving doesn't change a hand-picked one.
- **A template with no picture:** pick a template (CQ, say) with no picture open, and **As sent** shows it on black,
  ready to send in any mode. Please check it sends, that opening a picture replaces the black, and that **None** with
  no picture goes back to *Open a picture to send*.
- **RF-FM+ shows only its own boxes on the Receive tab:** Offset, Clock and Strength (DRM's readings) no longer show for
  RF-FM+, and the Reed-Solomon box is now **Repair**, with the sender's choice (*Fountain 20%*, 50% or 75%). That needs
  the sender on this version too (one more byte in the details RF-FM+ already sends, in version 1.1 of its spec);
  from 0.9.0 or earlier it reads just *Fountain*. Please check both.
- **The QSL card and the log filled from one place:** pick **QSL** on the Send tab and its details show (Call, Name,
  RST sent, RST rcvd, Their grid, Comment, Frequency). Type in them, or in **Log QSO**: each should follow the other,
  and the card as you type. A new card (**QSL Card Editor**, **New card…**) is laid out like a paper card, with a QSO
  table (Date, UTC, MHz, Mode, RST); in the editor its log items can be moved, styled and switched on or off, and the
  table's columns and headings changed, but not removed. Please check a card made in 0.9.0 still looks the same, that
  **Log QSO** shows a **Start** (the contact's first picture) and an **End** (the card), and that **Log** clears the
  contact for the next station. And please tell us whether the table is readable in an analog mode on the air.
- **A suggested report:** when a picture comes in from the contact's call, RFpix suggests RST sent (as **595 P4**, or
  RSV or P alone: **Settings > Logging**), in the box if it's empty, else beside it to click. Please tell us how the
  suggestions compare with the reports you'd give, above all for analog pictures.
- **Change and add words on As sent:** double-click a template's text on the **As sent** picture to change its words
  (codes and all), right-click an empty spot for **Add text here**, right-click a text for its color. For this picture
  only, unless you right-click **Save to template** (or **Save all changes to template**; RFpix's own templates go into a
  new one). Please check the template is unchanged until you save, and that it works with **None** too.
- **US spelling throughout** (color, favorite, gray, center).
- **A new address for test results:** please email them, and your recordings, to **RFpix.KD9DD@gmail.com** (the
  Help page and this guide say so too).
- **Receive tab, test results:** the last test's result (Test 22 …) now goes when a picture that isn't a test comes in.
- **Help page:** the Troubleshooting section no longer shows a "!" and a link where the manual has a picture.
- **RF-Hybrid's estimate on weak signals:** below a Quality of 0 dB the **Picture** box now says about P2 (it said
  about P3 there, where pictures measured P1 on the air). Please tell us how it compares with what you see; it's made
  for photos, so test cards and text measure about a step lower.
- **Website upload:** if the connection drops while RFpix moves the pictures up (image1 to image2 and so on), the
  next upload now closes the gap, so the site never shows an empty place for more than one picture.
- **"Signal Detected" on the Receive tab:** while listening for one mode, RFpix notes when it hears another
  (**⚠ Analog Signal Detected**, **DRM**, **RF-FM+** or **RF-Hybrid Signal Detected**) with a **Switch** button; it
  never switches by itself. Please check it appears for each mode (a station sending another mode, or Play
  recording…), that noise and voice don't set it off, and that Switch catches the next picture.

## RF-Hybrid's weak-path speeds, serial framing and template favorites (new in v0.9.0 beta)

- **Two new RF-Hybrid speeds for weak signals:** **DD20W** (320 × 240, 40 s) and **DD60W** (640 × 496, 2:00) send
  the same pictures as DD20 and DD60 in twice the time. On the test bench they get a picture through signals about
  4 dB weaker, and a cleaner picture wherever both get through. The Speed list now reads DD20, DD20W, DD60, DD60W,
  DD90. Please try them on a weak or fading band beside DD20 and DD60, and tell us how they compare. Drive the radio
  as usual (ALC barely moving). Only RFpix 0.9.0 or newer receives them.
- **Tests 22 and 23** on the Beta Testing page send DD20W and DD60W (listen with RF-Hybrid picked).
- **Data bits and Stop bits** beside Handshake, for an "other" radio on a COM port, as WSJT-X offers. Leave them on
  **Default** unless your radio or interface box is set to something else (Handshake, Data bits and Stop bits all start on **Default**, called "The radio's usual" in the first 0.9.0 builds).
- **Fixed on the way:** the RF-Hybrid receiver kept only the last 100 seconds of sound, shorter than DD60W.
- **Templates in your own order:** in the **Template…** window, drag a tile or use its ◀ ▶ arrows to arrange them
  (RFpix's own included), and **Hide** the ones you never use (**Show hidden** brings them back). The first five are
  your **favorites**: buttons beside Template… on the Send tab, with **None**, by short labels you can change
  (right-click one, or the editor's **Short label** box, up to 8 characters). Please try arranging, hiding and renaming,
  and tell us how the labels look.
- **Change a template's words on the Send tab:** in the editor, tick **Change on the Send tab** for a text item and name
  its box; the box then shows below the favorites. What you type is remembered; ↺ puts the template's text back.
- **Template items resize from any corner:** in the template editor, a received picture or circle (they start at the top
  right) should now grow from its lower-left corner. Try each corner.
- **Move, resize or hide a template's boxes on As sent:** with a template on, click a box (or the received picture) on the
  **As sent** picture, drag it, drag a corner, right-click **Hide for this picture**. Check the template itself is
  unchanged (open it in the editor), and that opening another picture puts the template's own layout back.
- **QSL cards:** in the template window click **QSL Card Editor**, make a card with **New card…** (try a background picture,
  **Zoom** and **Move the background**), and save it. On the Send tab pick **QSL**: the card should replace the picture,
  filled in, in each mode (check the trimming in Martin 1 and Robot 36: nothing inside the dashed line should be cut).
  With the radio connected the Frequency box fills in by itself; without it, Send should ask you to type it. After
  sending, Log QSO should open, filled in. Please try sending a card to another station and tell us how it looks.
- **A CW ID after the tests:** on the Beta Testing page, tick **Send my callsign in CW after the test** and your callsign
  follows each test in Morse code, half a second after it (any mode). Please check it's heard after a DRM, an RF-FM+
  and an RF-Hybrid test, and that the receiving station still scores the test.
- **RF-FM+ profiles keep the Transmit level:** set the level (or find it with the **Level check** and click **Use this
  level**), then **Save as profile…**: picking that profile later puts the slider back there. After a level check, with
  a profile picked, **Save to this profile** keeps the new level in it. Moving the slider by hand shows a note under it
  (*Profile: −24 dB*) until you pick the profile again. Please check it with two profiles at different levels.

## FlexRadio and other virtual-port radios, bitmaps and dropping pictures (new in v0.8.3 beta)

- **Two new choices in the Radio list:** **PTT port only** keys the radio with RTS or DTR on a serial port and
  doesn't control it, as MMSSTV does (for example a FlexRadio's SmartSDR CAT PTT port). **Other radio over the
  network** takes a Hamlib model number and an address such as localhost:5002.
- **Handshake** (Default, None, Hardware) for an "other" radio. If a radio on a virtual port (SmartSDR CAT and
  similar) doesn't answer with the default handshake, RFpix tries again with None by itself and says so in the log.
- **Clearer messages** when a network radio is given a COM port, or a COM port is given a network address.
- **The manual and the Help page explain four ways to use a FlexRadio** (PTT port, CAT port, TCP, VOX). If you have
  a FlexRadio, please try one and tell us which worked.
- **Bitmaps that wouldn't open now do:** some programs write a BMP whose header gives its size wrongly, and RFpix
  refused them. If a picture still won't open, the log now says why.
- **Drop a picture anywhere on the Send tab:** before, the empty picture boxes showed the "no" cursor and only
  the bottom of the page took a drop.

## RF-Hybrid speed names, a safer website upload and the Split template (new in v0.8.2 beta)

- **RF-Hybrid's speeds have names:** **DD20** (320 × 240, 20 s), **DD60** (640 × 496, 60 s) and **DD90**
  (800 × 616, 90 s). The Send tab's Speed list shows each one's size and time. The signal hasn't changed, so 0.8.0
  and 0.8.1 still receive them (under the old names). Please check the names show on both ends.
- **The website's server is remembered the first time** (FTPS and SFTP): if a different server ever answers, RFpix
  stops before sending your password and says so. A host's renewed certificate is accepted by itself. If you upload
  by FTPS or SFTP, please tell us if an upload that used to work is now refused (**Forget the remembered server** on
  **Settings > FTP server** clears it).
- **A Split template:** "CQ de" your callsign across the top and "Listening on" a frequency along the bottom, typed
  in a new **Listening on** box on the Send tab (the %qsy code, for your own templates too).
- **Circles in the template editor** (with a ring, round or oval), and **round received pictures** for replies.
- **The user manual is reorganized by task:** setting up, receiving, sending (a section for each mode),
  gallery and website, and help. The Help page's troubleshooting is section 20.

## Doubling, tidier pages, an Operator tab and a Help page (new in v0.8.1 beta)

- **Doubling:** when a louder station starts an analog picture on top of one arriving and its VIS code is lost,
  RFpix now keeps the first picture to its end (marked doubled) and receives the second beside it, as MMSSTV keeps
  the first. Before, the first was cut off where the second was found. Please send the automatic recordings when it
  happens, with MMSSTV's copies if you have them.
- **Voice isn't taken for a start code:** people talking on the frequency (over a weak picture, or between
  pictures) no longer start "pictures" of noise that cut the real one off (7 in 4 minutes in one recording).
  Please tell us if a real analog picture fails to start, or a picture of noise still appears.
- **RF-Hybrid's Picture box:** every RF-Hybrid picture now shows an estimated P report beside its Quality
  (*about P3*), in the caption, the Gallery and the log, cleared at the next picture. Please give the picture your
  own P report too and note both: it shows how well the estimate holds on the air.
- **Only what each mode uses:** on the Receive tab, **Analog auto slant** and **Weak signals** show only with
  **Analog SSTV** picked. On the Send tab, **Repeater time-out** and **Lead-in** always show for **RF-FM+**; for
  **DRM** and **Analog SSTV** only with **Show the repeater time-out and lead-in for DRM and Analog SSTV** ticked on
  **Settings > Operator** (unticked: no time-out, the usual 0.3 s lead-in). Updating from 0.8.0 it starts ticked if
  you were using a time-out or a longer lead-in: please check DRM through the repeater still behaves as before.
- **Settings:** a new **Operator** tab (callsign, grid square, waterfall text, the repeater box); **Sound-card
  calibration** is now on the **Radio** tab, under the sound devices; a tall tab now scrolls at its normal size
  instead of the whole page shrinking. Please check your settings all came across.
- **Help page** (new, in the list on the left): RFpix's version and **Check for new versions now**, **Save log for
  help** (moved from Misc), **Your files** with **Open** buttons, and the manual's Troubleshooting section. Please
  try each button, and say if anything in Troubleshooting looks wrong.

## Four modes, RF-Hybrid, and the new names (new in v0.8.0 beta)

- **Four mode choices: Analog SSTV · DRM · RF-FM+ · RF-Hybrid**, on both the Send tab (*Send as*) and the
  Receive tab (*Listening for*), kept in step: change it on either and both follow. **Digital is now DRM**
  (HamDRM), and **RFpix FM is now RF-FM+**, its own choice (it was in Digital's Signal list). The signals on the
  air haven't changed: older RFpix still receives them, under the old names.
- **Receive decodes only the mode picked:** with DRM, only HamDRM; with RF-FM+, only RF-FM+ (before, Digital
  decoded both). **For a test, the receiving station picks the test's mode:** DRM for tests 1-13, RF-FM+ for
  14-17 and 21, RF-Hybrid for 18-20.
- **Each page shows only its mode's options:** please check each mode on the Send tab (the Level check with
  RF-FM+ only; the profiles for DRM or RF-FM+) and that your settings came across from 0.7.6.
- **Waterfall marks for each mode:** DRM's three lines (725, 1475, 1850 Hz); RF-FM+'s band edges (dashed, about
  305 and 2977 Hz); RF-Hybrid's three steady tones (328, 1500, 2672 Hz); analog's S, B, V, W.
- **RF-Hybrid**, RFpix's picture mode for HF, is new to the public RFpix (tested in RFpix-Fast since Nov 2026):

  RF-Hybrid sends the picture's outline as tough digital data and its detail as analog, so a weak or fading HF
  signal gives a grainier picture rather than none. **Both stations** need RFpix 0.8.0 or newer with **RF-Hybrid**
  picked. **Sending:** pick a speed (DD20: 320 × 240 in 20 s, DD60: 640 × 496 in 60 s, or DD90: 800 × 616 in 90 s), open a picture
  and click **Send**; the picture is fitted to the speed's frame (Fill or Whole, as for analog), your callsign and
  the picture's name go with it, and **Send my callsign in CW after the picture** is ticked to start with. It's
  for HF: no repeater time-out or lead-in; use your normal digital transmit level on SSB. **On the FT-991A, send
  in plain USB** (untick its data-mode box on Settings > Radio): its DATA-USB cut RF-Hybrid's band in half on
  10 m. **Receiving:** *Receiving RF-Hybrid* a few seconds in; a grainy whole picture appears once about a
  quarter has arrived, and sharpens until the end. **Tests 18, 19 and 20** send it at each speed with a fixed
  picture; the receiving station scores it (PSNR, about P…) and logs it like the other tests.

  **Please note for each RF-Hybrid picture:** the speed, the band and time, the S-meter and any fading or flutter,
  the Quality box, how far in the picture first appeared, and how it looked at the end (a P report is fine).
  Recordings (Record each picture) of weak or fading ones are especially useful.

## Two stations at once, and an earlier picture stays on the screen (new in v0.7.6 beta)

- **Two stations at once:** when a picture starts while another is arriving, RFpix now keeps receiving the
  first one too. If both stations were sending ("doubling"), you get both pictures, the first marked *doubled*;
  if the first had stopped, it's saved as far as it got. Before, the first picture just stopped where the second
  started. Please compare with MMSSTV when it happens, and send the automatic recordings.
- **An earlier picture stays on the screen:** with **‹ Earlier**, an older analog picture now stays on the screen
  while new ones arrive (they're still received and saved; a line under the picture says what's arriving).
  **Later ›** past the newest goes back to the pictures as they arrive. Before, the arriving picture took the
  screen back after a moment.

## Recording each picture, weak analog signals, test 21, the treble boost, and better logs (new in v0.7.5 beta)

- **Weak signals** (Receive tab, under the picture): try each of **Shorter guessing**, **Own share** and
  **No smoothing** on weak or fading analog pictures, side by side with MMSSTV if you can. Changing it redraws the
  picture on the screen at once; **‹ Earlier** and **Later ›** step through the last 5 analog pictures. Check the
  Gallery copy changes too. Please say which one you'd want as the starting choice.
- **Black-and-white modes B/W 8 and B/W 12** (new): received, and on the Send tab's mode list. If you can, send
  one from MMSSTV and check RFpix receives it, and send one from RFpix and check MMSSTV does.
- **A picture whose sender's timing jumps** (a hiccup on the sending computer, during a fade) now carries on as
  one picture, as in MMSSTV; before, RFpix saved two halves, the second "joined partway". Tell us if you still get
  two halves of one picture.
- **Weak VIS codes:** pictures that used to come out as noise because a weak start code was read as the wrong mode
  (a Martin 1 as Robot 36 or Robot 72) should now start in the right mode. Robot pictures in deep fades should go
  gray rather than green.

- **Record each picture** (Receive tab, under Record): tick it and leave RFpix listening. Each picture should
  get its own recording in Documents\RFpix\Recordings\Automatic, starting a few seconds before the picture
  and ending a few seconds after, named for the picture (e.g. *SSTV Martin 2* or *RFpix FM*). Check that
  nothing is recorded between pictures, and that **Play recording…** decodes them. On Settings > Misc, under
  **Automatic recordings**, set the days (1 to 7) and the MB: the oldest should go first. These recordings are
  the most useful thing to send with a report of a picture that didn't come through.
- **Test 21** sends RFpix FM 6 (the fastest speed) with its own picture. Please send it where FM 5 (test 17)
  comes through well, and note the Quality box at each station.
- **The FM treble boost** (Settings > Radio) now goes on only when a picture goes out in data mode (the radio
  in DATA-FM, or RFpix switching it there). In plain FM the radio adds the boost itself, and RFpix's on top
  boosted the treble twice. The log line for each transmission says whether it was added.
- **The same test from several stations** (or the same picture sent again) is now logged and scored as
  received each time, crediting each sender. Before, after the first, the rest were logged "not complete".
- **The log says more**: lost or gap-filled sound, and for each RFpix FM transmission how many frames were
  heard, how many blocks decoded and the quality range. If pictures stop completing at a good signal, please
  send the log (and click **Record** before restarting RFpix: it keeps the last 30 seconds).

## Analog pictures, listening for one kind, and FM 6 (new in v0.7.4 beta)

- **Analog pictures on a weak or fading band** should no longer have vertical streaks, and should be a little
  sharper and less speckled. Please compare with MMSSTV on the same picture.
- **An analog picture whose sync pulses are lost keeps being drawn** on its timing (the Receive tab says
  *still drawing on its timing*), as MMSSTV does, instead of stopping at that line. Where the sender
  really stopped, the picture should end about there, not fill up with noise.
- **The Receive tab decodes the kind of picture picked on the Send tab**: Digital (HamDRM and RFpix FM) or
  Analog SSTV; the line under the level meter says which. Please check that analog "pictures" no longer
  start by themselves between, or at the start of, RFpix FM pictures, and that switching the Send tab
  switches what's received. **To receive the analog test pictures, or anyone's analog pictures, pick
  Analog SSTV on the Send tab.**
- **Level check** (Send tab, Digital, beside Send): sends about 18 seconds of RFpix FM in six steps 3 dB apart
  around your Transmit level. Every listening RFpix 0.7.4 or newer shows which step came through best (Receive
  tab, under the picture's details), to read out over the air; the sender picks that step and clicks **Use this
  level**. Please try it on the net: note each station's best step and quality, then send a picture at the level
  chosen and compare the Quality box with before.
- **FM 6** is on the Send tab's Speed list: the fastest RFpix FM speed (11 kbit/s), for a very clean signal
  only (the receiving station's Quality box near 30 dB). Please try it where FM 5 comes through well, and
  note the Quality box.

## Auto slant on the Receive tab (new in v0.7.3 beta)

- The **Analog auto slant** tick box is now on the Receive tab, under the received picture, instead of
  Settings > Misc. It's the same setting (your choice carries over), and it takes effect from the next
  analog picture. Please check it's there, and that unticking it still works as before.

## A better analog receiver, Auto slant, and a CW ID after digital pictures (new in v0.7.2 beta)

- **Analog receiving** is much better on weak and fading signals: RFpix now reads the VIS start code
  through heavy noise and fading, has much less speckle on weak pictures, and draws lines lost in a fade
  from the lines above instead of as random color. On a strong, clean signal the very finest detail is a
  little softer than before. Please compare with MMSSTV on the same picture, on HF and through the
  repeater, and tell us which looks better.
- **Auto slant** (ticked to start with; on the Receive tab since 0.7.3 beta): RFpix keeps analog pictures straight even when
  the sending station's sound card is a little off. Untick it to work like MMSSTV with its own Auto slant
  off.
- **Send tab, Digital: Send my callsign in CW after the picture** (under Transmit time, unticked to start
  with): your callsign in CW half a second after each digital picture sent from the Send tab.

## RFpix FM: RFpix's own signal for FM radios (new in v0.7.1 beta)

RFpix can now send pictures with its own signal made for FM radios, simplex or through a repeater:
on the Send tab, **Signal** list, **RFpix FM**, then a **Speed** (FM 1 to FM 5). On the test bench
it's about twice as fast as HamDRM for the same signal. RFpix 0.7.1 receives it automatically, beside
HamDRM (EasyPal and QSSTV don't). Please try:

1. **Tests 14 to 17** (Beta Testing page) through the repeater and on simplex, at your normal
   transmit level, then test 16 and 17 again with the level 6 dB higher.
2. **Record** each one on the receiving computer (Receive tab), and note the Quality box.
3. A picture of your own from the Send tab with **RFpix FM**, **FM 3**.
4. **Missing pieces:** send test 16, and on the receiving computer stop listening (or turn the
   volume down) partway through. When it ends, the picture is listed under **Missing pieces**
   ("RFpix FM"): click **Ask for them (BSR)**. On the sending computer a bar appears at the top of the
   TX/RX page: click **Send the pieces**. The picture should complete on the receiving computer.

Send the test results file and the recordings to RFpix.KD9DD@gmail.com.

**FT-991A on SSB:** set menu 059 to DIRECT FREQ, and leave 062 DATA MODE on PSK and 065 OTHER SHIFT
on 0 (their factory settings), or pictures land off the marks or the waterfall stops at about 1500 Hz.

## Linux, moving the Gallery, and replying with their picture (new in v0.6.0 beta)

- **Mac fix:** Start listening and Send failed with *"error -66680"* (the Mac couldn't find the sound
  device): RFpix read the Mac's device names wrongly. Fixed; your sound device choices are put right
  by themselves. The first time you click **Start listening**, macOS now asks whether RFpix may use
  the microphone: click **Allow**, then **Start listening** again.
- **Linux** (new): see **On Linux** below.
- **Gallery** page: **Change folder…** keeps your received and sent pictures somewhere else (a
  bigger drive, say). If you have pictures already, choose **Move my pictures there** (they're
  copied and checked before the old ones are removed) or **Start empty there**. The line under the
  tabs says where the pictures are. Please try moving a few to a USB stick and back.
- The Gallery's own file in each picture folder is now hidden.
- **Templates:** a new item, **+ Received picture**, shows a picture you received in a box, so
  you can send it back with your report. Try the new **Reply with their picture** template: on the
  Send tab, pick the picture in **Received picture** (the newest is picked for you) and its
  sender's callsign goes in **To**.
- **Settings > FTP server:** **Upload analog pictures found without their VIS code, when at least
  … of the picture arrived** (25%, 50%, 75% or 100%; 50% to start with). Pictures with their VIS
  code always upload.
- **Receive level** slider: now just says to adjust it for the best image reception. The Level bar
  still turns yellow when the sound is too quiet.

## On Linux (new in v0.6.0 beta)

This is the first Linux version, and it hasn't been tried with a radio yet: please tell us how it
goes. It runs on 64-bit PCs and on the Raspberry Pi 4 and 5 (64-bit Raspberry Pi OS); Ubuntu 22.04,
Debian 12, Mint 21 or newer.

- **rfpix_…_linux_amd64.deb** (PCs) or **rfpix_…_linux_arm64.deb** (Raspberry Pi): for Ubuntu,
  Mint, Debian and Raspberry Pi OS. Open it to install, or `sudo apt install ./rfpix_*.deb`. RFpix
  then appears in the menu, and `rfpix` starts it.
- **RFpix-x.y.z-beta-linux-x64.AppImage** (PCs) or **-linux-arm64.AppImage** (Raspberry Pi): one
  file for any other Linux. Make it runnable (right-click, **Properties > Permissions > Allow
  executing file as program**, or `chmod +x`), then double-click it.

On Linux:
- To use the radio's port, you must be in the **dialout** group: run `sudo usermod -aG dialout $USER`
  once, then log out and back in.
- The radio's port is named like **/dev/ttyUSB0**, with the adapter's name beside it (the FT-991A's
  show as *Enhanced* and *Standard*).
- Sound goes through the system's sound server (PipeWire or PulseAudio). The Receive level slider
  sets the radio's recording level there.
- Settings are in **~/.config/RFpix**; pictures in **Documents/RFpix**, as elsewhere.
- Ham Radio Deluxe is Windows-only: use Hamlib (CAT), rigctld or flrig, or VOX.
- When a newer version is out, RFpix says so when it starts, with a **Download** button for the same
  kind (.deb or AppImage).

## Receive level slider, and new-version notices on Windows (new in v0.5.3 beta)

- **Receive** tab: a **Receive level** slider under the Level bar sets the radio's recording level
  (the same one as in Windows' Sound settings, or the Mac's input volume), so there's no need to go
  into Windows' settings. While a picture comes in, set it so the **Level** reads **-30 to -20 dB**.
  The Level bar now turns **yellow** below -30 dB (too quiet for pictures to decode), as well as
  orange above -6 dB (too loud). Please try the slider with your radio, and check WSJT-X or EasyPal
  still have the level they need afterwards: they hear the same level.
- **Windows:** RFpix now says when a newer version is out, at the bottom left when it starts, with
  a **Download** button for the installer (as it already did on the Mac). **Settings > Misc** can
  turn this off.
- The user manual explains setting the receive level.

## On a Mac (new in v0.5.2 beta)

This is the first Mac version, and it hasn't been tried with a radio yet: please tell us how it goes.
It needs macOS 14 (Sonoma) or newer. Download the installer for your kind of Mac
(Apple menu > **About This Mac**: *Chip: Apple M…* is Apple Silicon, *Processor: Intel* is Intel):

- **RFpix-x.y.z-mac-apple-silicon.pkg** for Apple Silicon Macs (M1 and newer)
- **RFpix-x.y.z-mac-intel.pkg** for Intel Macs

1. Open the .pkg. Because RFpix isn't signed by Apple, macOS says it *"Not Opened"*: click **Done**.
2. Open **System Settings > Privacy & Security**, scroll down to the message about the RFpix
   installer, click **Open Anyway** and type your Mac password. The installer opens.
3. Click **Continue** and **Install**. RFpix goes in your **Applications** folder.
4. The first time you click **Start listening**, macOS asks whether RFpix may use the
   microphone: click **Allow** (the radio's sound input counts as a microphone), and RFpix starts
   listening by itself. If you clicked Don't Allow, turn RFpix on in **System Settings > Privacy &
   Security > Microphone**, then click **Start listening**.
   (macOS may ask again after each update, because RFpix isn't signed by Apple.)

**Updating:** when a newer version is out, RFpix says so at the bottom left when it starts, with a
**Download** button. Quit RFpix, open the downloaded installer (steps 1 and 2 again) and install:
it replaces the old RFpix, and your settings and pictures stay. (You can turn this check off in
**Settings > Misc**.)

On the Mac:
- The radio's sound devices are usually called **USB Audio CODEC**. Renaming them in **Audio MIDI
  Setup** (in Applications > Utilities) makes them easier to tell apart.
- The radio's port is named like **/dev/cu.usbserial-…** or **/dev/cu.SLAB_USBtoUART**.
- Your pictures are in **Documents/RFpix** as on Windows, and the settings in the hidden folder
  **~/Library/Application Support/RFpix**. Website copies go to **Documents/RFpix/Website copies** unless you choose another folder.
- Deleting a picture in the Gallery moves it to the Trash, and **Show in folder** opens Finder.
- Ham Radio Deluxe is Windows-only, so on the Mac use Hamlib (CAT) or VOX.

Please try receiving first, then **Test PTT**, then sending, and report anything odd.

## Receiving tests (the most useful help)

1. At the bottom of the **Settings** page's **Radio** tab, pick your radio's sound input (usually *Microphone (USB Audio CODEC)*)
   and output (usually *Speakers (USB Audio CODEC)*).
2. On the **TX/RX** page's **Receive** tab, click **Start listening**. Tune to the agreed
   frequency (USB on HF).
   **Set the receive level:** while a picture is coming in, adjust the **Receive level** slider
   (under the Level bar) for the best image reception. A yellow Level bar is too quiet: pictures
   may not decode. Orange is too loud.
3. That's all. When a test transmission ends, RFpix shows a line such as
   **"Test 2 from KD9DD: perfect · quality 24 dB (needs about 11)"**,
   or how many of the picture's pieces arrived if it didn't come through. Each sending is judged
   on its own: if a test is sent twice, the second isn't helped by pieces from the first.
4. Every test received is added to **Documents\RFpix\Test results.csv** (button:
   **Open test results**). It opens in Excel. **Please email that file to RFpix.KD9DD@gmail.com.**
5. If something odd happens, click **Record** before the next test: the recording
   (in Documents\RFpix\Recordings) shows exactly what your radio heard.

## Sending tests

1. **Settings** page, **Radio** tab: pick your radio, its COM port and how it's keyed (CAT, RTS,
   DTR or VOX), then **Connect** and **Test PTT**. (Use a dummy load or low power for the PTT test.)
   On the **Operator** tab, type your callsign: it's sent with every transmission.
2. **Beta Testing** page: pick a test and click **Send**. (The sound output is the one picked
   on the Settings page's Radio tab, at the bottom.) RFpix goes on listening on the TX/RX page's
   Receive tab while you send.
3. **Level:** leave the radio's Windows volume where your other programs need it and set the
   level with RFpix's slider. Start around **−30 dB** and raise it until the radio's ALC
   barely moves. The slider works while sending. Too much level is the most common cause
   of failed pictures: the settings still decode but the picture doesn't.

| Test | Settings | Tests |
| --- | --- | --- |
| 1 | Mode B · 2.5 kHz · 4-QAM · long · high | the toughest: try this first |
| 2 | Mode B · 2.5 kHz · 16-QAM · long · high | the usual net setting |
| 4 | Mode B · 2.5 kHz · 64-QAM · long · high | fastest, needs a very clean signal |
| 5 | Mode A · 2.5 kHz · 16-QAM · long · high | mode A: for steady paths |
| 6 | Mode E · 2.5 kHz · 16-QAM · long · high | mode E: for fast-changing paths |
| 10 | Mode B · 2.5 kHz · 16-QAM · long · high · RS2 | test 2 with Reed-Solomon: rebuilds up to a quarter missing |
| 11 | Mode B · 2.5 kHz · 16-QAM · long · high · Fountain 20% | test 2 with the fountain code: the quickest (RFpix only) |
| 12 | Mode B · 2.5 kHz · 16-QAM · long · high · Fountain 50% | everyday fountain code: compare with test 10 (RFpix only) |
| 13 | Mode B · 2.5 kHz · 16-QAM · long · high · Fountain 75% | the fountain code for bad conditions (RFpix only) |
| 14 | RFpix FM 2 · Fountain 20% | RFpix FM: tough (RFpix 0.7.1 or newer, FM radios) |
| 15 | RFpix FM 3 · Fountain 20% | RFpix FM: the usual speed (RFpix 0.7.1 or newer) |
| 16 | RFpix FM 4 · Fountain 20% | RFpix FM: fast, needs a fair signal (RFpix 0.7.1 or newer) |
| 17 | RFpix FM 5 · Fountain 20% | RFpix FM: fast, level a little hot (RFpix 0.7.1 or newer) |
| 21 | RFpix FM 6 · Fountain 20% | RFpix FM: the fastest, very clean signal only (RFpix 0.7.5 or newer) |

Tests 3, 7, 8 and 9 have been retired; their numbers aren't used again.

## Sending your own pictures (new in v0.3.3)

1. **TX/RX** page, **Send** tab: click **Open picture…** or drag a picture onto the page.
   Phone photos (including iPhone HEIC) are fine.
2. RFpix fits it to the **transmit time** (2:00 unless changed) as soon as it opens, making the
   picture smaller and compressing it; it fits it again when you change the format, settings or
   time. The **Size** and **Quality** sliders fine-tune the result. The box on the right shows
   how long it will take: green fits the target (the automatic fit may use 3 seconds extra),
   yellow is up to 7 seconds over, red is more.
3. **Original** and **As sent** are side by side. Tick **Zoom to full size** to check small text,
   and drag either picture to look around.
4. **Format:** JPEG 2000 (the default) and JPEG are shown by QSSTV, EasyPal and RFpix.
   **AVIF** looks sharper for its size, so pictures go out sharper or faster, but **only RFpix
   shows it**: use it only when everyone receiving has RFpix.
5. The settings (mode, bandwidth, QAM, interleave, protection, Reed-Solomon) are drop-downs.
   **Net repeater (70 cm)** is built in; **Save as profile…** keeps your own.
6. The level and **Send** are under the As sent picture and work as for the tests. Please report how the pictures arrived,
   and anything on the Send tab that's confusing or doesn't work.

## Beta: Ham Radio Deluxe, and analog pictures without VIS (new in v0.5.2 beta)

- **Settings > Radio**: pick **Shared through Ham Radio Deluxe** when HRD's Rig Control has the
  radio. Start HRD and connect it to the radio first, then click **Connect** in RFpix (the address is
  usually localhost:7809). RFpix keys the radio with HRD's TX button (or use VOX), shows the frequency
  and mode, and can switch data mode while transmitting (tick the box; on an IC-9700 it's HRD's Data
  button). Please try **Test PTT**, and say what the status line reports about data mode.
- **Receive** tab: an analog picture whose VIS code was missed (you started listening partway
  through, or the code was lost in noise) is now found from its sync pulses, after about five lines.
  It starts at the top of the frame with the line it was found on, and is saved and uploaded like
  the others, marked "joined partway". Please try starting to listen in the middle of a picture.
- **Settings > Misc**: the callsign box now sits under its label.
- The **Alpha Testing** page is now **Beta Testing**.

## Screens that fit the window (new in v0.5.1)

- Every page (and the pop-out Receive window) now **shrinks to fit** when the window is too small
  for it, so the buttons stay in view without scrolling. It never grows bigger than normal, and
  never shrinks below 60%; in a window smaller than that, the page scrolls. Please try making the
  window small and large, on each page, and say where anything looks wrong or gets cut off.
- **Send** tab: in a short window the two pictures get smaller first, so everything else keeps its
  normal size for longer.
- **Receive** tab: the signal and settings boxes now show only while a picture is arriving; their
  space stays, empty, the rest of the time. In a narrow window the boxes wrap onto more lines.
- **Send** tab, time on the air: the note about waterfall text no longer says where it's set.

## Analog like MMSSTV, and the other changes in v0.5.0

- **Analog SSTV sending**: pictures now go out as MMSSTV sends them: a short preamble (eight quick
  tones, 0.8 second) before the VIS code, and your callsign as an **FSK ID** (a short warble) after
  the picture. MMSSTV and QSSTV show the FSK ID as who sent it: please check they do.
  Under the analog mode, **Send my callsign in CW after the picture** adds your callsign in Morse
  code half a second later (the same tone and speed as the CW button).
- **Fill the frame / Whole picture**: the picture as sent now changes both ways.
- **Previews**: the two pictures on the Send tab are 10% smaller.
- **Receive** tab: while listening, the digital boxes always show (Offset, Clock, Strength,
  Quality, Mode, Bandwidth, QAM, Interleave, Protection, Reed-Solomon, From), empty unless a
  digital picture is arriving. While an analog picture arrives they're replaced by analog boxes:
  Mode, Line ___ of ___, and From (the sender's FSK ID). When a picture ends, its boxes keep its
  details until the next picture starts. A picture whose FSK ID is read gets that callsign in the
  Gallery.
- **Waterfall**: with the Send tab set to Analog (or while an analog picture arrives), the marks
  change to SSTV's tones: S 1200 Hz (sync), B 1500 Hz (black), V 1900 Hz (VIS leader) and
  W 2300 Hz (white). Point at a mark to see what it is.
- **Gallery**: the Received tab shows Digital pictures on the left and Analog on the right; the
  Sent tab says Analog or Digital beside each picture's time.
- **Settings > FTP server**: **Pictures shown Digital** and **Pictures shown Analog** set how many
  of each the website keeps (for example 3 digital and 12 analog). Click **Save**.
- **Settings > Radio**: the sound devices (receive input and send output) are now at the bottom
  of this tab; the Audio tab is gone.
- **Settings > Misc**: **Your grid square (QTH)**, 4 or 6 characters. Templates can show it with
  the **%qth** code.

## Digital and analog kept apart, signal boxes (new in v0.4.5)

- **Received pictures**: HamDRM pictures now go to `Received\Digital` and analog SSTV pictures to
  `Received\Analog`. Pictures already in `Received` stay where they are; the Gallery's Received
  tab shows all three folders together.
- **Website copies**: copies go to the Digital and Analog subfolders of the copies folder (for
  example `C:\FTPIMAGE\Digital`). **Settings > FTP server** has two server folders, one for each;
  each kind gets its own image1 to image12 on the website. **Test** checks both server folders.
  Click **Save** after changing anything.
- **Receive** tab: the Offset, Clock, Strength and Quality boxes are always there, each a fixed
  size, and empty while there's no HamDRM signal ("No HamDRM signal" is gone). Quality shows the
  dB needed in brackets, for example "14 dB (11)".

## Overlay templates (new in v0.4.2 to v0.4.4)

- **Send** tab, **Template…** (under Open picture): pick a template from the thumbnails (each is
  shown on your picture), or None. It's drawn on the picture as it goes out, in Digital and Analog
  alike, at the size that's sent, so the text stays sharp on a small analog frame and a large
  digital picture. The "As sent" box shows the result.
- Templates can hold codes filled in when sending: **%me** (your callsign), **%to** and **%name**
  (the station you're sending to), **%rst**, **%date**, **%time** and **%utc**. The To, Name and RST
  boxes appear beside the Template button when the template uses them.
- RFpix comes with five: Callsign bar, CQ SSTV net, Reply, Framed and Date stamp.
- **New template…**, **Edit…** (or **Copy and edit…** for RFpix's own) open the editor: click an item
  on the picture to choose it, drag it to move it, drag its corner square to resize it. Add text,
  boxes (plain, see-through or fading between two colors, with rounded corners), logos (a PNG with a
  see-through background works best) and a border round the whole picture. **Preview** switches
  between an analog (320 × 256) and a digital (1280 × 960) picture, to check it works at both sizes.
- Your templates are files in Documents\RFpix\Templates (logos included): **Open templates folder**
  in the picker, to back them up or share them with the net.

## Analog SSTV (new in v0.4.0)

- **Send** tab: **Send as** at the top: **Digital (HamDRM)** as before, or **Analog SSTV**. In analog,
  pick the mode on the right (Martin 1 and 2, Scottie 1, 2 and DX, Robot 36 and 72, PD 50 to PD 290;
  each shows its size and time) and how the picture fits the mode's frame: **Fill the frame** (the
  edges that don't fit are cut off) or **Whole picture** (black bars). The repeater time-out and
  lead-in count as for HamDRM. Analog pictures go out without waterfall text, so ID, WF TXT and
  WF PIC are hidden in analog; they come back, with their settings, in Digital.
- **Receive** tab: nothing to set. RFpix listens for analog SSTV and HamDRM at the same time; an
  analog picture appears line by line, then is saved (as PNG), shown in the Gallery and copied for
  the website. A picture is recognized by its start code (VIS), so tune in before it begins.
- Please try sending to and receiving from MMSSTV and QSSTV stations in the modes the net uses, and
  tell us how the pictures look (slanted, wrong colors, cut short).

## Website copies and FTP upload (new in v0.4.0)

**Settings > FTP server**:
- **Save a JPEG copy of each picture received** puts a copy in a folder (C:\FTPIMAGE to start with),
  with the date and time in the lower left corner, as MMSSTV does. Tick **Copy the pictures I send
  too** for your own. The pictures in the Received folder stay as they came.
- **Upload new pictures from that folder to my website** works like the SSTV Auto Uploader: the
  newest picture becomes image1.jpg and the others move up, so the site shows the latest 12; each
  file then moves into the folder's Archives subfolder. Fill in the server (FTP, FTPS or SFTP),
  user name and password, click **Test the connection**, then **Save**. Don't run the SSTV Auto
  Uploader on the same folder at the same time (or leave RFpix's upload off and keep using it).
- The upload log at the bottom shows each upload, and any problem (RFpix tries again every 30 seconds).

## Waterfall text and pictures, pop-out Receive (new in v0.3.7)

- **Send** tab, next to **ID**: **WF TXT** opens a small window to type up to 40 characters to write
  on everyone's waterfall, with a preview and how long it takes. **WF PIC** draws a small picture on
  the waterfall in shades of gray: choose a picture (a logo or simple drawing works best); it's
  fitted into a square 108 pixels across (250 to 2780 Hz, up to about 14 seconds). Tick **Invert**
  if a dark logo looks better reversed, and check the preview.
- **TX/RX**: **Pop out Receive** (right of the tabs) moves the Receive tab into its own window, so
  you can watch it while you use the Send tab. Listening carries on. Close that window (or click
  **Bring Receive back**) to put it back. RFpix remembers where it was, and whether it was out.
- **Receive** tab: the signal's offset, clock, strength and quality are in boxes; **Quality** is green
  when it's good enough for the settings being sent, red when it isn't.

## Missing pieces (BSR) (new in v0.3.6)

When a picture arrives with pieces missing, a **Missing pieces** box appears on the **Receive** tab,
under the picture. Pick the picture (the latest is first) and click **Ask for them (BSR)**: RFpix
sends a short request (about 15 seconds) in the settings the picture came with. The sender's RFpix,
EasyPal or QSSTV can then send just those pieces, and the picture completes and is saved. Keep
listening after asking.

When someone asks you for pieces of one of your last 6 pictures, a yellow bar appears at the top of
**TX/RX** (on either tab) saying who asked and how long the answer takes. Nothing is sent until you
click **Send the pieces**; **Not now** closes it. A request for someone else's picture shows a short
gray note. RFpix must be listening (Receive tab started) to hear requests. Please tell us how it
goes with EasyPal and QSSTV stations: asking them, and answering them.

## Gallery (new in v0.3.6)

The **Gallery** page shows every picture received and sent, newest first, grouped by day. Click one
for its details (who sent it, when, the settings it came with, the signal); double-click to open it
full size. **Send this picture** opens it on the Send tab; **Delete** moves it to the Recycle Bin
(click twice). Sent pictures are now saved, as they went out, in Documents\RFpix\Sent. Pictures
received before v0.3.6 show too, without the details.

## Repeater time-out and lead-in (new in v0.3.5)

On the **Send** tab, beside the other settings: **Repeater time-out** is the longest your repeater
stays on the air for one transmission (often 3:00; None for simplex or HF). RFpix keeps the whole
transmission (lead-in, waterfall text and picture) inside it: the transmit time can't be set longer,
the picture is fitted shorter if need be, and anything that would run over isn't sent.
**Lead-in** is the quiet after keying before the picture starts, while the repeater opens: raise it
if the start of your pictures gets lost. Both are saved with a profile; "Net repeater (70 cm)" has
a 3:00 time-out and 0.3 s lead-in.

The **Receive** tab now shows each received transmission's settings (mode, bandwidth, QAM, interleave,
protection, Reed-Solomon, callsign) in boxes, like the Send tab's.

## Sound-card calibration (new in v0.3.5)

**Settings > Misc**, **Sound-card calibration**: click **Measure (2 minutes)** with the radio on and
receiving. RFpix listens to the radio's sound input and plays silence to its output (the radio isn't
keyed), counting both against the computer's clock, and then corrects for any difference when
receiving and sending. Make sure Windows' clock is set right first (Settings > Time & language >
Date & time > Sync now). Please send the numbers it shows: they tell us how far off typical sound
cards are.

## IC-9700 data mode (new in v0.3.5)

**Settings > Radio**, with the IC-9700 picked: tick **Switch the IC-9700 to data mode while
transmitting**. RFpix turns the radio's DATA setting on just before keying (FM → FM-D, USB → USB-D)
and off afterwards, keeping the mode and filter; the status line shows it while sending, and
**Test PTT** reports it. The box takes effect at once, connected or not.

## Waterfall text, CW and ID (new in v0.3.4)

- **Settings > Misc**, **Waterfall text**: type a short message to write on everyone's waterfall
  before and/or after each of your pictures (for example "CQ SSTV NET" and "73 de KD9DD").
  Leave a box empty for none.
- **Send** tab, under the format box: **CW** sends your callsign in Morse code (750 Hz,
  15 words per minute); **ID** writes your callsign on the waterfall. Both use your callsign
  from Settings > Misc, and the level slider.

QSSTV and EasyPal users can receive the tests too (they're ordinary HamDRM pictures);
just email RFpix.KD9DD@gmail.com which ones arrived.

73, Dan KD9DD
