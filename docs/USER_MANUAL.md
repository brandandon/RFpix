# RFpix User Manual

Version 0.9.5 beta · Dec 25, 2026 · KD9DD

This manual covers RFpix version 0.9.5 beta for Windows 10 and 11, the Mac (macOS 14 or newer) and Linux (64-bit PCs and Raspberry Pi). If you're new to RFpix, start with the [Quick start](#quick-start) below, then follow the setup checklist in section 3; it takes about 20 minutes and ends with your first picture received and sent.

The manual follows what you do, with a part for each of RFpix's four modes (Analog SSTV, DRM, RF-FM+ and RF-Hybrid) inside receiving and sending:

- **Part 1, Setting up:** what RFpix is, installing it, the setup checklist, and every setting, tab by tab.
- **Part 2, Receiving:** the Receive tab, then each mode.
- **Part 3, Sending:** the Send tab, then each mode, and overlay templates.
- **Part 4, Gallery, website and logging:** your pictures, putting them on a website, and logging contacts.
- **Part 5, Testing and help:** the test transmissions, troubleshooting, and a glossary.

Words in **bold** are what you see on the screen: a page, tab, button or box.

### Quick start

Five steps to your first picture. The [setup checklist](#3-first-time-setup-checklist) has each step in full.

1. **Enter your callsign.** Open **Settings**, then **Operator**, and type it in **Your callsign**.
2. **Connect the radio.** On **Settings > Radio**, pick your radio and its COM port, then click **Connect**: the radio's frequency appears. No control cable? Pick **No radio control (VOX only)** and turn VOX on in the radio. A Yaesu FT-991A also has menus to set, or it sends nothing: see the [setup checklist](#3-first-time-setup-checklist).
3. **Pick the sound devices.** At the bottom of the same tab, choose the radio's sound input and output (usually *USB Audio CODEC*).
4. **Receive.** Open **TX/RX**, then **Receive**. Pick the mode (**Analog SSTV**, **DRM**, **RF-FM+** or **RF-Hybrid**), click **Start listening**, and move the **Receive level** slider until the level bar is neither yellow (too quiet) nor orange (too loud). Pictures are saved by themselves.
5. **Send.** On the **Send** tab, click **Open picture…**, pick the mode under **Send as**, and click **Send**. While it sends, set **Transmit level** so the radio's ALC barely moves. With RF-FM+, use the [Level check](#the-level-check-finding-the-best-transmit-level) instead.

**Stuck?** See [Troubleshooting](#20-troubleshooting). To ask someone for help, open **Help**, then **Logs and updates**, and click **Save log for help**.

## Part 1: Setting up

### 1. What RFpix is

RFpix sends and receives pictures by radio in four modes, picked with one choice shown on both the **Send** and **Receive** tabs (in this order):

- **Analog SSTV**, the same as MMSSTV and QSSTV's analog modes;
- **DRM**, digital SSTV (HamDRM), the same as EasyPal and QSSTV's digital mode;
- **RF-FM+**, RFpix's own digital signal for FM radios (simplex or a repeater), about twice as fast as DRM (called RFpix FM before 0.8.0);
- **RF-Hybrid**, RFpix's own picture mode for HF, half digital and half analog: a weak or fading signal gives a grainier picture rather than none (new to RFpix in 0.8.0).

RFpix listens for the mode picked, and only that one, so noise can't pass for another kind of picture.

|  | Analog SSTV | DRM (HamDRM) | RF-FM+ | RF-Hybrid |
| --- | --- | --- | --- | --- |
| For | HF (SSB) and FM | HF (SSB) and FM | FM radios only: simplex or a repeater | HF (SSB) |
| Talks to | MMSSTV, QSSTV, most SSTV programs and apps | EasyPal, QSSTV (DRM), other RFpix stations | Other RFpix stations (0.7.1 or newer) only | Other RFpix stations (0.8.0 or newer) only |
| Sounds like | One warbling tone | A steady hiss about 2.5 kHz wide | A steady hiss about 2.7 kHz wide | A steady hiss about 2.4 kHz wide |
| The picture | A fixed size for each mode; painted line by line | Any size; arrives as an exact copy of the file sent | Any size; arrives as an exact copy of the file sent | A fixed size for each speed; a grainy whole picture first, sharpening as it arrives |
| When the signal is weak | Noise shows as speckles and streaks | Pieces go missing; RFpix can ask for just those pieces again | Its repair data makes up lost pieces; RFpix can ask for more | The picture comes out grainier, but whole |
| Time on the air | Set by the mode: 9 seconds to almost 5 minutes | You choose (RFpix fits the picture to it) | You choose; about twice as fast as DRM for the same signal | Set by the speed: DD20, DD60 or DD90 (20, 60 or 90 seconds), or DD20W and DD60W for weak signals (40 seconds and 2 minutes) |

RFpix has five pages, chosen from the list on the left:

- **TX/RX:** the **Receive** tab (the waterfall, the signal, and the last picture received) and the **Send** tab (your picture, how it will go out, and the **Send** button).
- **Gallery:** every picture you've received and sent.
- **Settings:** your radio, sound devices, callsign, and website upload.
- **Beta Testing:** fixed test transmissions, for checking how well pictures get through.
- **Help:** this manual, and on its **Logs and updates** tab, RFpix's version and a check for new versions, the log to send when you need help, and where your files are.

A few things RFpix does for you:

- **Fits your picture to the time you choose.** Pick 1 minute, say, and RFpix works out the size and quality that just fit, and keeps you inside your repeater's time-out.
- **Repairs pictures.** When a digital picture arrives with pieces missing, one click asks the sender for just those pieces.
- **Saves everything.** Every picture received is saved on its own, and can be put on your website automatically.
- **Adds your callsign.** Templates draw your callsign, a CQ card or a reply on the picture as it goes out.

![The Receive tab while a DRM picture arrives](images/receive-tab.png)

*The Receive tab while a DRM picture arrives: the waterfall on the left, the signal and settings boxes at the top, and the picture on the right.*

### 2. Installing

RFpix is free to download from its [releases page on GitHub](https://github.com/brandandon/RFpix/releases/latest). It needs a 64-bit Windows 10 or 11 computer, a Mac with macOS 14 (Sonoma) or newer (see [On a Mac](#on-a-mac) below), or a 64-bit Linux PC or Raspberry Pi (see [On Linux](#on-linux)). For Windows, each release offers two files under **Assets**:

| File | What it is | Choose it if |
| --- | --- | --- |
| **RFpix-Setup-0.9.5-beta-windows.exe** | An installer | You want RFpix in the Start menu and easy to update (recommended) |
| **RFpix-0.9.5-beta-windows-portable.exe** | The program in one file, nothing to install | You want to run it from a folder or a USB stick |

Every download's name says which system it's for (*windows*, *mac* or *linux*) and its version. (Before 0.6.2 the Windows files were *RFpix-Setup-….exe* and *RFpix.exe*.)

#### Installing with the installer

1. Download **RFpix-Setup-0.9.5-beta-windows.exe** and open it.
2. If Windows says *"Windows protected your PC"*, click **More info**, then **Run anyway**. Windows says this about programs that aren't signed; it doesn't mean anything is wrong.
3. Accept the license, and choose where to put RFpix. The suggested folder needs no administrator password.
4. Tick **Put a shortcut on the desktop** if you want one.
5. Click **Install**, then **Finish**. RFpix starts.

![Windows' "Windows protected your PC" message, with the More info link](images/smartscreen.png)

*Click **More info**: a **Run anyway** button appears beside **Don't run**.*

#### Running RFpix without installing

Put **RFpix-0.9.5-beta-windows-portable.exe** in any folder and double-click it (you can rename it, to *RFpix.exe* say). The first time each new version runs, it takes a few seconds longer while it unpacks its parts into a hidden folder. The *"Windows protected your PC"* message may appear here too; click **More info**, then **Run anyway**.

#### Updating

When a newer version is out, a notice appears at the bottom left of RFpix's window when it starts, with a **Download** button. Open the downloaded installer: it closes RFpix if it's running and replaces the old version. Your settings and pictures stay as they are. (To stop RFpix checking, untick **Check for new versions of RFpix when it starts** in **Settings > Misc**. To check at any time, click **Check for new versions now** on the **Help** page.)

If you run RFpix without installing, download the newer *…-windows-portable.exe* from the releases page instead, or switch to the installer.

#### On a Mac

The Mac version is new in 0.5.2 beta, and hasn't yet been tried with a radio. Each release offers an installer for each kind of Mac. To see which kind you have, open the Apple menu and choose **About This Mac**: *Chip: Apple M1* (or M2, M3 and so on) is Apple Silicon; *Processor: Intel* is Intel.

| File | For |
| --- | --- |
| **RFpix-0.9.5-beta-mac-apple-silicon.pkg** | Apple Silicon Macs (M1 and newer) |
| **RFpix-0.9.5-beta-mac-intel.pkg** | Intel Macs |

1. Download the installer for your Mac and open it.
2. macOS says the installer was *"Not Opened"*, because RFpix isn't signed by Apple. Click **Done**. This doesn't mean anything is wrong.
3. Open **System Settings > Privacy & Security** and scroll down. Next to the message about the RFpix installer, click **Open Anyway**, then type your Mac password. The installer opens.
4. Click **Continue**, then **Install**. RFpix goes in your **Applications** folder; open it from there or from Launchpad.
5. The first time you click **Start listening**, macOS asks whether RFpix may use the microphone (the radio's sound input counts as one). Click **Allow**, and RFpix starts listening by itself. If you clicked **Don't Allow**, RFpix says so: turn RFpix on in **System Settings > Privacy & Security > Microphone**, then click **Start listening**. macOS may ask again after an update, because RFpix isn't signed by Apple.

**Updating on a Mac:** when a newer version is out, a notice appears at the bottom left of RFpix's window when it starts, with a **Download** button. Quit RFpix, open the downloaded installer (steps 2 and 3 again), and install. It replaces the old RFpix; your settings and pictures stay. To stop RFpix checking, untick **Check for new versions of RFpix when it starts** in **Settings > Misc**.

**Uninstalling on a Mac:** drag **RFpix** from Applications to the Trash. Your pictures in **Documents/RFpix** stay, as do your settings (in **~/Library/Application Support/RFpix**, a hidden folder you can delete too: in Finder, choose **Go > Go to Folder** and type that).

A few things differ on the Mac:

- The radio's port is named like **/dev/cu.usbserial-…** or **/dev/cu.SLAB_USBtoUART**, not COM.
- Sound devices can be renamed in **Audio MIDI Setup** (Applications > Utilities).
- Website copies go to **Documents/RFpix/Website copies** unless you choose another folder.
- Deleting a picture in the Gallery moves it to the Trash, and **Show in folder** opens it in Finder.
- Ham Radio Deluxe runs only on Windows, so on the Mac connect the radio with Hamlib (CAT) or use VOX.

#### On Linux

The Linux version is new in 0.6.0 beta, and hasn't yet been tried with a radio. It runs on 64-bit PCs and on the Raspberry Pi 4 and 5 with the 64-bit Raspberry Pi OS. Ubuntu 22.04, Debian 12, Linux Mint 21 or anything newer works. Each release offers two kinds of download for each:

| File | What it is | For |
| --- | --- | --- |
| **rfpix_0.9.5-beta_linux_amd64.deb** | An installer package | PCs with Ubuntu, Mint or Debian (recommended there) |
| **rfpix_0.9.5-beta_linux_arm64.deb** | An installer package | Raspberry Pi OS (64-bit) |
| **RFpix-0.9.5-beta-linux-x64.AppImage** | The program in one file, nothing to install | Any other Linux on a PC (Fedora, openSUSE...) |
| **RFpix-0.9.5-beta-linux-arm64.AppImage** | The program in one file | Any other 64-bit Linux on a Raspberry Pi |

**With the .deb:** download it and open it (double-click it, or right-click it and choose to open it with the software installer), then click **Install**. Or, in a terminal, in the folder where it was downloaded: `sudo apt install ./rfpix_*_linux_amd64.deb` (`arm64` on a Raspberry Pi). RFpix then appears in the menu (under Internet, or Ham Radio), and `rfpix` starts it from a terminal.

**With the AppImage:** download it, then make it runnable: right-click it, choose **Properties > Permissions** and tick **Allow executing file as program** (or, in a terminal: `chmod +x RFpix-*.AppImage`). Then double-click it. Keep it wherever you like.

**Letting RFpix use the radio's port:** on Linux, only members of the **dialout** group may use serial ports. If **Connect** says it can't open the port, run this once in a terminal, then log out and back in (or restart):

`sudo usermod -aG dialout $USER`

**Updating on Linux:** when a newer version is out, a notice appears at the bottom left of RFpix's window when it starts, with a **Download** button that fetches the same kind you have. A newer .deb installs over the old one. A newer AppImage is used instead of the old one (make it runnable, as above, then delete the old one). Your settings and pictures stay either way. To stop RFpix checking, untick **Check for new versions of RFpix when it starts** in **Settings > Misc**.

**Uninstalling on Linux:** for the .deb, remove **RFpix** in the software manager, or run `sudo apt remove rfpix`. For the AppImage, delete the file. Your pictures in **Documents/RFpix** stay, as do your settings (in the hidden folder **~/.config/RFpix**).

A few things differ on Linux:

- The radio's port is named like **/dev/ttyUSB0**; RFpix shows the adapter's name beside it (the FT-991A's two ports show as *Enhanced* and *Standard*, as on Windows).
- Sound goes through the system's sound server (PipeWire or PulseAudio), which nearly every Linux desktop has. Radios usually show as **USB Audio CODEC** or **PCM2901 Audio Codec**.
- Website copies go to **Documents/RFpix/Website copies** unless you choose another folder.
- Deleting a picture in the Gallery moves it to the Trash, and **Show in folder** opens it in the file manager.
- Ham Radio Deluxe runs only on Windows, so on Linux connect the radio with Hamlib (CAT), rigctld or flrig, or use VOX.

#### Uninstalling

In Windows, open **Settings > Apps**, find **RFpix**, and choose **Uninstall**. RFpix asks whether to remove your settings too (radio, sound devices, callsign). Your pictures, recordings and test results in **Documents\RFpix** are always kept.

#### Where RFpix keeps things

| What | Where |
| --- | --- |
| Pictures received | Documents\RFpix\Received (in its Digital, Analog and RF-Hybrid folders) |
| Pictures sent | Documents\RFpix\Sent |
| Recordings | Documents\RFpix\Recordings |
| Templates | Documents\RFpix\Templates |
| Test results | Documents\RFpix\Test results.csv |
| Settings | %AppData%\RFpix\settings.json |
| Log (for help with problems) | %AppData%\RFpix\Logs |

On a Mac the same folders are in **Documents/RFpix**, and the settings are in **~/Library/Application Support/RFpix/settings.json** (in Finder: **Go > Go to Folder**), with the log in the **Logs** folder beside it. On Linux they're in **Documents/RFpix** too, and the settings in **~/.config/RFpix/settings.json**, with the log in **~/.config/RFpix/Logs**.

The Received and Sent folders can be moved somewhere else (a bigger drive, say) with **Change folder…** on the Gallery page (section 16).

### 3. First-time setup checklist

Work through these steps in order the first time you run RFpix. Everything is saved as you go, so you only do this once. You'll need the radio switched on and connected to the computer by its USB cable.

- [ ] **1. Enter your callsign and grid square.** Open **Settings**, then the **Operator** tab. Type your callsign in **Your callsign** (up to 9 characters; it goes out with every picture). Type your grid square in **Your grid square (QTH)**, 4 or 6 characters such as AA00 or AA00aa.
- [ ] **2. Pick your radio.** On the **Radio** tab, choose your radio from the **Radio** list. RFpix fills in the usual settings for it; the note under the list says what to check.
  - **Yaesu FT-991A:** choose the *Enhanced COM Port*. The baud rate must match the radio's menu 031 CAT RATE. When it's keyed by CAT, the FT-991A takes its transmit sound from wherever the menus for the mode it's in say. For RFpix's sound to go out, set the pair for your mode to **REAR** and **USB**:

    | Mode | Source: set to REAR | Port: set to USB |
    | --- | --- | --- |
    | DATA-FM, DATA-USB, DATA-LSB | 070 DATA IN SELECT | 072 DATA PORT SELECT |
    | FM | 074 FM MIC SELECT | 077 FM PORT SELECT |
    | USB, LSB | 106 SSB MIC SELECT | 109 SSB PORT SELECT |

    The port menu starts out on DATA (the rear 6-pin jack), which keys the radio with no sound from RFpix. If pictures still go out weak, distorted or silent, use the radio's **Data VOX** instead (step 3).
  - **Icom IC-9700:** choose the first of its two COM ports. Leave the CI-V address at A2 unless you've changed it in the radio.
  - **Another radio:** choose **Other radio**, then type part of its model (such as 7300) and pick it from the list.
  - **Another program already controls the radio:** choose **Shared through rigctld** or **Shared through flrig**.
  - **No cable for control:** choose **No radio control (VOX only)**, and turn VOX on in the radio.
- [ ] **3. Choose how the transmitter is keyed.** Under **Transmit keying (PTT)**, pick **CAT command**, **RTS line**, **DTR line** or **VOX**. CAT suits most radios; the IC-9700 works well with RTS. With an IC-9700 or an FT-991A, you can also tick **Switch the … to data mode while transmitting** (on to start with for the FT-991A: FM goes to DATA-FM, USB to DATA-USB, LSB to DATA-LSB, and back after; tested to work in DATA-FM). On SSB, the FT-991A can send narrow or off frequency in DATA-USB; if the other station's pictures show that, untick it and send in plain USB (see Troubleshooting).
  - **Yaesu FT-991A with Data VOX** (works best on the FT-991A, as it does with MMSSTV): in the radio, choose **USB** mode, set menu **142 VOX SELECT** to **DATA**, and turn **VOX** on in the **F** menu. In RFpix, stay connected to the radio (so it still shows and sets the frequency) and pick **VOX** under **Transmit keying (PTT)**. The radio then keys itself from RFpix's sound through the USB cable.
- [ ] **4. Connect and test the keying.** Click **Connect**: the radio's frequency appears. Then click **Test PTT (2 seconds)**. The radio transmits for 2 seconds with no audio, so use a dummy load, or low power on a clear frequency.
- [ ] **5. Pick the sound devices.** At the bottom of the **Radio** tab, under **Sound devices**, choose the radio's sound input and output. Radios usually show as *USB Audio CODEC*. Don't pick the computer's own speakers or microphone. Tip: rename the radio's devices in Windows' Sound settings (to *FT-991A*, say) to tell them apart.
- [ ] **6. Calibrate the sound card.** On the **Radio** tab, under the sound devices, first check Windows' clock is right (Windows **Settings > Time & language > Date & time > Sync now**). Then click **Measure (2 minutes)** under **Sound-card calibration**. The radio stays receiving; RFpix doesn't key it. This corrects for a sound card that runs a little fast or slow, which would otherwise slant analog pictures and upset digital ones.
- [ ] **7. Receive something.** Open **TX/RX**, then the **Receive** tab, and click **Start listening**. The level bar should move with the band noise. While a picture is coming in, adjust the **Receive level** slider for the best image reception: yellow means too quiet for pictures to decode, and orange means too loud. See [Setting the receive level](#setting-the-receive-level). Tune to a frequency where pictures are being sent and wait: pictures appear on the right and are saved automatically.
- [ ] **8. Send your first picture.** Open the **Send** tab and click **Open picture…** (or drag a picture onto the tab). Pick the mode under **Send as**: **Analog SSTV**, **DRM**, **RF-FM+** or **RF-Hybrid**. Then set the analog mode, the **Transmit time** (DRM and RF-FM+) or the speed (RF-Hybrid), and click **Send**.
- [ ] **9. Set the transmit level.** While sending, watch the radio's ALC meter and move the **Transmit level** slider until the ALC barely moves. The slider works during a transmission, and RFpix remembers where you leave it.

![Settings, Radio tab, set up for a Yaesu FT-991A, with the sound devices at the bottom](images/settings-radio.png)

*Settings, Radio tab, set up for a Yaesu FT-991A: the Enhanced COM Port at 38400 baud, CAT keying, and the radio's USB sound devices at the bottom.*

![Settings, Radio tab, with No radio control (VOX only) chosen, the sound devices picked, and sound-card calibration below them](images/settings-radio-vox.png)

*With **No radio control (VOX only)**, only VOX can be picked and Connect isn't needed: the radio keys itself when RFpix's sound starts. The sound devices still have to be chosen.*

When all nine boxes are ticked, RFpix is ready. Section 4 describes every setting; Parts 2 and 3 explain receiving and sending in each mode.

### 4. Settings, tab by tab

The **Settings** page has five tabs: **Radio**, **Operator**, **Misc**, **Logging** and **FTP server**. Everything on the Radio, Operator, Misc and Logging tabs is saved as you change it; the FTP server tab has its own **Save** button. (Since 0.8.1: Operator was split from Misc, sound-card calibration moved to the Radio tab, and the log to the **Help** page. Your settings stay as they were.) A tab too tall for the window scrolls, at its normal size.

#### Radio tab

| Box | What it's for |
| --- | --- |
| **Radio** | Your radio, or how RFpix reaches it: Yaesu FT-991A, Icom IC-9700, Other radio, Other radio over the network, PTT port only, Shared through rigctld, Shared through flrig, Shared through Ham Radio Deluxe, or No radio control (VOX only). Picking one fills in the settings that usually suit it; the note underneath says what to check. |
| **Radio model** | Only for **Other radio** and **Other radio over the network**: type part of the make or model (such as 991 or 7300) and pick it from the list. Hamlib's model number can be typed instead. |
| **Control port** | The radio's COM port (its USB cable's CAT port). **Refresh** looks for ports again after plugging the radio in. |
| **Baud rate** | The speed of the control port. It must match the radio's own menu setting. |
| **CI-V address (hex)** | Icom radios only: the radio's address, A2 for an IC-9700 unless changed in its menu. |
| **Handshake** | Only for **Other radio**: how the COM port paces the commands. **Default** (Hamlib's setting for that radio; if the radio doesn't answer, RFpix tries once more with none), **None**, or **Hardware (RTS/CTS)**. Virtual ports, such as SmartSDR CAT's for a FlexRadio, need **None**. |
| **Data bits**, **Stop bits** | Only for **Other radio** (new in 0.9.0): the COM port's framing. **Default** (Hamlib's setting for that radio) is right for nearly every radio; change them only if the radio, or a box between it and the computer, is set to something else (7 or 8 data bits, 1 or 2 stop bits). As WSJT-X offers. |
| **Address** | Only for a radio reached over the network: where to reach it. Usually localhost:4532 for rigctld on this computer (a remote-control program on another computer has its own address and port, for example 192.168.1.50:4533), localhost:12345 for flrig, localhost:7809 for Ham Radio Deluxe; for **Other radio over the network**, the radio's own address (a FlexRadio: localhost:5002 for SmartSDR CAT's TCP port, or the radio's IP address for SmartSDR Slice A). |
| **Transmit keying (PTT)** | How RFpix keys the transmitter: **CAT command** (a command over the cable), **RTS line** or **DTR line** (a line on the COM port), or **VOX** (the radio keys itself when it hears RFpix's sound; RFpix sends no key command). RTS and DTR need a COM port; with no radio control only VOX is possible. |
| **Switch to data mode while transmitting** | IC-9700, FT-991A, or a radio shared through Ham Radio Deluxe: RFpix switches the radio to its data mode just before keying (FM to DATA-FM or FM-D, USB to DATA-USB or USB-D; on the FT-991A, LSB to DATA-LSB too) and back after. A radio already in data mode, or in a mode without one (AM, CW), is left alone. This box counts at once, connected or not. |
| **In FM data mode, add the treble boost (pre-emphasis) to RFpix's digital pictures** | On to start with. In data mode, radios send RFpix's sound without FM's usual treble boost, but receiving radios in plain FM still cut the treble, so the top of the picture arrived about 12 dB weak. With this on, RFpix adds the boost itself when a digital picture goes out in data mode: the radio is in DATA-FM (FM-D), or RFpix switches it there as it keys (**Switch to data mode while transmitting**). Since 0.7.5 beta it doesn't in plain FM, where the radio adds the boost itself (adding RFpix's too boosted the treble twice). It never applies on SSB, or when RFpix isn't connected to the radio (VOX only). Untick it if the stations you send to receive in data mode. |
| **Connect / Disconnect** | Opens the connection to the radio. Once connected, the radio's frequency and mode are shown and updated every second. RFpix asks the radio every second whichever page is open, and while sending too (since 0.9.5), so a remote station's link never goes quiet. The radio settings above can't be changed while connected. |
| **Test PTT (2 seconds)** | Keys the transmitter for 2 seconds with no audio, then always releases it. Use a dummy load, or low power on a clear frequency. |
| **Sound devices** | **Receive** is the radio's sound input (what RFpix listens to); **Send** is the radio's sound output (what RFpix plays into). **Refresh** looks for devices again. A change takes effect at once, even while listening. Tick **Show this PC's sound** under it to add the **This PC's sound** choices to the **Receive** list (new in 0.9.2; unticked to start with, so the list holds only sound inputs): see [Listening to this PC's sound](#listening-to-this-pcs-sound). The **Send** list also has **Network: send to a remote radio (WebSocket)** (new in 0.9.4): see [Sending to a radio on another computer](#sending-to-a-radio-on-another-computer). |
| **Sound-card calibration** | Shows how fast or slow each sound device's clock runs, and when it was measured. **Measure (2 minutes)** measures both against the computer's clock while the radio stays receiving (RFpix doesn't key it); set Windows' clock right first. **Set back to none** forgets the measurements. A measurement belongs to one device: pick a different device and it needs measuring again. |

**A FlexRadio** (FLEX-6000 or FLEX-8000, through SmartSDR) has no USB sound card or COM port of its own: FlexRadio's **SmartSDR CAT** makes COM ports for control and keying, and **DAX** makes the sound devices. Pick **DAX RX 1** (or the DAX channel your slice uses) for **Receive** and **DAX TX** for **Send**, and in SmartSDR turn on **DAX** for transmitting (the transmit panel). Then, for keying, any one of these:

1. **PTT port only** (the way MMSSTV keys it): in SmartSDR CAT, add a port of type **PTT** with its pin set to **RTS** (or DTR); in RFpix pick **PTT port only**, that COM port, and **RTS line** (or DTR). RFpix only keys the radio; it can't read the frequency.
2. **A CAT port**: SmartSDR CAT's port of type **CAT** (often COM4). In RFpix pick **Other radio**, model **Kenwood TS-2000**, that COM port, **Handshake: None**, and keying **CAT command**.
3. **Over the network**: in SmartSDR CAT, add a **TCP** port (usually 5002). In RFpix pick **Other radio over the network**, model **FlexRadio 6xxx**, address **localhost:5002**, and keying **CAT command**.
4. **VOX**: **No radio control (VOX only)**, with VOX on in SmartSDR.

Don't pick the same port in two programs at once: add a port in SmartSDR CAT for each program.

Tested by a beta tester on a **FLEX-8400M** with SmartSDR CAT (RFpix 0.8.3 beta, December 2026): ways 1, 2 and 3 all worked, with DAX for the sound. VOX hasn't been reported yet.

#### Operator tab

![Settings, Operator tab: callsign, grid square, waterfall text and the repeater box](images/settings-operator.png)

| Box | What it's for |
| --- | --- |
| **Your callsign** | Sent with every transmission (your pictures, the FSK ID and the tests); receivers show it. Up to 9 characters, kept in capitals. RFpix won't send without it. |
| **Your grid square (QTH)** | Your Maidenhead locator, 4 or 6 characters (such as AA00 or AA00aa). Templates show it with %qth. |
| **Waterfall text** | Text written on everyone's waterfall **Before the picture** and **After the picture**, for DRM and RF-FM+ pictures (not the tests). Leave a box empty for none. A short text is drawn big; a longer one wraps onto more lines, about 2 seconds each. |
| **Repeaters** | **Show the repeater time-out and lead-in for DRM and Analog SSTV**: ticked, the Send tab shows the **Repeater time-out** and **Lead-in** for DRM and analog too, for sending them through a repeater. Unticked (to start with on a new installation), DRM and analog pictures go out with no time-out and the usual 0.3 s lead-in. RF-FM+ always shows them; RF-Hybrid never. |

#### Misc tab

![Settings, Misc tab](images/settings-misc.png)

| Box | What it's for |
| --- | --- |
| **Analog pictures without their VIS code** | **Keep analog pictures found without their VIS code in the Gallery, when at least … was received**: whether analog pictures found partway through are saved to the Gallery, and how much must have arrived: 25%, 50% (to start with), 75% or 100%. Untick it to keep none. A picture not kept still shows on the Receive tab. Pictures that came with their VIS code are always kept. Separate from the upload setting on the FTP server tab. |
| **Automatic recordings** | For **Record each picture** on the Receive tab: **Keep them for** 1 to 7 days (7 to start with), **and use at most** so many MB (1000 to start with). Older ones are deleted, then the oldest until the rest fit. Recordings made with the Record button are never deleted. See [Recording each picture](#recording-each-picture). |
| **While sending** | **Decode while sending** (new in 0.9.6; ticked to start with): RFpix goes on decoding what comes in from the radio while it transmits, so you can check your own signal on another receiver, such as a web SDR. Untick it to ease the load on a slower computer. The waterfall, level meter and recording carry on either way, and a recording you play is always decoded. A picture already arriving when sending starts is still finished (an analog one as far as it got), and pieces already received are kept for a fix. Unticked, a Level check shows no result from your own station. |
| **Other picture types** | **Watch for other picture types** (new in 0.9.6; ticked to start with): RFpix listens quietly for the other kinds of picture and says when it hears one, with a **Switch** button (see **When another mode is heard** under Receiving). Untick it to ease the load on a slower computer: the mode picked under **Listening for** is received as before. |
| **Theme** | **Follow Windows**, **Light** or **Dark**. |
| **New versions** | **Check for new versions of RFpix when it starts**: when ticked, RFpix asks GitHub for newer versions as it starts, and shows a notice with a **Download** button if there is one. |

#### Logging tab

Section 18 explains logging contacts.

![Settings, Logging tab](images/settings-logging.png)

| Box | What it's for |
| --- | --- |
| **Send logged contacts to a logging program** | Sends each contact you log with **Log QSO** to a logging program on this computer (HRD Logbook, say), the way WSJT-X does. On to start with. |
| **Address**, **Port** | Where the logging program listens: 127.0.0.1 (this computer) and 2237 (the port WSJT-X uses; it works with HRD Logbook). |
| **Suggested report** | The form of the report RFpix suggests from how the contact's picture came through (section 18): **RSV and P** (595 P4, to start with), **RSV** (595) or **P** (P4). |
| **RFpix's log file** | How many contacts *Documents\RFpix\RFpix contacts.adi* holds. **Open folder** shows it; **Clear log file** empties it (click again to confirm). |

#### FTP server tab

Section 17 explains setting it up and how the upload works. In short:

| Box | What it's for |
| --- | --- |
| **Save a JPEG copy of each picture received** | Turns the website copies on. **Write on the copy** picks what's written in the lower left corner of each (see section 17); **Copy the pictures I send too** adds yours. |
| **Folder** | Where the copies go, in its Digital, Analog and RF-Hybrid folders. **Browse…** picks it. |
| **Upload new pictures from that folder to my website** | Turns uploading on. |
| **Upload analog pictures found without their VIS code, when at least … arrived** | Whether analog pictures found partway through (no VIS code) are uploaded, and how much of the picture must have arrived: 25%, 50% (to start with), 75% or 100%. |
| **Connection**, **Server address**, **Port** | FTP (plain), FTPS (FTP with encryption) or SFTP (over SSH); the server's name; usually port 21, or 22 for SFTP. |
| **User name**, **Password** | Your web host's login. The password is kept encrypted (on Windows, for your Windows account; on the Mac and Linux, with a key only your account can read). |
| **Upload all pictures to one folder** | New in 0.9.2. Ticked: every kind of picture goes to one folder on the server, with one numbering and one **Pictures shown**. Unticked (to start with): each kind has its own. |
| **Folder on the server for digital / analog / RF-Hybrid pictures** | Where each kind goes on the site; blank for the folder you log in to. |
| **Pictures shown Digital / Analog / RF-Hybrid** | How many of each the site keeps (image1 to imageN). |
| **File name (start, number, end)** | The names on the site: image, then the number, then .jpg. |
| **Archive subfolder** | Where uploaded files are moved to, inside the Digital, Analog and RF-Hybrid folders (Archives). |
| **Wait until a file stops changing (s)** | How long a new file must stay the same before it's uploaded (3 seconds). |
| **Save**, **Test the connection** | Save keeps the settings and starts (or stops) uploading. Test logs in and lists both server folders. |
| **Forget the remembered server** | FTPS and SFTP: RFpix remembers the server the first time it connects, and won't send your password to one that has changed (section 17). Click this only if your web host really did change it. |
| **Upload log** | What happened to each picture, and any problem. |

## Part 2: Receiving

### 5. The Receive tab

Open **TX/RX**, then the **Receive** tab, and click **Start listening**. RFpix listens for the mode picked under **Listening for** (the same choice as **Send as** on the Send tab), and saves every picture it receives without being asked.

![The Receive tab with DRM picked, while a DRM picture arrives, with the boxes filled in](images/receive-tab.png)

*A DRM picture arriving from N0CALL: Mode B, 2.5 kHz, 16-QAM, Long, High; quality 22 dB where 11 is needed, so the Quality box is green. On the waterfall, the signal's three pilot lines sit on the DRM marks.*

This section covers what's the same in every mode; sections 6 to 9 cover what's particular to each.

#### What's on the Receive tab

| Part | What it shows |
| --- | --- |
| **Start listening / Stop** | Starts and stops listening to the radio's sound input. |
| **Record** | Saves what the radio hears as a sound file, starting 30 seconds *before* you click it, so a picture that's already arriving is caught. Click **Stop recording** to finish. Recordings go to Documents\RFpix\Recordings. |
| **Record each picture** (under Record) | While listening, records each picture by itself: from 10 seconds before it was found to 5 seconds after it ends, only the kind RFpix is listening for. See [Recording each picture](#recording-each-picture). |
| **Play recording…** | Plays a saved recording into RFpix instead of the radio, for testing or for recordings other stations send you. |
| **Level** | How loud the radio's audio is, in dB. Yellow means too quiet for pictures to decode; orange means too loud. |
| **Receive level** | Sets the radio's recording level: adjust it for the best image reception. See [Setting the receive level](#setting-the-receive-level). |
| **Listening for** | The mode RFpix decodes: **Analog SSTV**, **DRM**, **RF-FM+** or **RF-Hybrid**. The same choice as **Send as** on the Send tab: change it on either and both follow (see What RFpix listens for, below). |
| **Signal boxes** | Offset, Clock, Strength and Quality of a DRM signal, or just the Quality of an RF-FM+ one (sections 7 and 8); for analog, the mode, the line and who it's from (section 6); for RF-Hybrid (section 9), its speed, how much has arrived, its Quality, the **Picture** it should give (*about P3*, say) and who it's From. |
| **Settings boxes** | How a DRM or RF-FM+ picture was sent: Mode, Bandwidth, QAM, Interleave, Protection, Reed-Solomon, and who it's From. |
| **Waterfall** (left) | The sound the radio hears, as a picture that scrolls down. Each signal shows as a colored trace. |
| **Picture** (right) | The last picture received, with its name, who sent it, and where it was saved. **Double-click it** to show pictures in a window of their own (below). |
| **Weak signals** | With **Analog SSTV** picked (it's hidden for the other modes). How analog pictures are drawn where the signal is weak: **Shorter guessing** (to start with), **Own share** or **No smoothing**. New pictures follow it, and changing it also redraws the analog picture shown. See [When an analog picture fades out](#when-an-analog-picture-fades-out). |
| **‹ Earlier**, **Later ›** | With **Analog SSTV** picked. Step through the last 5 analog pictures received, to draw one again another way. An earlier picture stays on the screen while new ones arrive (they're still received and saved); **Later ›** past the newest goes back to them. |
| **Analog auto slant** | With **Analog SSTV** picked (it's hidden for the other modes). Ticked to start with: RFpix measures each analog picture's line length from its sync pulses, so pictures stay straight even when the sending station's sound card runs a little fast or slow. Untick it to use each mode's standard line length, as MMSSTV does with its own Auto slant off; a sound card that's off then slants the picture. Takes effect from the next picture. |
| **Open received folder** | Opens the folder where pictures are saved. |

The boxes show the details of the picture arriving. When it ends, they keep showing the last picture's details (its mode and settings, and who it was from) until the next picture starts. Only the digital signal readings (Offset, Clock, Strength and Quality) empty when the signal goes, since they measure the signal as it arrives. Stopping listening empties all the boxes.

#### What RFpix listens for

RFpix decodes one mode at a time: the one picked under **Listening for** on the Receive tab, which is the same choice as **Send as** on the Send tab (change it on either, and both follow; not while sending). With **DRM** picked it decodes HamDRM pictures; with **RF-FM+**, RF-FM+ pictures; with **Analog SSTV**, analog pictures; with **RF-Hybrid**, RF-Hybrid pictures. A picture of the old mode that was arriving when you change it is finished and saved as far as it got.

Listening for one mode at a time keeps noise from passing for another. On a busy or noisy frequency (an FM repeater between pictures, say) noise, or the first second of a digital transmission, could look like an analog picture's start code, and a "picture" of noise would take over the screen and the boxes. (Since 0.7.4 beta; before, RFpix decoded everything at once. Until 0.8.0, Digital decoded HamDRM and RFpix FM together.)

**When another mode is heard** (new in 0.9.1): RFpix also keeps a quiet ear out for the other three modes, and when it hears one, a short note appears under **Listening for**, such as **⚠ Analog Signal Detected**, with a **Switch** button. Nothing changes unless you click **Switch**: RFpix never changes the mode by itself. A mode counts as heard only when something certain comes through (an analog picture's start code and at least 16 lines after it, DRM's settings block, an RF-FM+ frame, or an RF-Hybrid speed told from its pilots), so noise doesn't set it off; it hears about as weak a signal as it would if you were listening for that mode. Switching then catches the next picture of that mode (an analog picture already under way is picked up part way down). The note goes when you switch, when the mode is changed another way, when you stop listening, or a minute after that mode was last heard. Since 0.9.6 you can turn this off with **Watch for other picture types** (**Settings > Misc**), which saves a slower computer the work. RFpix also pauses it by itself when the sound processing falls more than 5 seconds behind, and starts it again once it has caught up (no sooner than 30 seconds later).

#### Setting the receive level

How loud the radio's sound reaches RFpix matters: too quiet and pictures don't decode, even when you can see them on the waterfall. Set it once, with the **Receive level** slider under the Level bar, while a picture is coming in: adjust it for the best image reception.

- **The bar turns yellow** when the sound is too quiet, and pictures may not decode. Move the slider right.
- **The bar turns orange** when it's too loud, and the sound gets clipped. Move the slider left.
- In between, pick the setting where pictures come through best: on a digital picture, watch the **Quality** box.

The slider sets the radio's recording level on the computer itself (the same level as in Windows' Sound settings, or the Mac's input volume), so other programs that listen to the radio, such as WSJT-X and EasyPal, hear the change too. The number beside it is the level in percent.

If the slider is already at the right-hand end and the bar is still yellow, turn up the radio's own USB audio output level, in its menu. If the slider is grayed out, the radio's sound input has no level control on this computer: use the radio's menu instead.


#### Listening to this PC's sound

New in 0.9.2. RFpix can listen to sound the computer itself is playing, not only to the radio: a WebSDR or KiwiSDR in your web browser, an SDR program, or a recording playing in another program. No virtual audio cable is needed. In **Settings > Radio**, under **Sound devices**, tick **Show this PC's sound**, pick one of the **This PC's sound** choices in the **Receive** list, then **Start listening** on the Receive tab. Unticking it while one is picked goes back to the sound input you had before (or the first one listed).

- **This PC's sound: Speakers (…)**, one for each output: everything played there, as a sound card's "Stereo Mix" would. It hears alerts and other programs too, so keep those quiet while a picture comes in. Every Windows 10 and 11 PC has these.
- **This PC's sound: Google Chrome** (say), one for each program with sound open: only that program, so nothing else gets in. On Windows 11 (Windows 10 build 20348 or newer). Start the program playing first; click **Refresh** if it isn't listed.
- **On Linux**, the outputs are listed the same way (the system's "Monitor of" inputs). The Mac needs an add-on, such as BlackHole, to do this.

The **Receive level** slider has no effect on these: set the level with the program's own volume, watching the **Level** bar. Handy for checking your own signal on a remote receiver: point a KiwiSDR at your frequency and let RFpix decode what it hears.

#### Sending to a radio on another computer

New in 0.9.4. RFpix can send through a radio connected to another computer, at home or across the internet (through Tailscale, say), if that computer runs a remote-control program that takes transmit sound over a WebSocket (such as KD9DD's FT-991A remote). Three parts work together:

- **The sound:** in **Settings > Radio**, pick **Network: send to a remote radio (WebSocket)** in the **Send** list. Under it, type the remote program's **Address** (it starts `ws://` or `wss://`, for example `ws://192.168.1.50:8073/api/txaudio` on your home network, or `wss://shack.example.ts.net/api/txaudio` through Tailscale; type all of it, with the part after the port) and its **Password**, then click **Test**: RFpix connects and logs in, sends no sound and doesn't key the radio. The password is kept protected, as the FTP one is.
- **The keying:** the sound doesn't key the radio, and VOX can't hear it, so RFpix keys it through Hamlib. In **Settings > Radio**, pick **Shared through rigctld** with the remote computer's address and its Hamlib port, and nothing in front (for example `192.168.1.50:4533` at home, or `shack.example.ts.net:4533` through Tailscale; it isn't the web page's port), keying by CAT, and **Connect**. RFpix logs in before it keys, so a wrong address or password never puts the radio on the air.
- **Receiving:** open the remote program's page in your web browser, and in **Settings > Radio** pick **This PC's sound** for the browser in the **Receive** list (see [Listening to this PC's sound](#listening-to-this-pcs-sound)).

**If the sound connects but the radio won't:** they use two different ports, so one can work without the other. The remote computer's firewall must let this computer reach the Hamlib port, and the remote program may keep a list of the computers or networks it accepts (KD9DD's remote calls it `allowed_networks`, and says *refused Hamlib connection* in its window). On a home network, add this computer's own address to it, for example `192.168.1.20/32`, and restart the remote program. Allow only the computers you use: the Hamlib port has no password and can key the radio.

**Keep it on a protected network.** With a `ws://` address, RFpix itself doesn't encrypt the password or the sound, and the keying through rigctld has no password or encryption at all. Tailscale encrypts everything between the two computers it runs on, so the simplest safe way is Tailscale on both: this computer and the one at the radio. If it runs on another box that passes the connection along your home network instead, that last stretch isn't encrypted by Tailscale. Don't open the remote program's or rigctld's ports to the internet.

The sound goes out at 48 kHz, 16-bit, about a second ahead of the radio, so a short network hiccup doesn't make a gap. The **Send level** slider still works. Sound-card calibration isn't needed: the remote computer's sound card sets the pace. If the remote program stops the transmission (the radio was unkeyed there, or its transmit timer ran out), RFpix stops sending, unkeys and shows its reason. The log notes how much was played and any gaps where the network fell behind.
#### The waterfall's marks

The thin vertical lines on the waterfall show where a good signal should sit. Point at the waterfall to see the frequency, and what a mark is.

Each mode has its own marks (since 0.8.0; before, the digital marks showed for every digital signal, though only HamDRM has those tones). **They follow what's being received:** they match the mode picked, and if a picture of another mode arrives (a recording played in, say) they switch to its marks until the mode picked is changed.

- **Analog SSTV:** **S** 1200 Hz (sync), **B** 1500 Hz (black), **V** 1900 Hz (the VIS start code) and **W** 2300 Hz (white). An analog picture is one tone sweeping between B and W, with a sync pulse at S at the start of every line.
- **DRM:** three lines at 725, 1475 and 1850 Hz. Every HamDRM signal has a steady tone on each of them, so its three bright lines should sit on the marks.
- **RF-FM+:** two dashed lines at the edges of its band, about 305 and 2977 Hz. The signal is an even block with no tone standing out, so the block should fill the space between them.
- **RF-Hybrid:** three lines at 328, 1500 and 2672 Hz: the edges of its band and its middle, where it has a steady tone on every symbol. Its three thin lines should sit on the marks.

On SSB, a signal sitting off its marks means the two stations are off frequency from each other (see Troubleshooting, section 20).

#### Where pictures are saved

DRM and RF-FM+ pictures go to **Documents\RFpix\Received\Digital**, analog SSTV pictures to **Documents\RFpix\Received\Analog**, and RF-Hybrid pictures to **Documents\RFpix\Received\RF-Hybrid** (new in 0.9.2: 0.9.1 kept them with the analog pictures, and 0.9.0 and earlier with the digital ones; RFpix moves those to RF-Hybrid when it starts). Each file is named with the date, time and sender, for example *2026-10-22 2130 N0ABC tower.jpg*. (If you've moved your pictures with **Change folder…** on the Gallery page, they go to that folder's Received instead.) Every picture also appears in the **Gallery** (section 16), and can be copied to your website (section 17).

#### Recording each picture

Tick **Record each picture** (under **Record** on the Receive tab) and RFpix records each picture by itself while it listens: each recording starts 10 seconds before the picture was found and stops 5 seconds after it ends (a fade that comes back within those 5 seconds stays in the same file). Only the mode RFpix is listening for is recorded (Analog SSTV, DRM, RF-FM+ or RF-Hybrid). Between pictures nothing is recorded.

The recordings go to **Documents\RFpix\Recordings\Automatic**, named for when the picture started, what it was, and any callsign heard, such as *2026-11-28 1930 SSTV Martin 2.wav* or *2026-12-05 1945 RF-FM+ N0CALL.wav* (*RFpix FM* in recordings made before 0.8.0). Play one back with **Play recording…**: it decodes like the radio.

So they don't fill the disk, old ones are deleted. On **Settings > Misc**, under **Automatic recordings**, choose how many days to keep them (1 to 7) and the most space they may take, in MB (1000 MB at first). RFpix deletes those older than the days set, then the oldest until the rest fit. A recording takes about 6 MB a minute, so 1000 MB holds about 140 Martin 2 pictures. Recordings made with the **Record** button (in Documents\RFpix\Recordings) are never deleted.

While **Record** is recording, nothing is recorded automatically (that recording already has the sound). Clicking **Stop recording** during an automatic recording saves it, and the next picture is recorded as usual.

#### The picture in its own window

**Double-click the picture** on the Receive tab to open it in RFpix's own picture viewer, a window you can make as big as you like (on a second monitor, say, during a net).

- **It follows the Receive tab:** each new picture appears in it as it arrives, filling in, with the Receive tab's caption underneath (the mode, who it's from, the time).
- **The picture fills the window and keeps its shape:** make the window bigger and the picture grows with it.
- There's only one viewer: double-clicking again brings it to the front.
- It opens where you last left it, at the size you left it.
- To zoom in, save a copy or send a picture back, use the **Gallery** (section 16), where double-clicking a picture opens it in your computer's own picture viewer.

#### The Receive tab in its own window

Click **Pop out Receive** at the top right of the TX/RX page to move the Receive tab into a window of its own, so you can watch receiving while you send, or put it on a second monitor. Listening carries on. Close that window (or click **Bring Receive back**) to put it back.

### 6. Receiving analog SSTV

Pick **Analog SSTV** under **Listening for**. RFpix receives the analog modes MMSSTV, QSSTV and most SSTV programs and apps send (section 11 lists them), and paints each picture line by line as it arrives. Under the picture, **Weak signals**, **‹ Earlier**, **Later ›** and **Analog auto slant** appear (section 5 describes them).

#### The boxes

While an analog picture arrives, the boxes show its **Mode**, **Line \_\_\_ of \_\_\_**, and **From** (the sender's callsign, read from the short FSK ID warble that MMSSTV, QSSTV and RFpix send after a picture). They keep the last picture's details until the next one starts.

#### Analog pictures that started before you were listening

An analog picture normally begins with a short start code (the VIS code) that says which mode it is. If you started listening partway through, or the code was lost in noise, RFpix works out the mode from the picture's sync pulses after about five lines. The picture then starts at the top of the frame with the line where it was found, and is marked **joined partway**. RFpix reads the VIS code even through heavy noise and fading (tested down to about 8 dB signal-to-noise on HF fading paths), so this mostly happens when you start listening late. (Before 0.7.5 beta a very weak VIS code could be read as the wrong mode, such as a Martin 1 as a Robot 36, and the picture came out as noise; RFpix now reads the code's tones as they were sent and checks it again once its end is known.)

RFpix checks a start code carefully before believing it: each of its tones must sit where a VIS code's tones do. So voice on the frequency, or noise, isn't taken for one (since 0.8.1: before, people talking over a weak picture could start several "pictures" of noise and cut the real one off).

#### When an analog picture fades out

RFpix measures how far the signal stands above the noise at every moment, for every pixel. **Weak signals**, under the picture on the Receive tab, sets what it does with a pixel heard only faintly:

| Choice | What it does | Looks like |
|---|---|---|
| **Shorter guessing** (to start with) | A weak pixel leans on the pixels just around it (the lines just above and below, and either side), the more the weaker it is. Weak color fades to gray: noise on its own reads as green in Robot and PD pictures, which used to wash a deep fade green. | The smoothest. Fine detail can soften. |
| **Own share** | The same, but every pixel keeps at least 40% of what was heard for it, so detail that was there can't be smoothed away. | More speckle; letters and edges hold up better in a fade. |
| **No smoothing** | Each pixel is just what was heard for it, as MMSSTV draws. | The most speckle, like MMSSTV's copy. |

New pictures are drawn the way it's set. You can also change your mind afterwards: RFpix keeps the last 5 analog pictures with their measurements, so changing **Weak signals** redraws the picture on the screen in a split second, even while the next one arrives. **‹ Earlier** and **Later ›** step through those 5. An earlier picture stays on the screen while new pictures arrive, so you can take your time with it: the new ones are still received and saved, and a line under the picture says what's arriving. **Later ›** past the newest goes back to the pictures as they arrive. A picture drawn again replaces its copy in the Gallery, and its website copy too if that hasn't gone up yet (once uploaded, the website keeps the first one).

These choices came from recordings of pictures received side by side with MMSSTV (Nov 28, 2026). Until 0.7.5 beta RFpix reached up to 12 lines either way into a deep fade, which smeared letters past reading; now it looks only 2 lines away. It never copies one line on down the picture (which on a weak band made vertical streaks).

If RFpix loses an analog picture's sync pulses partway through (in a deep fade, or a weak signal whose syncs sink into the noise), the Receive tab says *the signal faded at line …, still drawing on its timing*. As MMSSTV does, RFpix **keeps drawing the picture** on the timing it has, since on a weak band the picture often carries on in the noise. If the syncs come back, it carries on as before, even if the sending computer's timing jumped a little meanwhile (up to 25 ms, as heard on 20 m in Nov 2026): the rest of the picture is drawn on the new timing, in its right place. When the picture is over, it's kept as far as the sync tone could still be heard on its beat, so if the sender stopped, or the band closed, the rest isn't filled with noise. A "picture" whose sync was never heard at all (noise taken for a start code) isn't saved.

You get one picture in the Gallery, not two halves. It's saved (and uploaded) once, when it's really over: when it finishes, when its time is up, when a new picture starts, or when you stop listening. If the sender's FSK ID comes while the signal is faded, the callsign is saved with the picture.

#### Two stations at once

If another station starts a picture while one is arriving (with its start code, or found from its sync pulses when its start code was lost under the first), RFpix shows the new one, and keeps receiving the first one behind it for a few lines to see what happened:

- **The first station had stopped**: the first picture is saved as far as it was sent, marked *cut short when another picture started*.
- **Both stations are sending ("doubling")**: RFpix receives **both pictures to their end**. The first is saved too, marked *doubled: another station started at line …*, and shows the doubling where the two overlap. A line under the new picture says so. (MMSSTV carries on the first picture but misses the start of the second.)

Both go in the Gallery, and the first is among the last 5 pictures that **‹ Earlier** steps through.

RFpix also checks each picture's start against its first few lines' sync pulses: in noise the start code can put it a little late, which used to make it lose the picture after 20 lines.

When Receive is left running, many of these are only scraps: the end of a picture, or noise that looked like one. So a picture found without its VIS code is **saved to the Gallery only when at least half of it arrived**. One that isn't kept still shows on the Receive tab until the next picture, with a note under it such as *Not saved to the Gallery: only 30% received*. To keep more or fewer, change **Analog pictures without their VIS code** on **Settings > Misc** (25%, 50%, 75% or 100%, or untick it to keep none). Pictures that started with their VIS code are always saved, even if they were cut short. Whether these pictures go to your website is a separate setting, on the FTP server tab (section 17).

### 7. Receiving DRM

Pick **DRM** under **Listening for**. RFpix receives HamDRM pictures, the digital SSTV EasyPal and QSSTV send, as well as RFpix's own. A DRM picture arrives as a file, in pieces; when every piece is in, it's an exact copy of the file sent. EasyPal sends JPEG 2000 pictures, which RFpix shows; RFpix can also send AVIF, which only RFpix shows (section 12).

#### The signal and settings boxes

| Box | Meaning |
| --- | --- |
| **Offset** | How far the signal is from where it should be, in Hz. Small numbers are fine; RFpix follows the signal. |
| **Clock** | How fast or slow the sender's sound card runs, in parts per million (ppm). RFpix corrects for it. |
| **Strength** | How strong the signal is, as a percentage. |
| **Quality** | The signal's quality in dB, with the quality these settings need in brackets: **14 dB (11)** means 14 dB heard and 11 needed. The box is **green** when the picture should come through, **red** when pieces are likely to be lost. |

The settings boxes show how the picture was sent: **Mode**, **Bandwidth**, **QAM**, **Interleave**, **Protection**, **Reed-Solomon** (or the Fountain repair data), and who it's **From**. They're filled in once the signal's settings have been read ("Settings read from 3 of 3 frames"), and stay until the next picture starts. The line under the picture says what's arriving and how many of its pieces are in.

#### Missing pieces (BSR)

A digital picture arrives in pieces. When some are lost to noise or fading, a **Missing pieces** box appears under the picture.

1. Choose the picture from the list (the newest is chosen already).
2. Click **Ask for them (BSR)**. RFpix keys your radio briefly and sends a request.
3. If the sender's program answers (RFpix, EasyPal and QSSTV all do), only the missing pieces are sent again, and the picture completes on its own.

When someone asks *you* for pieces of one of your pictures, a bar appears at the top of the TX/RX page: click **Send the pieces**, or **Not now**.

**Pictures sent with Fountain repair data** work a little differently, and better for a net:

- The Missing pieces list says how many **more** pieces the picture needs ("needs 8 more pieces"), and the request asks for just that many. Any pieces will do.
- The sender answers with **new repair pieces**. Each one fills a gap in anyone's copy, whichever pieces they missed.
- **RF-FM+ pictures** are marked "RF-FM+" in the list. Their request goes out in RF-FM+ itself (about 3 seconds, at its toughest speed), and the answer comes back in RF-FM+ at the picture's speed.
- If several stations ask while the bar is showing, their requests combine into **one** answer, big enough for the station that needs the most. For example, three stations each missing about 20 different pieces are all completed by about 10 new pieces, instead of sending all 58 missed pieces again.

### 8. Receiving RF-FM+

Pick **RF-FM+** under **Listening for**. RF-FM+ (called RFpix FM before 0.8.0) is RFpix's own digital signal for FM radios, simplex or through a repeater; only RFpix 0.7.1 or newer sends and receives it. Like DRM, a picture arrives as a file, and when it's complete it's an exact copy of the file sent.

- **On the Receive tab,** while an RF-FM+ signal arrives, the digital boxes show its speed (**Mode** reads FM 1 to FM 6, **QAM** the QAM in the middle of the band, **Protection** the error correction), **Repair** (the sender's choice, such as *Fountain 20%*; just *Fountain* from RFpix 0.9.0 or earlier), the sender's callsign, and the **Quality** (green when it's enough for that speed). Offset, Clock and Strength are DRM's readings, so they don't show for RF-FM+. The line under the picture says how many of the pieces needed have arrived.
- **It goes out in frames of about 3 seconds.** A station that tunes in late, or loses the repeater for a few seconds, picks up at the next frame. The sender's callsign and the picture's name go out every few frames, so a late station still gets them.
- **It always carries the fountain code,** so a station that misses part of a picture can catch the rest when it's sent again, and **missing pieces** are asked for as for DRM's Fountain pictures (section 7, Missing pieces): the request goes out in RF-FM+ itself, one frame of about 3 seconds, and the sender's RFpix answers with new repair pieces at the picture's own speed.

![The Receive tab with RF-FM+ picked, after an RF-FM+ picture came through: its speed, settings and Quality in the boxes](images/receive-rf-fm.png)

#### The level check, as a listening station

When a station sends a **Level check** (section 13), every RFpix listening for RF-FM+ (0.7.4 or newer) sees each of its six steps arrive, then the result on its Receive tab, for example: *Level check: best at step 5 (+3 dB), quality 28 dB, enough for FM 6. Read out "step 5".* It also lists the quality at every step, and says if the sender could go louder or should turn down. The result goes in the log too. **Read your best step out over the air**, so the sender can pick it.

### 9. Receiving RF-Hybrid

![The Receive tab with RF-Hybrid picked: a DD60 picture from N0CALL, 29% in and already whole, quality 20 dB, about P5](images/receive-rf-hybrid.png)

Pick **RF-Hybrid** under **Listening for**. RF-Hybrid is RFpix's own picture mode for HF (section 14); only RFpix 0.8.0 or newer sends and receives it. The Receive tab says *Receiving RF-Hybrid* a few seconds into a transmission. Every part of an RF-Hybrid picture is spread over the whole transmission, so a **grainy whole picture appears once about a quarter has arrived**, and sharpens every few seconds until the end. The finished picture comes a few seconds after that; on a slower computer the last decode of a long one can take a few minutes, so leave RFpix listening until it shows. The boxes show the speed (**DD20**, **DD60** or **DD90**: section 14), how much has **Arrived**, the **Quality** (about 0 dB gives a grainy picture, 20 dB a sharp one), the **Picture** it should give, and who it's **From**.

**Picture** (since 0.8.1) is an estimate of the picture's P report from the Quality, such as *about P3*: what a photo usually looks like at that Quality and speed, measured on RFpix's test bench over HF paths from clean to poor. It's an estimate, so "about": at each Quality, about 7 photos in 10 got that P, and the rest a step either side. Pictures with sharp text or line drawings score lower for the same look, so may look a step worse (the test cards, for one, measure about a step below the estimate). Since 0.9.1 the estimate also covers weak signals properly (before, it said about P3 below a Quality of 0 dB, as two stations found on the air on Dec 12, 2026). New in 0.9.3, the P scale below is a step stricter from P2 up, to match how operators judged pictures received on the air on Dec 19, 2026: a picture RFpix called P2 they'd call P1, and P3 P2. Below a Quality of 0 dB a photo is now usually about P1. It goes in the caption, the Gallery's details and the log too, and clears when the next picture starts. A test transmission's P is measured exactly, against RFpix's own copy of the picture (in the test result line).

| P report | Meaning | PSNR (photos) |
| --- | --- | --- |
| P5 | Broadcast quality | 36 dB and up |
| P4 | Very good, some noise | 30 to 36 dB |
| P3 | Good, more noisy | 26 to 30 dB |
| P2 | Fair, noisy | 22 to 26 dB |
| P1 | Barely visible | 13 to 22 dB |
| P0 | Nothing usable | below about 13 dB |

At the end the picture is saved with the sender's callsign and the picture's name, in the received digital pictures.

**Sound that skips** (new in 0.9.5): when the sound loses or repeats a moment, as a web receiver's stream does when it stutters, RF-Hybrid now finds its place again after each skip. Before, one skip of a hundredth of a second could spoil the rest of the picture, or lose it. What fell in the skip itself is still lost, and very weak signals with many skips can still be missed. DRM, RF-FM+ and analog pictures aren't changed by this.

There's nothing to ask for again: a weak signal gives a grainier picture, not a picture with pieces missing. RF-Hybrid is found with the two radios up to about 400 Hz apart, but its quality is best when both are on the same frequency (its marks on the waterfall show it: section 5).

## Part 3: Sending

### 10. The Send tab

Every mode is sent the same way: on the **Send** tab, pick the mode under **Send as** (the same choice as **Listening for** on the Receive tab), open a picture, make the mode's one choice, and click **Send**. Only the boxes for the mode picked show. This section covers what's the same in every mode; sections 11 to 14 cover each mode.

#### Step by step

1. Click **Open picture…**, or drag a picture file onto the tab. JPEG, PNG and most other picture files work.
2. Pick the mode under **Send as**: **Analog SSTV**, **DRM**, **RF-FM+** or **RF-Hybrid**.
3. Make the mode's choice on the right: the analog **Mode** (section 11), the **Transmit time** for DRM and RF-FM+ (sections 12 and 13), or the RF-Hybrid **Speed** (section 14). RFpix fits the picture to it at once.
4. Check the two pictures: **Original** on the left, **As sent** on the right, exactly as it will go out. For DRM and RF-FM+, tick **Zoom to full size** to look closely at small text; drag either picture to look around.
5. Check the time box on the right: green means it fits.
6. Click **Send**. RFpix keys the radio, sends the picture, and releases the radio. While it's sending, the button reads **Stop**, to end it early. Listening carries on while you send.

#### Transmit level

The **Transmit level** slider sets how loud RFpix's sound is: 0 dB is QSSTV's level, and each 6 dB down halves it. Leave the radio's Windows volume where your other programs need it and set the level here. Start around -30 dB and raise it while sending until the radio's ALC barely moves. Too much level is the most common reason pictures fail: the settings still decode but the picture doesn't.

#### Repeater time-out and lead-in

**Repeater time-out** (the longest your repeater stays on the air for one transmission, often 3:00) and **Lead-in** (quiet after keying, while the repeater opens: 0.3 to 1.5 s) always show for **RF-FM+**, which is made for FM repeaters. RFpix won't send anything longer than the time-out. For **DRM** and **Analog SSTV** they show only with **Show the repeater time-out and lead-in for DRM and Analog SSTV** ticked on **Settings > Operator**; unticked, DRM and analog pictures go out with no time-out and the usual short lead-in (0.3 s). **RF-Hybrid**, for HF, never has them.

**Sending DRM through a repeater** (the net's 70 cm repeater, say): tick that box, so the two show for DRM and analog too. (Since 0.8.1. Updating from an earlier version, it starts ticked if you were using a time-out or a longer lead-in, so nothing changes for you.)

#### Identifying and waterfall messages

The buttons under the time box send short extras on their own (**CW** and **Tune** in every mode; the others with DRM and RF-FM+):

| Button | Sends |
| --- | --- |
| **CW** | Your callsign in Morse code: a 750 Hz tone at 15 words per minute. |
| **Tune** | A steady 750 Hz tone, to tune your antenna or check your SWR, until you click the button again (it says **Stop** meanwhile), or for at most 30 seconds. It goes out at the **Transmit level**, at the same level as the CW. RFpix doesn't change the radio's power: as with WSJT-X's Tune, turn the radio's power down first if your tuner or amplifier needs less for tuning. |
| **ID** | Your callsign written on everyone's waterfall. |
| **WF TXT** | A short text of your own (up to 40 characters) written on everyone's waterfall. |
| **WF PIC** | A small picture (a logo, say) drawn on everyone's waterfall, in shades of gray. |

To write text on the waterfall before and after *every* picture ("CQ SSTV NET" and "73 de N0CALL", say), type it in **Settings > Operator > Waterfall text**. It's added to DRM and RF-FM+ pictures only.

To identify in CW after every DRM or RF-FM+ picture, tick **Send my callsign in CW after the picture** (under **Transmit time**). Half a second after the picture (and its waterfall text) ends, RFpix sends your callsign in Morse code, at the same tone and speed as the **CW** button; the time box counts it. It's only for pictures sent from the Send tab (not missing pieces sent again; the tests have their own box, section 19), and it's separate from the analog and RF-Hybrid boxes of the same name (sections 11 and 14). It starts unticked.

#### Overlay templates

The **Template…** button above the pictures draws your callsign, a CQ card or a reply on the picture as it goes out, in every mode. Beside it, **None** and your five favorite templates are one click away. The **To**, **Name**, **RST** and **Listening on** boxes below fill in the template's codes, with a box for any of its text marked to change on the Send tab. See section 15.

#### Saving instead of sending

**Save as sound file…** saves the transmission as a WAV file instead of sending it, to play into another program or to check it.

### 11. Sending analog SSTV

On the **Send** tab, choose **Analog SSTV**, open a picture, pick a **Mode**, and click **Send**. Each analog mode has its own picture size and time, so there's no transmit time to choose: RFpix makes the picture fit the mode.

![The Send tab in Analog, with the mode list open, the Reply template, and Fit the picture](images/send-analog.png)

*A photo in Martin 2 with the Reply template and Whole picture: all of the photo in the mode's 320 × 256 frame, with black bars above and below.*

In analog, only the analog parts of the tab show: the mode and how the picture is fitted (and the Repeater time-out and Lead-in, if they're turned on for DRM and analog on **Settings > Operator**). The rest (profiles, the DRM and RF-FM+ settings, transmit time, size, quality and format, and the ID, WF TXT and WF PIC buttons) come back, as you left them, when you switch to **DRM** or **RF-FM+**.

#### The modes

MMSSTV, QSSTV and most SSTV programs and phone apps receive these. Martin 1 and Scottie 1 are the most common on HF and FM nets; Robot 36 is the quickest in color. B/W 8 and B/W 12 are small black-and-white pictures (MMSSTV sends them; some phone apps may not receive them).

| Mode | Picture size | Time on the air |
| --- | --- | --- |
| B/W 8 | 160 × 120, black and white | 0:09 |
| B/W 12 | 160 × 120, black and white | 0:13 |
| Robot 36 | 320 × 240 | 0:37 |
| PD 50 | 320 × 256 | 0:51 |
| Martin 2 | 320 × 256 | 0:59 |
| Scottie 2 | 320 × 256 | 1:13 |
| Robot 72 | 320 × 240 | 1:13 |
| PD 90 | 320 × 256 | 1:31 |
| Scottie 1 | 320 × 256 | 1:51 |
| Martin 1 | 320 × 256 | 1:56 |
| PD 120 | 640 × 496 | 2:08 |
| PD 160 | 512 × 400 | 2:42 |
| PD 180 | 640 × 496 | 3:08 |
| PD 240 | 640 × 496 | 4:09 |
| Scottie DX | 320 × 256 | 4:30 |
| PD 290 | 800 × 616 | 4:50 |

The time box shows the whole time on the air, and, with the repeater settings showing, turns red if it's longer than the **Repeater time-out** (pick a shorter mode then).

#### Fitting the picture

Under the original picture, **Fit the picture** has two choices:

- **Fill the frame:** the picture is enlarged or reduced to fill the mode's frame, and the edges that don't fit are cut off (as most SSTV programs do).
- **Whole picture:** all of the picture is shown, with black bars where it doesn't fill the frame.

#### What goes out

RFpix sends an analog picture the way MMSSTV does:

1. a short preamble of eight quick tones (0.8 second);
2. the VIS code, which tells the receiver which mode follows;
3. the picture, line by line;
4. your callsign as an **FSK ID**, a short warble about a second long. MMSSTV, QSSTV and RFpix show it as who sent the picture.

Tick **Send my callsign in CW after the picture** (under the mode list) to add your callsign in Morse code half a second later, at the same tone and speed as the CW button.

Analog pictures go out without waterfall text. Overlay templates (section 15) work in analog too: they're drawn at the mode's size, so they stay sharp.

### 12. Sending DRM

On the **Send** tab, choose **DRM** under **Send as**, open a picture, pick how long it should take (**Transmit time**, 0:30 to 4:00), and click **Send**. RFpix works out the size and quality that fit that time, and shows the picture exactly as it will go out. EasyPal, QSSTV and other RFpix stations receive it.

![The Send tab in DRM, with a picture open, the Reply template picked from the favorites row, and the green time box](images/send-digital.png)

*A 4000 × 3000 photo fitted to 2:00 with the Reply template: sent as 1280 × 960 in AVIF, 71.9 kB, 2:03 on the air with the waterfall text. The template's callsign line is chosen on As sent (the dashed outline with corner squares), ready to be moved or resized for this picture (section 15).*

#### The time box

| Color | Meaning |
| --- | --- |
| **Green** | It fits the transmit time (and your repeater's time-out). |
| **Yellow** | A few seconds over the transmit time. |
| **Red** | Over the transmit time, or over the repeater's time-out. Over the time-out, RFpix won't send it, because the repeater would cut it off. |

The box also says how big the file is, and how many seconds of waterfall text are added.

#### Fine-tuning the size and quality

RFpix's choice is usually right. To change it, move the **Size** slider (or click one of the size buttons under it, such as 640 or 1024) or the **Quality** slider. The time box then shows whether your choice still fits. Choosing a **Transmit time** again goes back to RFpix's choice.

#### Format

| Format | Use it for |
| --- | --- |
| **JPEG 2000** (everyone) | The usual choice. What EasyPal sends; QSSTV, EasyPal and RFpix all show it. |
| **JPEG** (everyone) | Shown by everything, but blurrier and blockier than JPEG 2000 at the same size. |
| **AVIF** (RFpix only) | The best-looking for its size, so pictures go out sharper or faster. Only RFpix shows it: QSSTV and EasyPal stations get a file they can't open. |

#### The send settings

These say how the picture is sent. Every station listening for DRM receives any of them automatically.

| Setting | Choices | What it does |
| --- | --- | --- |
| **Mode** | A, B, E | A carries the most data; B and E hold up better on fading paths, more slowly. |
| **Bandwidth** | 2.2 kHz, 2.5 kHz | 2.5 kHz is faster; 2.2 kHz fits narrower radio filters. |
| **QAM** | 4, 16, 64 | 64 is fastest but needs a strong, clean signal; 4 is slowest and toughest. |
| **Interleave** | Long, Short | Long spreads the data over more time, riding out fades better. |
| **Protection** | High, Low | High adds more error correction, at lower speed. |
| **Repair data** | None, RS1 to RS4, Fountain 20%, 50%, 75% | Extra repair data across the whole picture, for weak paths. Reed-Solomon: RS1 rebuilds about an eighth missing, RS2 a quarter, RS3 over a third, RS4 half; it costs time. Fountain: RFpix's own repair code, which rebuilds missing pieces wherever the gaps fall and sends no repeats, so it's quicker. 20% is the quickest, 50% is for everyday use (as good as RS2 or better), 75% is for bad conditions. Only RFpix stations can receive Fountain pictures. |
| **Repeater time-out** | None, 1:00 to 10:00 | The longest your repeater stays on the air for one transmission (often 3:00). RFpix won't send anything longer. None for simplex or HF. Shown only with the repeater box ticked on **Settings > Operator** (section 10). |
| **Lead-in** | 0.3 to 1.5 s | Quiet after keying, before the picture starts, while a repeater opens. Raise it if the start of your pictures gets lost. Shown as Repeater time-out is. |

#### Profiles

A profile is a saved set of send settings and transmit time, for DRM or for RF-FM+: the **Profile** list shows the ones for the mode picked. RFpix comes with **Net repeater (70 cm)**, for DRM: Mode B, 2.5 kHz, 16-QAM, Long, High, no Reed-Solomon, 2:00, a 3:00 time-out and a 0.3 s lead-in. Every test came through on the net's 70 cm repeater with it. Its time-out and lead-in apply only with the repeater box ticked on **Settings > Operator** (section 10).

- To use a profile, choose it from the **Profile** list.
- To keep your own settings, set them up, click **Save as profile…**, type a name (such as *HF evening net*) and click **Save**.
- To remove one of your profiles, choose it and click **Delete**.

**RF-FM+ profiles keep the Transmit level too** (new in 0.9.0): **Save as profile…** saves the slider's level with an RF-FM+ profile, and picking the profile puts the slider back there. So a profile for each repeater keeps the level you found for it with the **Level check** (section 13). Moving the slider afterwards doesn't change the profile: while the slider isn't at the profile's level, a note under it says so (*Profile: −24 dB*); pick the profile again to go back, or save it again under the same name to keep the new level. DRM profiles, and RF-FM+ profiles saved before 0.9.0, don't keep a level: picking one leaves the slider where it is.

### 13. Sending RF-FM+

RF-FM+ (called RFpix FM before 0.8.0) is RFpix's own signal, made for FM radios (simplex or through a repeater). On the **Send** tab, pick **RF-FM+** under **Send as**, then a **Speed** and a **Transmit time**, open a picture and click **Send**. For the same signal, it's about twice as fast as DRM's settings that come through it. Only stations running RFpix 0.7.1 or newer receive it (not EasyPal or QSSTV); since 0.8.0 they need **RF-FM+** picked (before, Digital received it alongside HamDRM). It's for FM: on SSB, use DRM or RF-Hybrid.

![The Send tab with RF-FM+ picked, a profile chosen, and the Level check button](images/send-rf-fm.png)

*FM 6 with the profile "My Profile", saved with the Transmit level at −20 dB. The slider has been moved to −28 dB, so the note under it shows the profile's level (see Profiles, below).*

| Speed | Picture data | What it's for |
| --- | --- | --- |
| **FM 1** | 1.8 kbit/s | The toughest, for the weakest signals |
| **FM 2** | 3.1 kbit/s | Tough: comes through where HamDRM's toughest settings do, about 50% faster |
| **FM 3** | 4.9 kbit/s | The usual choice: as tough as HamDRM's B 16-QAM with Fountain 20%, at twice the speed |
| **FM 4** | 6.7 kbit/s | Fast, for a fair signal: about 1.4 times the data of HamDRM's fastest setting (A 64-QAM low), and tougher |
| **FM 5** | 8.9 kbit/s | Fast, for a strong signal, with the transmit level a little hot |
| **FM 6** | 11.0 kbit/s | The fastest, only for a very clean signal: the receiving station's Quality box near 30 dB (new in 0.7.4 beta, for testing) |

RF-FM+ sends a file, as DRM does: the time box, **Fine-tuning the size and quality**, **Format** and **Profiles** work the same (section 12), and so does the waterfall text. In place of DRM's Mode, Bandwidth, QAM, Interleave and Protection there's the **Speed**, and the **Repeater time-out** and **Lead-in** always show (section 10).

- **It always carries the fountain code.** The **Repair data** list offers Fountain 20%, 50% or 75% (20% unless you pick more). A station that misses part of a picture can catch the rest when it's sent again, as with HamDRM's Fountain pictures.
- **Tested on the air** through the net's repeater (Nov 20, 2026): FM 2 and FM 3 came through reliably, and FM 4 too once the receiver was improved (checked on the recordings). FM 5 came through radio to radio on the first try. On Nov 23, FM 4 and FM 5 came through well, with the Quality box reading 24-29 dB.
- **The transmit level matters more than with HamDRM.** The faster speeds come through weaker signals with the level a little hotter than you'd use for HamDRM. FM 5 needs it. The **Level check** (below) finds the best level.
- **It goes out in frames of about 3 seconds.** A station that tunes in late, or loses the repeater for a few seconds, picks up at the next frame. The sender's callsign and the picture's name go out every few frames, so a late station still gets them.
- **It's documented publicly,** as the FCC asks of a new digital mode: the full technical description is in [RFPIX_FM_SPEC.md](RFPIX_FM_SPEC.md) (written when it was called RFpix FM). Identify your station by voice or CW as usual: the callsign RFpix sends inside the signal is handy for the stations receiving, but it doesn't count as your identification.

#### The level check: finding the best transmit level

On FM, how well a digital picture arrives depends mostly on the sending station's **Transmit level** (how far it swings the radio's frequency). Too low, and FM's noise wins; too high, and your radio's limiter (and the repeater's) clips the signal. The receive level makes little difference, as long as the receiving sound card isn't overloaded. The level check finds the best transmit level in about 20 seconds (new in 0.7.4 beta).

1. **On the Send tab**, with **RF-FM+** picked, click **Level check**. RFpix sends about 18 seconds of RF-FM+ in six steps, 3 dB apart: from 9 dB below your Transmit level to 6 dB above it (or up to 0 dB, if that's less). No picture is needed.
2. **Every listening station** running RFpix 0.7.4 or newer, listening for RF-FM+ (with Digital picked, before 0.8.0), sees each step arrive, then the result on its Receive tab (section 8), for example: *Level check: best at step 5 (+3 dB), quality 28 dB, enough for FM 6. Read out "step 5".* It also lists the quality at every step, and says if the sender could go louder or should turn down. The result goes in each station's log too.
3. **Each station reads out its best step** over the air.
4. **On your Send tab**, the steps are listed with the levels they went out at. Pick the step and click **Use this level**: the Transmit level is set to it. If your own RFpix heard the check back (on a second radio, or the repeater's output), its own best step is shown and picked to start with. With one of your RF-FM+ profiles picked, **Save to this profile** then keeps that level in the profile (new in 0.9.0).
5. **If you picked step 1 or step 6,** the best level may lie further on than the check tried. RFpix says so and offers **Run the level check again**, around the level just set: read out and pick as before. If step 6 was best and the Transmit level is already at 0 dB, turn up the radio's own audio input level first.

**With several stations,** use the best step of the station whose quality was lowest. Clipping happens at your radio and the repeater, so it's the same for everyone; noise depends on how well each station hears the repeater. A weak station gains from a little more level, a strong one loses little from it. If one station alone says the louder steps were worse, check their radio is on wide FM, not narrow. The best level belongs to your radio and the repeater, so you only need to find it again if something in that chain changes.

### 14. Sending RF-Hybrid

RF-Hybrid is RFpix's own picture mode for HF (new in the public RFpix in 0.8.0; tested in RFpix-Fast from Nov 2026). It's half digital and half analog: the picture's outline (how strong each part of it is, its average colors, and who sent it) goes as tough, error-corrected digital data, and its detail as analog levels. So a weak or fading HF signal gives a **grainier picture rather than none**, the way analog SSTV does, but in a fraction of the time. Only RFpix 0.8.0 or newer receives it (not MMSSTV, EasyPal or QSSTV), listening with **RF-Hybrid** picked.

On the **Send** tab, choose **RF-Hybrid** under **Send as**, pick a **Speed**, open a picture and click **Send**.

![The Send tab with RF-Hybrid picked, its Speed list open: DD20, DD20W, DD60, DD60W and DD90, each with its size and time](images/send-rf-hybrid.png)

Each speed is named for its time on the air; the list shows its size and time too (*DD60  ·  640 × 496  ·  1:00*):

| Speed | Picture size | Time on the air | The same size as |
| --- | --- | --- | --- |
| **DD20** | 320 × 240 | 0:20 | Robot 36 (0:37) |
| **DD60** | 640 × 496 | 1:00 | PD 120 (2:08) |
| **DD90** | 800 × 616 | 1:30 | PD 290 (4:50) |
| **DD20W** | 320 × 240 | 0:40 | Robot 36 (0:37) |
| **DD60W** | 640 × 496 | 2:00 | PD 120 (2:08) |

The list puts each weak-path speed under the speed whose picture it sends: DD20, DD20W, DD60, DD60W, DD90.

(The names are new in 0.8.2; the signal is the same as before. RFpix 0.8.0 and 0.8.1 receive the first three, showing them as *320 x 240*, *640 x 496* and *800 x 616*.)

#### The weak-path speeds: DD20W and DD60W (new in 0.9.0)

**DD20W** and **DD60W** send the same picture as DD20 and DD60 in twice the time, for when the band is weak or fading hard. The extra time goes on getting the picture through, not on more detail:

- **They get a picture through about 4 dB weaker signals** than DD20 and DD60, and where both get through, theirs is 1.5 to 3 dB cleaner (less grain). Measured on RFpix's test bench through a model of an SSB transmitter, on noisy and fading HF paths.
- **How:** the digital part (the outline, which must arrive for any picture) is sent twice as often; the detail goes on three-quarters of the room, so each part of it is sent stronger; and RFpix lowers the signal's peaks a little before it goes out, so the transmitter puts out more average power at the same peak power. That stays within the signal's own 2.4 kHz.
- **Drive the radio as for the other speeds:** the ALC barely moving. The lower peaks are RFpix's doing; there's no need to push the radio harder.
- **When to use them:** when DD20 or DD60 pictures don't come through, or come through very grainy. On a good band the normal speeds give the same picture in half the time.
- **Only RFpix 0.9.0 or newer receives them.** Older RFpix doesn't recognize them and shows nothing.
- **Weak ones are found further down** (new in 0.9.1): when RFpix hears something like RF-Hybrid but can't yet tell its speed and start from the last 8 seconds, it looks back over the last 40. On RFpix's test bench that found DD20W and DD60W pictures 1 to 2 dB weaker than before, down to about where they can still be decoded (DD20W to about -7 or -8 dB, DD60W to about -9 dB, over 2.5 kHz, in steady noise). A picture that weak is found 20 to 45 seconds after it started, so *Receiving RF-Hybrid* shows later than for a strong one, but the picture still comes whole. It works with every RF-Hybrid sender: nothing changes in what's sent.

#### Uneven noise across the band (receiving)

Since 0.9.1, RFpix's RF-Hybrid receiver checks whether the noise is the same on every tone of the signal. When it clearly isn't (a birdie or someone's splatter on part of the band, or a receiver whose filter tilts the noise, as many do), it weighs each tone by its own noise, so the noisy tones count for less. On RFpix's test bench that brought 16 to 54 more pictures in 768 tries and a 0.4 to 1.4 dB cleaner picture in those cases; when the noise is even it changes nothing. It works with every speed and every RF-Hybrid sender: nothing changes in what's sent.

- **The picture is fitted to the speed's frame**, with **Fit the picture** (Fill the frame, or Whole picture), as for analog. Overlay templates (section 15) work too.
- **Your callsign and the picture's name go with it**, in the digital part: the receiving station sees who sent it.
- **Send my callsign in CW after the picture** is ticked to start with: half a second after the picture, your callsign in Morse code (750 Hz, 15 words per minute). That identifies your station in a way everyone can read.
- **It's for HF,** so there's no repeater time-out or lead-in. Use your normal digital transmit level (as for DRM): the radio's ALC barely moving.
- **Write RF-Hybrid on the waterfall before the picture** (new in 0.9.2, unticked to start with): a Video ID, "RF-Hybrid" written on everyone's waterfall just before the picture, so anyone watching (MMSSTV, EasyPal, an SDR) can see what the signal is. Only the mode: RFpix stations already get your callsign and the speed with the picture. It adds a few seconds, shown in the time box.
- **On the FT-991A, send it in plain USB:** untick **Switch the FT-991A to data mode while transmitting** (Settings > Radio). On 10 m in Dec 2026 its DATA-USB sent only the lower half of RF-Hybrid's band; plain USB sent all of it (see Troubleshooting, section 20).
- **Both stations on the same frequency** gives the best picture. RFpix finds RF-Hybrid with the radios up to about 400 Hz apart, but its three steady tones should sit on the waterfall's marks.
- **Tested on the air:** 6 m, Dec 4, 2026, KD9DD and W9BED: every picture came through complete, at quality 7 to 10 dB.
- **It's documented publicly,** as the FCC asks of a new digital mode: the full technical description is in [RF_HYBRID_SPEC.md](RF_HYBRID_SPEC.md), with a reference transmitter in Python.

Receiving it, and what the **Quality** and **Picture** boxes mean, is in section 9.

### 15. Overlay templates

A template draws text, boxes, circles, a logo or a border on your picture as it goes out: your callsign, a CQ card, or a reply with a signal report. Your original picture file is never changed. A template is measured as a share of the picture, so one template looks the same on a large digital picture and a small analog one.

#### Choosing a template

**The quickest way:** beside the **Template…** button are **None** and your **five favorites** (new in 0.9.0), shown by their short labels (hover over one for its full name). Click one to use it. Once you've made a QSL card, **QSL** comes last (see *QSL cards* below). Your favorites are the first five templates in the template window (see *Your own order* below).

To use any template:

1. On the **Send** tab, click **Template…**.
2. Each template is shown on your own picture. Click one to use it, or **No template** for none.
3. If the template has codes such as %to, boxes appear below the Template button: type the other station's callsign in **To**, their name in **Name**, the report in **RST**, and, for **Split**, the frequency you'll listen on in **Listening on** (14.236, say).
4. If any of the template's text is marked **Change on the Send tab** (in the editor), a box for it appears too, with its name (such as **Message**). Change the words before sending. What you type is remembered for next time; the **↺** button beside the box puts the template's own text back. The template itself isn't changed.
5. If the template shows a received picture (such as **Reply with their picture**), a **Received picture** button appears too, showing your newest received picture small with its sender's callsign and time. Click it to see the last 5 pictures received as thumbnails (each with its callsign, and its time, or its date if it isn't from today), and click the one you're replying to: its sender's callsign goes in the **To** box for you (you can still change it). **Older…** opens your Received folder to pick an earlier picture. Until you pick one, the newest stays chosen and each new picture takes over as it arrives.

The **As sent** picture shows the result. Templates are drawn again just before sending, so the date and time on them are the sending time.

**A template with no picture:** you don't need to open a picture first. Pick a template with no picture open and **As sent** shows it on a black background, ready to send: handy for a CQ card or a quick reply. It's sent under the template's name. Open a picture at any time and it takes the black background's place; pick **None** with no picture open and there's nothing to send.

#### Moving a template's boxes for this picture (new in 0.9.0)

When a box covers an important part of your picture, change it right on the **As sent** picture, for this picture only:

- **Click an item** of the template (a box, circle, text, logo or the received picture; not a border) to choose it: a dashed outline with a square at each corner appears.
- **Drag it** to move it, or **drag any corner square** to resize it from that corner. The picture is drawn again when you let go.
- **Right-click an item** and choose **Hide for this picture** to take it away; **Show the hidden items** (right-click again) brings them back.
- It lasts for **this picture only**: open another picture or pick another template, and the template's own layout is back. Sending the same picture again keeps your changes. The template itself is never changed (for that, use the editor, or **Save to template** below).

#### Changing and adding words for this picture (new in 0.9.1)

You don't need the editor to change a template's words or add a line, right on the **As sent** picture:

- **Double-click a text** (or right-click it and choose **Edit text…**). A box opens on the picture with its words, codes and all (for example *UR %rst*), so the codes still fill in. Press **Enter** (or click away) to put them on the picture, **Shift+Enter** for a new line, **Esc** to leave them as they were. A text marked **Change on the Send tab** changes its box there.
- **Right-click an empty spot** and choose **Add text here**: a new line, in the template's own text style, ready to type. Move and resize it like any other item. It works with **None** too, to put a quick line on any picture.
- **Right-click a text** for **Color**. A line you added has **Remove**; the template's own items have **Hide for this picture**.
- Like moving, it's for **this picture only**. To keep a change, right-click it and choose **Save to template** (just that item), or **Save all changes to template** (everything but hiding). RFpix asks once first. RFpix's own templates, and lines added with **None**, are kept in a new template of your own: **Save as new template…** asks for its name.

This works while **Zoom to full size** is off.

#### Your own order, favorites and hiding (new in 0.9.0)

The template window shows the templates in **your own order**, RFpix's included:

![The template window, in your own order](images/template-window.png)

*The template window: the first five (★) are the favorites on the Send tab, each with its short label after the name. ◀ ▶ and Hide are under each tile; New template…, Open templates folder and QSL Card Editor are at the bottom.*

- **Drag a tile** onto another's place to move it there, or use the **◀ ▶** arrows under it to move it one place at a time.
- **The first five are your favorites**, marked **★** with their short label: they're the buttons beside **Template…** on the Send tab.
- **Hide** under a tile takes it out of the list and the favorites (the next one moves up). Tick **Show hidden** at the bottom to see hidden ones again, and **Show** to bring one back.
- A new template of yours is added at the end; a renamed one keeps its place.

**A favorite's label** is up to 8 characters (CQ, RST, 73, Net CQ...). Set it in the template editor's **Short label** box, or right-click the favorite on the Send tab and choose **Rename…**. RFpix's own templates come with labels (Bar, CQ, Reply, Pic, Split, Frame, Date) that you can change the same way.

#### The templates that come with RFpix

| Template | What it draws |
| --- | --- |
| **Callsign bar** | A dark bar along the bottom with your callsign and the date. |
| **CQ SSTV net** | "CQ SSTV NET" across the top and "de" your callsign across the bottom. |
| **Reply** | "N0ABC de N0CALL" (their callsign and yours) along the bottom, and "RST 595" in a box at the top right. |
| **Reply with their picture** | The picture they sent you, small and framed at the top right, with "N0ABC de N0CALL" and "RST 595" along the bottom: send their picture back with your report. |
| **Split** | "CQ de N0CALL" across the top, and a dark bar along the bottom reading "Listening on 14.236": a CQ for working split (calling on one frequency, listening on another). The frequency comes from the **Listening on** box on the Send tab. |
| **Framed** | A white border, a blue bar fading to black with your callsign, and the date and UTC time. |
| **Date stamp** | The date and time in the bottom left corner. |

#### Fill-in codes

Text in a template can hold codes, filled in when the picture is sent:

| Code | Becomes |
| --- | --- |
| %me | Your callsign (Settings > Operator) |
| %qth | Your grid square (Settings > Operator) |
| %to | The other station's callsign (the To box) |
| %name | Their name (the Name box) |
| %rst | The signal report (the RST box) |
| %date | Today's date, such as Oct 22, 2026 |
| %time | The time, such as 21:30 |
| %utc | The time in UTC, such as 0230Z |
| %qsy | The frequency you'll listen on (the **Listening on** box), such as 14.236 |
| %freq | The frequency in MHz, such as 14.230 (new in 0.9.0): read from the radio when RFpix is connected to it, otherwise typed in the **Frequency** box |
| %band | The frequency's band, such as 20m |
| %mode | The mode it goes out in, such as Scottie 2, DRM, RF-FM+ FM 3 or RF-Hybrid DD60 |

A code left empty leaves no gap: "%to de %me" with no To callsign becomes "de N0CALL".

#### Making your own

In the template window, click **New template…** to start from a sample, or **Edit…** under one of yours. (RFpix's own templates offer **Copy and edit…**, so the originals stay as they are.)

![The template editor with a text item chosen](images/template-editor.png)

*A copy of Framed in the editor, on the analog-sized preview: the date and time text is chosen, with its dashed outline and a square at each corner to resize it from, and its settings (text, font, size) on the right.*

In the editor:

- Add items with **+ Text**, **+ Box**, **+ Circle**, **+ Logo** (a picture file, such as your club's logo), **+ Border** and **+ Received picture** (a box for a picture you received, chosen on the Send tab; it can have a frame round it). In the editor, a received-picture box shows as a gray "Received picture" placeholder.
- **A circle** is a round box: a color (or a fade between two), how solid it is, and a **Ring round it** if you like. For text in a circle, add a text item and move it **Up** over the circle. It stays round as you resize it; untick **Keep it round** to stretch it into an oval.
- **A received picture can be round:** tick **Round (cut to a circle)** and the picture fills a circle, its frame becoming a ring. **Keep it round** works as for a circle.
- Click an item to choose it, drag it to move it, and drag **any of its four corner squares** to resize it (new in 0.9.0: before, only the lower-right one, so an item against the right edge couldn't grow). Its settings (text, font, color, size, see-through) are on the right.
- **Up** and **Down** change which items are drawn on top; **Copy** and **Remove** do as they say.
- **Preview** switches between an analog-sized (320 × 256) and a digital-sized (1280 × 960) picture, to check it works for both.
- **Change on the Send tab** (for text, new in 0.9.0): tick it, and give its box a name (such as **Message**), to change the words on the Send tab before sending without editing the template.
- **Short label** (beside the name, new in 0.9.0): up to 8 characters, shown on its button on the Send tab when it's one of your five favorites.
- Give it a **Name** and click **Save** (or **Save as new** to keep the old one too). **Delete** removes it, after a second click to be sure.

Templates are kept as files in **Documents\RFpix\Templates**, logos included, so you can copy them to another computer or share them with the net. **Open templates folder** in the template window opens it.

#### QSL cards (new in 0.9.0)

A QSL card is sent as the last picture of a QSO, filled in with the contact: their call, the time (UTC), frequency, band, mode and report. You can have up to **four**.

**The card and the log are filled from one place** (new in 0.9.1): the contact you type on the Send tab's QSL details, or in **Log QSO**, kept in step. A QSO usually goes like this: they call CQ, you answer with their report, they reply with yours, and you send your card; or you call CQ, they reply with your report, and you send them theirs in a picture or put it straight on the card (one picture fewer).

**Making one:** in the template window, click **QSL Card Editor** (at the bottom, beside **Open templates folder**). Your cards are shown filled in with a made-up contact. Click **New card…**, or **Edit…** under one, and the template editor opens in its QSL mode:

- **The card is 1280 × 992**, the shape of PD 120 and DD60. Every mode's frame is close to that shape, so a card is never stretched: in a fixed mode it's filled to the frame and trimmed, centered, by at most about 3% (the sides for Martin, Scottie and PD 50/90; the top and bottom for Robot, DD20 and B/W). **Keep text inside the dashed orange line** and it shows in every mode. **Preview** shows the card at its own size or as a 320 × 256 analog frame.
- **Card background:** **Background picture…** (any picture; it's kept in the card), or **Plain color**. A picture of another shape covers the card and its overhang is trimmed: **Zoom** in if you like, and turn on **Move the background** to drag the picture into place (dragging then moves the picture, not the items).
- **A new card starts like a paper QSL card:** "73!", your call, **Confirming QSO with:** their call, a table of **Date**, **UTC**, **MHz**, **Mode** and **RST** (the report you sent), and "Pls QSL Tnx", black on white. Change it as you like, as for any template.
- **The log items** (new in 0.9.1) are filled in from the contact, and are **locked**: you can move, resize and style them, change the words before them and the table's headings (**MHz** or **Freq**, **RST** or **UR RST**), and tick which of the table's columns show (Date, UTC, MHz, Band, Mode, RST sent, RST received, Name, Grid), but not their values. They are the **QSO table**, **QSO with** (their call), **Their name**, **RST received**, **Their grid** and **Comment**; the last four start switched off. A log item can't be removed: untick **Show it on the card** instead. Everything still goes in the log either way. The table's letters are as big as its boxes allow, so make it big enough to read in a 320 × 256 analog frame (**Preview** shows one).
- Your own items go on top, as before (logos, a picture, more text). The codes **%to %name %rst %date %utc %freq %band %mode** still fill in, so cards made in 0.9.0 keep working: they get the log items switched off, and look the same until you switch them on.
- **Save** keeps it in **Documents\RFpix\Templates\QSL cards**.

![The QSL card editor](images/qsl-editor.png)

*The QSL card editor with the card 0.9.0 started you with, on a plain color: the dashed orange line is the safe area, and the card's background (a picture, or its color) is set at the top right. The RST line is chosen, with a square at each corner.*

In the QSL cards window, **★** marks the card the Send tab sends; **Send this one** makes another the one. **Delete** removes a card, after a second click.

**Sending one:** once you have a card, **QSL** is the last choice beside **Template…** on the Send tab. Click it and the card takes the picture's place (the picture you opened is set aside, and comes back when you pick anything else). The QSL details show: **Call**, **Name**, **RST sent**, **RST rcvd**, **Their grid**, **Comment** and the **Frequency**, with the time the card will show. The card is filled in from them as you type, with the time it goes out (UTC) and the mode you're sending in. The call is filled in from the first picture received when there's no contact yet, and **RST sent** with a suggested report (see *The suggested report* in section 18). Right-click **QSL** to choose another card, or to open the QSL Card Editor.

![The Send tab with QSL picked](images/send-qsl.png)

*QSL picked in RF-Hybrid DD90 (in 0.9.0, before the QSL details): the card takes the picture's place (the photo opened stays on the left), filled in from the To, Name and RST boxes, the frequency (14.233 MHz, 20m) and the mode.*

- **The frequency:** a **Frequency (MHz)** box appears, filled in from the radio when RFpix is connected to it. If RFpix can't read it, type it: the card isn't sent without one. The band shows beside it.
- **After the card goes out, Log QSO opens**, filled in with the same contact, so the log matches the card. Check it and click **Log**, or **Close** to log it later. **Log** clears the contact for the next station (a net or round table); the frequency and mode stay.

## Part 4: Gallery, website and logging

### 16. The Gallery

The **Gallery** page shows every picture you've received and sent, newest first, grouped by day.

![The Gallery, Received tab, with Digital and Analog side by side (before RF-Hybrid had its own list)](images/gallery.png)

*The Received tab: digital pictures on the left, analog beside them, each grouped by day. Since 0.9.2 RF-Hybrid has a third list, on the right.*

- **Received** shows digital pictures (DRM and RF-FM+) on the left, analog SSTV pictures in the middle and RF-Hybrid pictures on the right (its own list since 0.9.2), each with its own count and scroll bar.
- **Sent** shows the pictures you've sent, each marked **Digital**, **Analog** or **RF-Hybrid** beside its time.
- **Find** narrows the list to pictures whose callsign or name contains what you type.
- **Open folder** opens the folder the pictures are in. The line under the tabs says where that is.
- **Change folder…** keeps your pictures somewhere else (see below).

The newest 300 pictures are shown; type in **Find** to reach older ones.

#### Keeping your pictures somewhere else

Received and sent pictures are kept in **Documents\RFpix** to start with, in its Received and Sent folders. To keep them somewhere else (a bigger drive, or a folder that's backed up), click **Change folder…** and choose the new folder. Received and Sent go inside it.

If you already have pictures, RFpix asks what to do with them:

- **Move my pictures there:** your pictures move to the new folder, with what RFpix knows about each one (who sent it, the signal, BSR). RFpix copies them all first and checks each copy, and only then removes the old ones, so if anything goes wrong nothing is lost. A picture with the same name as one already there gets "(2)" added to its name.
- **Start empty there:** new pictures go to the new folder; your earlier ones stay where they were, and no longer show in the Gallery.
- **Cancel:** nothing changes.

Recordings, templates and test results stay in Documents\RFpix.

#### A picture's details

Click a picture to see it larger on the right, with what's known about it: who it's **From**, when it was **Received** (or **Sent**), its size and format, the settings it was **Sent as**, the **Signal** quality, and whether missing pieces were filled in (BSR) or repaired (Reed-Solomon).

- **Double-click** the picture to open it full size in your picture viewer.
- **Send this picture** opens it on the Send tab, ready to fit and send: handy for passing a picture on.
- **Show in folder** opens its folder with the file selected.
- **Delete** moves it to the Recycle Bin (the Trash on the Mac and Linux), after a second click to be sure.

### 17. Putting pictures on your website

RFpix can keep your website showing the latest pictures you've received. It works in two steps, both on **Settings > FTP server**: RFpix saves a JPEG copy of each picture in a folder, and then uploads new pictures from that folder to your web server. It uploads them the same way as the SSTV Auto Uploader, so a website set up for that needs no change.

![Settings, FTP server tab (your server's address and user name go in the empty boxes)](images/settings-ftp.png)

*Settings, FTP server tab, before anything is filled in.*

#### Setting it up

1. **Copies for the website:** tick **Save a JPEG copy of each picture received**. Under **Write on the copy**, tick what goes in each copy's lower left corner (see [What's written on each copy](#whats-written-on-each-copy)). Tick **Copy the pictures I send too** if your site should show those as well.
2. **Folder:** where the copies go (C:\FTPIMAGE to start with). Digital, analog and RF-Hybrid copies are kept apart, in its **Digital**, **Analog** and **RF-Hybrid** folders.
3. **Upload:** tick **Upload new pictures from that folder to my website**. Below it, **Upload analog pictures found without their VIS code, when at least … of the picture arrived** decides what happens to analog pictures that RFpix found partway through (you started listening late, or the VIS code was lost in noise): untick it to never upload them, or choose how much must have arrived (25%, 50%, 75% or 100%). Pictures that came with their VIS code are always uploaded. (Whether they're kept in the Gallery is a separate setting, on **Settings > Misc**.)
4. **Server:** choose the **Connection** (FTP, FTPS or SFTP, as your web host says), and type the **Server address**, **Port** (21 for FTP and FTPS, 22 for SFTP), **User name** and **Password**. The password is kept encrypted, for your Windows account only.
5. **Folder on the server** for digital, analog and RF-Hybrid pictures: where on the site each kind goes. Leave one blank for the folder you log in to. Or tick **Upload all pictures to one folder** and fill in just one (new in 0.9.2).
6. **On the website:** **Pictures shown Digital**, **Analog** and **RF-Hybrid** say how many of each the site keeps (for example 3 digital, because they're bigger, and 12 analog). With **Upload all pictures to one folder**, one **Pictures shown All** counts them all. The file names are **image1.jpg**, **image2.jpg** and so on, unless you change **File name**.

**RF-Hybrid's own folder** (new in 0.9.2): RF-Hybrid pictures used to go up with the analog ones. Updating keeps it that way: the RF-Hybrid folder and number start as the analog ones, so your site doesn't change until you change them. Kinds given the same server folder share one numbering: image1 is the newest of any of them, and the largest **Pictures shown** set for them counts.
7. Click **Save**. Nothing changes until you do.
8. Click **Test the connection**: RFpix logs in and says what it finds in each server folder.

**The server is remembered the first time** (FTPS and SFTP, since 0.8.2). Both are encrypted, so your password and pictures can't be read on the way. The first time RFpix connects, it also remembers the server's identity: its certificate (FTPS) or host key (SFTP). After that, if a different one ever shows up, RFpix stops **before sending your password** and says so, in case something is posing as your server. Hosts do renew certificates: a new one that the computer trusts for the server's name is accepted and remembered by itself. If your host changes it any other way (a move to a new server, say), click **Forget the remembered server** on the FTP server tab, then test again. Plain FTP has nothing to check, and no encryption: use FTPS or SFTP if your host offers them.

#### What's written on each copy

| Box | What's written |
| --- | --- |
| **Date and time** | When the picture was received or sent, as MMSSTV writes it: DEC-26-2026 2204 (this computer's clock). Ticked to start with. |
| **Band**, **Frequency** | For example 20m and 14.230 MHz, from the radio. Both are left off when RFpix doesn't know the frequency: no radio connected, a recording being played, or **This PC's sound** (a KiwiSDR in the browser, say). |
| **Mode** | The picture's mode: the analog mode (Scottie 1, PD120), DRM, RF-FM+ or RF-Hybrid. |
| **Your notes** | Whatever you type, after the rest. |

What doesn't fit across the picture goes on a second line. Anything still too long for that is cut off, so keep your notes short for the small analog modes. Click **Save** to make a change count.

#### How it works

Each time a new picture arrives in the Digital, Analog or RF-Hybrid folder:

1. RFpix waits until the file has stopped changing for a few seconds (**Wait until a file stops changing**), in case it's still being written.
2. It uploads the file under a temporary name and checks the server got all of it, so a failed upload never spoils the pictures already on the site.
3. It moves the pictures on the site up one: the oldest (image12.jpg, say) is deleted, image11.jpg becomes image12.jpg, and so on, and the new picture becomes **image1.jpg**. So image1 is always the newest.
4. It moves the file into the folder's **Archives** folder, named by its date and time.

If the server can't be reached, RFpix tries again 30 seconds later. The **Upload log** at the bottom of the tab says what happened to each picture.

#### Tips

- **MMSSTV too:** if MMSSTV saves copies for your site, point it at the **Analog** folder inside RFpix's copies folder; RFpix uploads those as well.
- **Don't run two uploaders:** if you used the SSTV Auto Uploader before, close it, or point it at a different folder. Two programs renaming the same pictures would get in each other's way.
- **Your website's page** just shows image1.jpg to image12.jpg (or however many you chose) from each server folder.

### 18. Logging contacts

When you've worked a station, click **Log QSO** at the top of the TX/RX page (beside **Pop out Receive**), the way you would in WSJT-X. It opens by itself after a QSL card goes out. A **Log QSO** window opens, already filled in with **the contact**: the same values as the Send tab's QSL details (new in 0.9.1). What you type in either shows in the other, and on the card, as you type.

| Box | Filled in from |
| --- | --- |
| **Call**, **Name** | The contact: the Send tab's **To** (or **Call**) and **Name**. With no contact yet, the first picture received with a known sender makes one. |
| **Start (UTC)** | The contact's first picture: the first one sent with their call in **To**, or received from them. |
| **End (UTC)** | When the QSL card went out (or now). |
| **Frequency (MHz)** | The radio's frequency, if RFpix is connected to it (or the card's). The band is shown beside it. |
| **Mode** | SSTV. |
| **RST sent**, **RST received**, **Their grid** | The contact (the Send tab's QSL details). |
| **Comment** | The contact's comment; if it's empty, their picture's mode (such as *Scottie 2*), *RF-Hybrid*, or *HamDRM*. |

Check or change any box, then click **Log**, or **Close** to keep what you typed and log it later. **Log** clears the contact (call, name, reports, grid, comment) for the next station; the frequency and mode stay. The contact goes to two places:

- **Your logging program**, on the same computer, the way WSJT-X sends contacts. Set it up once on **Settings > Logging** (on to start with: address 127.0.0.1, port 2237, the port WSJT-X uses). If no logging program is listening, nothing goes wrong.
- **RFpix's own log file**, *Documents\RFpix\RFpix contacts.adi*, in ADIF, the format every logging program can import. **Clear log file** on **Settings > Logging** empties it (it asks first); your logging program keeps its own copy of what was sent to it.

A note at the top of the TX/RX page says where the contact went.

#### The suggested report (new in 0.9.1)

When a picture comes in from the contact's call, RFpix suggests the report to send them, from how it came through: in the **RST** (or **RST sent**) box if that's empty, or beside it (**↺ 595 P4**) to click. It's only a suggestion: change it as you like. **Settings > Logging** chooses its form:

- **RSV** (595): **R**eadability 1-5, **S**ignal 1-9, **V**ideo (picture) 1-5, SSTV's long-standing report.
- **P** (P4): the picture alone, P1 to P5 (P5 perfect), often used for digital pictures.
- **Both** (595 P4), to start with.

HamDRM and RF-FM+ pictures arrive whole and perfect (P5), their signal from the Quality figure. RF-Hybrid's comes from its estimate (as the tests' *about P3*). Analog pictures are judged from the signal (how far the tones stood above the noise, and how much of the picture came), so their suggestion is rougher; tell us how it compares with the reports you'd give.

#### Setting up HRD Logbook

In HRD Logbook, open **QSO Forwarding**. Under **UDP Receive**, tick the boxes, set the port to **2237** (the same as **Settings > Logging** in RFpix), and pick the log to receive into. Contacts you log in RFpix then appear in HRD Logbook as they do from WSJT-X. If you also use JTAlert, don't have it forward to the same log, or contacts may arrive twice.

Other logging programs that accept contacts from WSJT-X the same way (ADIF over UDP) work too: set **Settings > Logging** to the address and port they listen on.

## Part 5: Testing and help

### 19. The Beta Testing page

The **Beta Testing** page sends seventeen fixed test transmissions. Each sends its own picture with fixed settings, and the picture says what they are, so whoever receives it knows exactly what was sent and can report which tests came through. They're the quickest way to find which settings work on a path or a repeater.

#### Sending a test

1. Pick a test from the list. Its picture is shown beside the list.
2. Set the **Transmit level** (it's the same slider as on the Send tab).
3. Click **Send**. **Stop** ends it early, and always releases the radio. **Save as sound file…** saves it as a WAV file instead.

To identify after every test, tick **Send my callsign in CW after the test** (above **Send**; new in 0.9.0). Half a second after each test ends, whatever its mode, RFpix sends your callsign in Morse code at the same tone and speed as the **CW** button. It's separate from the Send tab's boxes of the same name, and starts unticked.

| Test | Settings | What it tests |
| --- | --- | --- |
| 1 | Mode B, 2.5 kHz, 4-QAM, long, high | The toughest: try this first |
| 2 | Mode B, 2.5 kHz, 16-QAM, long, high | The usual net setting |
| 4 | Mode B, 2.5 kHz, 64-QAM, long, high | Fastest; needs a very clean signal |
| 5 | Mode A, 2.5 kHz, 16-QAM, long, high | Mode A, for steady paths |
| 6 | Mode E, 2.5 kHz, 16-QAM, long, high | Mode E, for fast-changing paths |
| 10 | Mode B, 2.5 kHz, 16-QAM, long, high, RS2 | Test 2 with Reed-Solomon: rebuilds up to a quarter missing |
| 11 | Mode B, 2.5 kHz, 16-QAM, long, high, Fountain 20% | Test 2 with the fountain code: the quickest |
| 12 | Mode B, 2.5 kHz, 16-QAM, long, high, Fountain 50% | The everyday fountain code: compare it with test 10 |
| 13 | Mode B, 2.5 kHz, 16-QAM, long, high, Fountain 75% | The fountain code for bad conditions |
| 14 | RF-FM+ FM 2, Fountain 20% | RF-FM+: tough |
| 15 | RF-FM+ FM 3, Fountain 20% | RF-FM+: the usual speed, as tough as test 11 at twice the speed |
| 16 | RF-FM+ FM 4, Fountain 20% | RF-FM+: fast, needs a fair signal |
| 17 | RF-FM+ FM 5, Fountain 20% | RF-FM+: fast, strong signal, level a little hot |
| 18 | RF-Hybrid DD20 (320 × 240, 20 s) | RF-Hybrid: the quickest |
| 19 | RF-Hybrid DD60 (640 × 496, 60 s) | RF-Hybrid: the everyday speed |
| 20 | RF-Hybrid DD90 (800 × 616, 90 s) | RF-Hybrid: the sharpest |
| 21 | RF-FM+ FM 6, Fountain 20% | RF-FM+: the fastest, very clean signal only (Quality near 30 dB) |
| 22 | RF-Hybrid DD20W (320 × 240, 40 s) | RF-Hybrid weak-path: for the weakest band |
| 23 | RF-Hybrid DD60W (640 × 496, 2:00) | RF-Hybrid weak-path: for a weak band |

Tests 11 to 13 can only be received by RFpix, tests 14 to 17 and 21 only by RFpix 0.7.1 or newer (they're for FM radios: simplex or a repeater), tests 18 to 20 only by RFpix 0.8.0 or newer, and tests 22 and 23 only by RFpix 0.9.0 or newer (for HF). The receiving station must be listening for the test's mode: **DRM** for tests 1 to 13, **RF-FM+** for 14 to 17 and 21, **RF-Hybrid** for 18 to 20, 22 and 23. Tests 3, 7, 8 and 9 have been retired, and their numbers aren't used again.

#### Receiving a test

Listen on the Receive tab, with the test's mode picked. When a test ends, RFpix shows how it came through, for example **"Test 2 from N0CALL: perfect · quality 24 dB (needs about 11) · at 19:13"**, or how many of its pieces arrived. An RF-Hybrid test is scored against RFpix's own copy of its picture, for example **"Test 18 from N0CALL: picture, 20.1 dB PSNR (about P1), first shown at 36% · quality 7 dB"** (the P report is an estimate from the PSNR, made for photos: the tests' sharp bars and text score a little lower for the same look). Every test received is added to **Documents\RFpix\Test results.csv**, which opens in Excel (**Open test results** on the Receive tab). Email that file to **RFpix.KD9DD@gmail.com** so the tests' results can be compared.

### 20. Troubleshooting

RFpix says what went wrong in plain words, in orange, near what you were doing. This section lists those messages and the most common problems, grouped by what you were trying to do.

**To clear an error,** click the small **OK** beside it (new in 0.9.4). It stays in RFpix's log. An error about sending also goes by itself when the next transmission starts. A note about something still to put right, such as a sound device that isn't connected or a grid square typed wrong, has no OK: it goes when that's fixed.

![The Help page: the Manual tab, with the search box and contents on the left, the text size buttons above the manual, and the Quick start on the right](images/help-page.png)

**The Help page** (in the list on the left) has two tabs. **Manual** is this whole manual, pictures and all, from the copy that comes with RFpix, so it's there without the internet and matches the version you have. It shows the [Quick start](#quick-start) the first time, then opens where you left it. Pick a section from the contents on the left, or type in **Search the manual** to list every place a word appears and click one to go there. A link in the manual goes to that part of it, and the buttons at the bottom of a section go to the ones either side. **Hard to read?** Click **A+** for larger text and pictures, up to three times the usual size, or **A−** for smaller; click the percentage between them to go back to 100%. Ctrl with **+**, **−** or **0** does the same (Command on a Mac), as does Ctrl with the mouse wheel over the manual. **The manual online** opens it on GitHub in your web browser.

**Logs and updates** has RFpix's version with **Check for new versions now**, the log buttons (below), and **Your files**: where RFpix keeps pictures, recordings, test results, logs and settings, each with an **Open** button.

#### Getting help: the log

RFpix keeps a log of what it does, always: the computer (its system, processor and memory), the settings that matter (the radio, its COM port and baud rate, the sound devices), the radio connecting and keying, with the radio's own replies while connecting and just before any radio error, the sound devices starting and stopping, pictures sent and received, website uploads, and every message RFpix shows in orange. If RFpix closes because of an error, the details are the log's last lines.

When something goes wrong and you'd like help, open the **Help** page, then **Logs and updates**, and click **Save log for help**. RFpix puts its logs into one zip file on your desktop (named like *RFpix log 2026-10-30 2155.zip*) and opens the folder. Attach that file to an email to whoever is helping you.

- The log never holds a password, or the FTP server's user name.
- There's one log for each time RFpix runs, and the last 10 are kept, so the one from a run that went wrong is still there after you restart. Each stops growing at about 5 MB.

#### Receiving

| What you see | What to do |
| --- | --- |
| *Pick the radio's sound input in Settings (Radio tab) first.* | Choose the radio's sound input at the bottom of **Settings > Radio**. |
| *The sound input chosen in Settings (Radio tab) isn't connected.* | Switch on or plug in the radio, then click **Refresh** beside the device list. |
| *Windows is blocking access to recording devices.* | In Windows, open **Settings > Privacy & security > Microphone** and turn on both **Microphone access** and **Let desktop apps access your microphone**. Then click **Start listening** again. |
| *Another program has taken over this sound device.* | Close other radio or sound programs (WSJT-X, fldigi, MMSSTV and so on) and try again. |
| *The sound device disappeared.* | The radio may have been switched off or its USB cable unplugged. Check it, then click **Refresh**. |
| *Windows refused the sound format for this device.* | In Windows **Sound settings**, open the radio's device, then its properties, and set the default format to **16 bit, 48000 Hz**. |
| Nothing decodes in analog or RF-Hybrid, though another program decodes the same signal, and the log says the sound comes at 44100 Hz | Before 0.9.3, RFpix's analog, RF-FM+ and RF-Hybrid receivers worked only with the radio's sound at 48000 Hz, and said nothing at 44100 (seen Dec 19, 2026, with a SignaLink set to 44100 in Windows). Set the device's default format to **16 bit, 48000 Hz** as above, or update: since 0.9.3, RFpix converts sound at any rate to 48000 Hz itself, and the log says so (*The sound comes at 44100 Hz: RFpix converts it to 48000 Hz*). |
| An RF-Hybrid picture is on the waterfall but never shows *Receiving RF-Hybrid* | Seen once (Dec 20, 2026): pictures sent minutes apart weren't found until RFpix was restarted. Since 0.9.3 the log says how each search went (how soon a picture was found, searches that ran long, something like RF-Hybrid heard whose start couldn't be found), and a search that takes over a minute is given up on so RFpix keeps looking. If it happens, click **Record** on the Receive tab before the next picture, then **Save log for help**, and send the recording and the log. |
| The **Level** bar is orange | The radio's sound is too loud: move the **Receive level** slider left until the bar is no longer orange while a picture comes in (see [Setting the receive level](#setting-the-receive-level)). |
| The **Level** bar is yellow while a picture comes in | The radio's sound is too quiet, and pictures may not decode: move the **Receive level** slider right, or turn up the radio's USB audio output level in its menu (see [Setting the receive level](#setting-the-receive-level)). |
| A signal shows on the waterfall but nothing decodes | Check the radio is on USB (on HF) with a filter at least 2.5 kHz wide, and that the signal sits on its marks (for DRM, its three bright lines). If the **Quality** box is red, the signal is too weak for those settings; wait for the end and use **Ask for them (BSR)**. |
| Your FM transmissions don't open the repeater when RFpix switches the radio to data mode, but do in plain FM | In data mode (DATA-FM, FM-D) the radio may not send the repeater's access tone (CTCSS): some radios keep the tone setting for each mode. Put the radio in data mode by hand and set the tone there, or untick **Switch to data mode while transmitting** (Settings > Radio) and send in plain FM, with the radio taking its sound from USB (on the FT-991A, menus 074 and 077 set to REAR and USB). Seen on N9UE's FT-991A, Nov 27, 2026. |
| Pictures through an FM repeater lose pieces even with a strong signal | Two things to check. **The treble:** if the sending station's radio is in data mode, its sound goes out without FM's treble boost; RFpix 0.7.0 and later adds it (**In FM data mode, add the treble boost** on the Radio tab, on to start with), but other programs don't. **The repeater's tone:** many radios pass the repeater's sub-audible tone (CTCSS) out with the received sound. RFpix 0.7.0 and later finds that tone and removes it by itself, so nothing needs setting; older versions could lose many pieces to it. |
| An analog picture stops partway, or a picture you expected isn't received at all | RFpix decodes only the mode picked under **Listening for** (the same choice as **Send as** on the Send tab): pick **Analog SSTV** for analog pictures, **DRM** for HamDRM, **RF-FM+** for RF-FM+ (RFpix FM), **RF-Hybrid** for RF-Hybrid. An analog picture whose signal faded keeps being drawn on its timing, and is kept as far as its signal could be heard. |
| RF-Hybrid is found (*Receiving RF-Hybrid*), but no picture comes, or only a very grainy one | The signal is too weak, or part of it is missing. Its **Quality** box: about 0 dB gives a grainy picture, below that nothing. Check the sending station sends RF-Hybrid's whole band, 330 to 2670 Hz, on frequency (its three steady lines on the waterfall's marks): an FT-991A in DATA-USB may not (see Sending, below). Then more power or a better band opening helps. |
| Analog pictures come out slanted | Check **Analog auto slant** is ticked on the Receive tab (under the picture, with **Analog SSTV** picked): it straightens pictures from a sending station whose sound card is a little off. If it's unticked, or yours slant anyway, your own sound card's clock may be off: run **Sound-card calibration** on the Radio tab, under the sound devices (section 3, step 6). |
| *Couldn't add a test to the test log. Is the file open in Excel?* | Close Test results.csv in Excel; RFpix can't add to it while it's open. |
| *No sound has come from the radio yet.* (after clicking Record) | Wait a moment after **Start listening**, then click **Record** again. |

#### Sending

| What you see | What to do |
| --- | --- |
| *Set your callsign in Settings (Operator tab) first.* | Type your callsign on **Settings > Operator**. RFpix won't transmit without it. |
| *Pick the radio's sound output in Settings (Radio tab) first.* or *The sound output chosen isn't connected.* | Choose the radio's sound output at the bottom of **Settings > Radio**; switch on or plug in the radio and click **Refresh**. |
| *The network output needs RFpix to key the remote radio* | On the **Radio** page, pick **Shared through rigctld** with the remote computer's address, keyed by CAT. |
| *The radio won't un-key: it may still be transmitting* | RFpix told the radio to stop transmitting and got no answer (a network link down, or a cable out). It stays connected and tries again every 2 seconds. Un-key the radio by hand (its MOX or PTT, or switch it off). To disconnect anyway, click **Disconnect** again. |
| *Couldn't key the transmitter: the radio didn't answer* | The key command may have arrived even so, so RFpix un-keys the radio to be safe, and keeps trying until it answers. Check the radio really is receiving. |
| *Couldn't reach …* or *… didn't answer* (the network output) | Check the remote program is running, the whole address (including the part after the port, such as `/api/txaudio`), and that Tailscale (or your network) is connected on both computers. **Test** in **Settings > Radio** tries again. |
| *The remote station refused the sound: wrong password* | Type the password again under the **Send** list and click **Test**. After 5 wrong tries, the remote program waits a minute. |
| *RFpix is already transmitting.* | Only one transmission at a time: wait for it to finish, or click **Stop**. |
| The time box is red and says it's over the repeater's time-out | Pick a shorter **Transmit time** (or a shorter analog mode), or check the **Repeater time-out** setting. |
| No **Repeater time-out** or **Lead-in** on the Send tab | They show for RF-FM+. For DRM and analog, tick **Show the repeater time-out and lead-in for DRM and Analog SSTV** on **Settings > Operator**. RF-Hybrid, for HF, has none. |
| Log QSO says the contact was sent, but it isn't in HRD Logbook | In HRD Logbook's **QSO Forwarding**, check **UDP Receive** is ticked with port **2237**, the same as **Settings > Logging**, and that the log chosen to receive into is the one you're looking at. The contact is in RFpix's own log file either way, to import later. |
| The radio doesn't key | Click **Test PTT** on the Radio tab. With VOX, check VOX is on in the radio and its level is high enough for RFpix's sound to trip it. |
| The radio keys, but your pictures go out weak, distorted or silent (FT-991A) | When keyed by CAT, the FT-991A sends the sound its menus choose for the mode it's in. Set the pair for your mode to **REAR** and **USB**: data modes **070** and **072**; FM **074** and **077**; USB and LSB **106** and **109** (see section 3, step 2). The port menus start out on DATA (the rear 6-pin jack), which sends no sound from RFpix. Tick **Switch the FT-991A to data mode while transmitting** on **Settings > Radio** (DATA-FM is known to work). If it still won't, use the radio's **Data VOX**: menu **142 VOX SELECT** set to **DATA**, **VOX** on in the **F** menu, and **VOX** under **Transmit keying (PTT)** (section 3, step 3). With other radios, check the radio takes its transmit sound from the USB cable (its data or USB input) rather than the microphone. |
| On SSB, pictures come out green or don't decode, and the signal sits below the waterfall's marks (FM works) | The two stations are off frequency from each other: on SSB, every few hundred Hz between them moves the whole picture down (or up) the waterfall by the same amount. Check, on both radios: the **same dial frequency**; **USB**, never LSB (SSTV is always sent on USB, on every band); the **Clarifier** (CLAR/RIT) **off**. On the FT-991A, set menu **059** to **DIRECT FREQ** (although it's listed with the CW settings, it moves the data modes too), and leave **062 DATA MODE** on **PSK** and **065 OTHER SHIFT** on **0**, their factory settings (found by KD9DD, Nov 20, 2026). With 062 on OTHERS and 065 at 0, the radio's receive filter sits low and the waterfall stops at about 1500 Hz. To test, tune slowly while the other station sends until an analog picture sits between the marks (its lowest tone on 1200 Hz); how far you had to tune is the offset. |
| On SSB, the other station gets only part of your signal from an FT-991A: the tones above about 1500 Hz missing, or the whole signal a few hundred Hz low (seen with RF-Hybrid on 10 m) | In **DATA-USB** the FT-991A uses its data-mode filter and shift, and with some menu settings it sends only the lower part of the band, or sends it off frequency: on Dec 3, 2026 KD9DD's RF-Hybrid pictures on 10 m arrived with nothing above about 1600 Hz, and on Nov 29 his DATA-USB transmissions on 70 cm arrived about 300 Hz low. The simple fix: send in plain **USB**. Untick **Switch the FT-991A to data mode while transmitting** (Settings > Radio), set menus **106** and **109** to **REAR** and **USB**, and since plain USB uses the voice settings, turn the speech processor (**PROC**) and the mic EQ off and set the SSB transmit bandwidth (**SSB TX BPF** menu) to its widest, such as 100-2900 Hz (RF-Hybrid goes up to 2670 Hz, HamDRM about 2800). On 6 m on Dec 4 this sent the whole band, on frequency (KD9DD to W9BED). To keep DATA-USB, check its menus first: **062 DATA MODE** on **PSK**, **065 OTHER SHIFT** on **0** and **059** on **DIRECT FREQ** (see the row above). |
| The start of your pictures is lost on the repeater | Raise **Lead-in** so the repeater has time to open before the picture starts (for DRM or analog, first tick the repeater box on **Settings > Operator** so it shows). |
| Pictures don't decode at the other end, though their settings do | The transmit level is too high: lower the **Transmit level** until the radio's ALC barely moves. |
| *The transmit time limit was reached, so RFpix released the transmitter.* | A safety limit stopped a transmission that ran too long. If it happens again, please report it. |

#### The radio connection

| What you see | What to do |
| --- | --- |
| *...the radio didn't answer.* | Check the radio is switched on, the COM port is right, the baud rate matches the radio's menu, and (for an Icom) the CI-V address. On a FlexRadio, check it's SmartSDR CAT's **CAT** port, not its **PTT** port (a PTT port never answers: use **PTT port only** for it). |
| *...the COM port couldn't be opened (or written to).* or *...the COM port is in use by another program.* | Another program (WSJT-X, flrig, QSSTV) has the radio. Close it, or share the radio through rigctld, flrig or Ham Radio Deluxe (section 3, step 2). |
| *The IC-9700 stayed in FM: it didn't switch to FM-D.* | Check the CI-V address and baud rate, or untick data mode and switch it by hand. |
| *Couldn't connect to the radio: the network connection couldn't be opened, or was closed.* | For a radio reached over the network. Check the address and port, and that the program sharing the radio is running. On another computer, its firewall and the program's own list of allowed computers must let this one in: see [Sending to a radio on another computer](#sending-to-a-radio-on-another-computer). |
| *Couldn't reach Ham Radio Deluxe.* | Start HRD Rig Control and connect it to the radio first, then click **Connect** in RFpix. Check the address (usually localhost:7809). |
| *Ham Radio Deluxe isn't connected to a radio.* | Connect HRD to the radio first. |
| *Ham Radio Deluxe has no TX button for this radio.* | HRD can't key this radio for RFpix: choose **VOX** under Transmit keying. |
| *Lost contact with the radio.* | The cable was unplugged, the radio switched off, or the sharing program closed. Fix that, then click **Connect** again. |
| The frequency shows with **mode unknown**, or *The radio is in a mode RFpix can't use (C4FM, for one).* | The radio is in a mode RFpix can't read, such as C4FM on a Yaesu (or a memory channel saved as C4FM). RFpix stays connected. Switch the radio to FM or SSB, then send. |
| **Connect** seems to work, then goes back to **Connect** | The COM port opened, but the radio didn't answer: the message under the button says so. On an FT-991A, pick the port ending in **Enhanced COM Port**, not *Standard COM Port*, and check the baud rate matches the radio's menu 031 **CAT RATE**. If it still won't stay connected, click **Save log for help** (see [Getting help: the log](#getting-help-the-log)): the log shows what was sent to the radio and whether it answered. |
| A FlexRadio won't key, or *...the COM port couldn't be opened or written to.* on SmartSDR CAT's port | SmartSDR CAT's ports are virtual: with **Other radio**, set **Handshake** to **None** (RFpix also tries None by itself if the radio doesn't answer). Or key it the way MMSSTV does, with **PTT port only** on SmartSDR CAT's PTT port. See **A FlexRadio**, section 4. |
| *...the settings weren't valid for this radio model.* | The model connects over the network (FlexRadio 6xxx, SmartSDR Slice A to H): pick **Other radio over the network** and type its address (localhost:5002, or the radio's IP address), not a COM port. |
| *PTT port only: no frequency or mode to show* | As it should be: with **PTT port only**, RFpix just keys the radio. Type the frequency in **Log QSO** yourself. |

#### Website upload

| What you see | What to do |
| --- | --- |
| Nothing is uploaded | Check both **Save a JPEG copy of each picture received** and **Upload new pictures** are ticked, and that you clicked **Save**. The **Upload log** says what RFpix is doing. |
| *Couldn't upload ...: ... Trying again in 30 seconds.* | The server couldn't be reached or refused the login. Click **Test the connection** to check the address, user name and password. RFpix keeps trying by itself. |
| *... isn't the server RFpix remembered: its host key (or certificate) has changed ...* | FTPS and SFTP: the server isn't the one RFpix connected to the first time, so it stopped before sending your password (section 17). If your web host changed it (a new certificate, or a new server), click **Forget the remembered server** on **Settings > FTP server** and test again. If you don't know why, ask your host first. |
| *RFpix can't read its file of remembered servers ...* | FTPS and SFTP: RFpix couldn't check that the server is the same one as before, so it stopped before sending your password. Test again in a moment. If it keeps happening, the file is damaged: click **Forget the remembered server** on **Settings > FTP server** and test again (every remembered server is forgotten, and remembered afresh). |
| *The server has ... bytes of the ...; the pictures on the site are left as they were.* | The upload was cut short. RFpix tries again; nothing on the site was spoiled. |
| Pictures on the site are mixed up or missing | Make sure only one uploader is working on the folder (close the SSTV Auto Uploader). |

#### Installing

| What you see | What to do |
| --- | --- |
| *Windows protected your PC* | Click **More info**, then **Run anyway** (section 2). |
| Mac: the installer *"Not Opened"* | **System Settings > Privacy & Security**, then **Open Anyway** (section 2, On a Mac). |
| Linux: **Connect** can't open the port (*permission denied*) | Add yourself to the dialout group: `sudo usermod -aG dialout $USER`, then log out and back in (section 2, On Linux). |
| Linux: the AppImage doesn't start when double-clicked | Make it runnable first: **Properties > Permissions > Allow executing file as program**, or `chmod +x` it. |
| Linux: no sound devices are listed | RFpix uses the system's sound server (PipeWire or PulseAudio). Check sound works in the system settings, switch the radio on, then click **Refresh**. |

If something else goes wrong, click **Record** on the Receive tab before the next try: the recording (in Documents\RFpix\Recordings) shows exactly what your radio heard, and helps find the cause.

### 21. Glossary and file locations

#### Glossary

| Word | Meaning |
| --- | --- |
| **ALC** | Automatic level control: the radio's meter that shows when its audio input is overdriven. Set RFpix's transmit level so it barely moves. |
| **Analog SSTV** | Slow-scan television: a picture sent as one tone whose pitch follows the brightness, line by line. Modes include Martin, Scottie, Robot and PD. |
| **AVIF** | A modern picture format that looks better than JPEG at the same size. Only RFpix shows it. |
| **Bandwidth** | How wide a digital signal is: 2.2 or 2.5 kHz. |
| **BSR** | Bad segment report: a request for the pieces of a digital picture that didn't arrive, so only those are sent again. EasyPal, QSSTV and RFpix all use it. |
| **CAT** | Computer control of the radio over its cable (frequency, mode, PTT). |
| **CI-V** | Icom's own name for CAT; each Icom radio has a CI-V address (A2 for the IC-9700). |
| **Clock (ppm)** | How fast or slow a sound card runs, in parts per million. RFpix measures and corrects it. |
| **CW** | Morse code. |
| **Data mode** | A radio setting (USB-D, FM-D) that takes the transmit audio from the USB sound card and sets the audio for data. |
| **dB** | Decibels: a way of measuring loudness or signal quality. Each 6 dB is double (or half). |
| **DD20, DD60, DD90** | RF-Hybrid's three speeds, named for their seconds on the air: 320 × 240, 640 × 496 and 800 × 616 pictures (section 14). |
| **DD20W, DD60W** | RF-Hybrid's weak-path speeds (new in 0.9.0): DD20's and DD60's pictures in 40 seconds and 2 minutes, for weak or fading bands (section 14). |
| **FAC** | The part of a digital signal that carries its settings (mode, QAM, interleave and so on), so the receiver knows how to read the rest. "Settings read from 3 of 3 frames" counts these. |
| **FSK ID** | A short warble after an analog picture carrying the sender's callsign. MMSSTV, QSSTV and RFpix send and read it. |
| **FTP, FTPS, SFTP** | Ways of sending files to a web server: plain, with encryption, or over SSH. |
| **Grid square (QTH)** | Your Maidenhead locator, such as AA00aa: a short code for where you are. |
| **Hamlib** | The free radio-control library RFpix uses to talk to hundreds of radios. |
| **DRM, HamDRM** | Digital SSTV: the picture sent as a file, error-corrected, over a 2.5 kHz signal. EasyPal and QSSTV use it. RFpix's **DRM** mode (called Digital before 0.8.0). |
| **Interleave** | How the data is spread over time: Long rides out fades better than Short. |
| **JPEG 2000** | The picture format EasyPal sends; sharper than JPEG at the same size. |
| **Lead-in** | A short quiet after keying, before the picture, while a repeater opens. |
| **Mode (digital)** | A, B or E: how the digital signal is built. B is the usual choice; E suits fast-changing paths. |
| **Pilots** | Known tones inside a digital signal that receivers lock on to: in HamDRM, steady tones at 725, 1475 and 1850 Hz; in RF-Hybrid, steady tones at 328, 1500 and 2672 Hz and others in turn. |
| **Profile** | A saved set of send settings and transmit time, for DRM or RF-FM+. |
| **PSNR** | Peak signal-to-noise ratio: how close a received picture is to the one sent, in dB; higher is better. RFpix shows it for RF-Hybrid tests, with an estimated P report. |
| **Protection** | High or Low: how much error correction is added. |
| **PTT** | Push to talk: keying the transmitter. |
| **QAM** | 4, 16 or 64: how much data each part of the signal carries. Higher is faster but needs a cleaner signal. |
| **RF-FM+** | RFpix's own digital signal for FM radios, about twice as fast as HamDRM (called RFpix FM before 0.8.0). Only RFpix receives it. |
| **RF-Hybrid** | RFpix's own picture mode for HF, half digital and half analog: a weak signal gives a grainier picture rather than none. Only RFpix receives it. |
| **Reed-Solomon (RS)** | Extra repair data across a whole picture, so missing pieces can be rebuilt without asking (RS1 to RS4). |
| **rigctld, flrig** | Programs that control the radio and let others share it. |
| **Sync pulse** | The short 1200 Hz tone at the start of each analog line, which keeps the picture straight. |
| **Template** | Text, boxes, a logo or a border drawn on a picture as it goes out. |
| **Time-out** | The longest a repeater stays on the air for one transmission. |
| **VIS code** | The start code of an analog picture, which says its mode. |
| **VOX** | Voice-operated transmit: the radio keys itself when it hears sound. |
| **Waterfall** | A scrolling picture of the sounds the radio hears, low pitches on the left. |

#### File locations

| What | Where |
| --- | --- |
| Digital pictures received | Documents\RFpix\Received\Digital |
| Analog pictures received | Documents\RFpix\Received\Analog |
| RF-Hybrid pictures received | Documents\RFpix\Received\RF-Hybrid |
| Pictures sent | Documents\RFpix\Sent |
| Recordings | Documents\RFpix\Recordings |
| Templates | Documents\RFpix\Templates |
| Test results | Documents\RFpix\Test results.csv |
| What the Gallery knows about each picture | .RFpix gallery.json, a hidden file in each pictures folder |
| Copies for the website | C:\FTPIMAGE\Digital and C:\FTPIMAGE\Analog (or the folder you chose), with their Archives folders |
| Settings (radio, sound devices, callsign, profiles...) | %AppData%\RFpix\settings.json. To open the folder, press Windows key + R, type %AppData%\RFpix and press Enter. (Mac: ~/Library/Application Support/RFpix; Linux: ~/.config/RFpix.) |
| The website's server, remembered (FTPS and SFTP) | known servers.json, beside settings.json |
| Your contacts (Log QSO), in ADIF | Documents\RFpix\RFpix contacts.adi. **Open folder** on **Settings > Logging** opens it. |
| Log (one for each run, the last 10) | %AppData%\RFpix\Logs (Mac: ~/Library/Application Support/RFpix/Logs; Linux: ~/.config/RFpix/Logs). **Open log folder** on the **Help** page's **Logs and updates** tab opens it. |
| The program (installed) | The folder chosen when installing; normally your own programs folder (%LocalAppData%\Programs\RFpix). Mac: Applications. Linux: /opt/rfpix (from the .deb), or wherever you keep the AppImage. |
