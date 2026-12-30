# SDRLink — WebSDR ⇄ Transceiver (English manual)
Version française : [LISEZMOI.md](LISEZMOI.md)

SDRLink displays a WebSDR in its window and keeps it locked to your rig: turn the rig's VFO and the WebSDR follows; click in the WebSDR waterfall and the rig follows. The mode follows too (LSB/USB/CW/AM/FM).

## Starting

`dist\SDRLink.exe`: a single file, which can be copied anywhere (USB stick, another PC). No installation. Runs on Windows 10 and 11.

At startup, SDRLink checks the two Windows components it needs. If one is missing, it offers to download and install it:
- **Microsoft .NET Framework 4.6.2 or later**: supplied with Windows 10 and 11. Otherwise, SDRLink offers .NET Framework 4.8.
- **Microsoft Edge WebView2 Runtime**: used to display the WebSDRs. It is present on up-to-date Windows systems; otherwise, SDRLink offers the official Microsoft installer (about 2 MB).

If the download fails, the official Microsoft page opens in the browser.

On first launch, SDRLink places `WebView2Loader.dll` in `%LOCALAPPDATA%\SDRLink\runtime\`: Windows cannot load this file directly from the exe.

**Only one SDRLink at a time** (since 1.80): starting SDRLink again while it is already open brings its window to the front instead of opening a second one. Two SDRLink open together would fight over the radio, the ports (TCI server, virtual COM port) and the settings.

To rebuild after a change: `powershell -ExecutionPolicy Bypass -File build.ps1` (output in `dist\`).

### First start (since 1.73, reworked in 1.83)

At the very first start (no settings saved in `%APPDATA%\SDRLink`), SDRLink prepares itself, in a single step that cannot be skipped:

1. **Starting settings**: **dark** mode, black background (0A0A0A), light bluish background (D4E4F5) for light mode, **AI Neon** buttons and **Look > Resize keeping the proportions** ticked. Everything can then be changed as usual (Dark mode box, palette, Look).
2. **Starting favorite lists**: four lists, **"HF"**, List 2, List 3 and **"To sort"**.
   - **HF** holds 20 chosen and tried HF WebSDRs (Wessex, F5LFE, P0HER, Plougastel, Bordeaux, F4GFZ, Hack Green, F1JEK, F4JOY, F4KKF, SV1BTL…), each with a volume already set.
   - **To sort** is filled by the search (step 5).
3. **Station position**: SDRLink first asks Windows (location service, 10 seconds at most).
   - If Windows does not give it (location turned off), the **"SDRLink : votre position / your position"** window opens. Its texts are **in French and in English**, since the person's language is not known yet.
   - Type your **locator** (for example JN18du) or your **coordinates** (for example 48.85, 2.35), **or** choose your **country** in the list (about 70 countries, names in English and French). The country set in Windows is already chosen: often, clicking **OK** is enough.
   - Below the boxes, SDRLink shows what it understood (locator of the point used) and the **language** that will be used. **OK** stays greyed out as long as the position is not recognised. A typed locator or coordinates take priority over the country.
   - **The window is blocking**: always on top, in the **middle of the SDRLink window** (it follows it if you move or resize it), with no Cancel button and no close cross. A click or a key in SDRLink plays **a sound** and makes the window **flash** and come back to the front. SDRLink cannot be minimised while it is open.
   - **Only SDRLink's close cross** closes the program. Nothing is then saved as done: **at the next start, the position is asked again**.
4. **Language**: it follows the **chosen country** (France, Belgium, Switzerland, Luxembourg, Monaco, Andorra, Morocco, Algeria, Tunisia, Senegal, Ivory Coast and the French overseas territories: French; Germany and Austria: German; Spain, Mexico, Argentina and Chile: Spanish; Italy: Italian; Portugal and Brazil: Portuguese; and likewise for SDRLink's other languages). A country whose language is not translated gets **English**. With a typed locator or coordinates and no country chosen, it is the Windows language (English if SDRLink does not know it). If Windows gave the position (no window), it is the language of the country set in Windows. The language can then be changed at any time with the **Language** menu.
5. **Creating the list**: during the search, a **"Creating the WebSDR list, please wait…"** panel (in French and English, then in the chosen language) covers the page, so you know why SDRLink takes time to start (usually a few seconds to a minute). SDRLink reads the websdr.org, KiwiSDR and ReceiverBook directories and puts every WebSDR **within 2000 km** of the position, nearest first, in the **"To sort"** list (often several hundred in Europe). WebSDRs already in HF are not repeated there.
6. **Start**: no page opens before the end of the search. Then the panel goes away and SDRLink opens the **first WebSDR of the HF list**, with the HF list shown.

- **Without the Internet**, or if no directory answers, SDRLink still opens the first WebSDR of HF; the search is done again at the next start (the given position is kept, it is not asked again).
- The given position is also the starting point of **Find WebSDRs…** (distances).
- A **reset** of the WebSDRs, or a full reset (right-click Import/Export), runs this first start again.
- **Updates** never run the first start again: existing settings are kept as they are.

### On Windows 7 SP1 and 8.1 (untested)

SDRLink has only been tried on Windows 10 and 11. It should run on Windows 7 SP1 and 8.1, with these limits:
- **WebView2 stays at version 109**: Microsoft stopped it for these systems in January 2023, with no security updates. Some recent WebSDRs may not display correctly.
- **FreeDV auto cannot capture a single program's audio**: that needs Windows 10 version 2004 or later. Use a sound card or a virtual cable instead.
- **Windows 8.0 is not suitable**, because .NET 4.6.2 does not install on it: upgrade to 8.1 first, which is free.

Windows Update no longer supplies anything for Windows 7. Download each update from the [Microsoft Update Catalog](https://www.catalog.update.microsoft.com) instead: type the KB number in the search box, then pick the **x64** or **x86** version to match the "System type" shown in Computer > Properties. Install them in this order, restarting after each one:

1. **KB976932**, Service Pack 1: only if Properties does not already show "Service Pack 1".
2. **KB4490628**, the servicing stack update.
3. **KB4474419**, SHA-2 signing support: without it, .NET 4.8 and WebView2 refuse to install.
4. **KB2999226**, the Universal C Runtime, needed by the built-in decoders.
5. **KB3140245**, which makes TLS 1.2 the Windows default.
6. **.NET Framework 4.8**: get the **offline** installer from Microsoft's "Download .NET Framework 4.8" page.
7. **WebView2 Runtime**: Microsoft's "Evergreen Standalone" installer installs version 109.
8. Start **SDRLink.exe**: on startup, it checks .NET and WebView2 itself.

If an HTTPS site still refuses the connection (update check, WebSDR list), the root certificates may be too old. Open https://github.com once in Internet Explorer 11, which often downloads the missing ones.

### On Linux (Wine)

SDRLink also runs on Linux with [Wine](https://www.winehq.org/) (method contributed by Thibaut, tested with SDRLink 1.66, Wine 11.23, WebView2 148, Arch Linux):

1. Install Wine with your distribution's package manager; if it offers **Wine Mono** (.NET), accept.
2. In the SDRLink folder: `wine SDRLink.exe`, and accept the **WebView2** installation if it is offered.
3. Close SDRLink, then switch **WebView2 only** to Windows 7 mode (once):
   `wine reg add 'HKCU\Software\Wine\AppDefaults\msedgewebview2.exe' /v Version /t REG_SZ /d win7 /f`
4. Start SDRLink again.

Without step 3, the WebSDR area stays empty (WebView2 uses DirectComposition, which Wine does not have yet). The setting does not change the Windows version seen by SDRLink; a future WebView2 version may no longer accept it. To undo it: `wine reg delete 'HKCU\Software\Wine\AppDefaults\msedgewebview2.exe' /v Version /f`. The `fixme:` lines in the terminal are normal; with a specific Wine prefix, put `WINEPREFIX=/path/to/prefix` before each command.

**Not tested on Linux**: the link with the rig (all interfaces), transmitting and the virtual audio cable.

## The window, row by row

Overview; each feature is detailed further down in its own section.

1. **1st row (connection and general settings)**: **Interface** (COM port, OmniRig, TCI, HRD, HamRadioLink, Hamlib, wfview Client), **Brand** and **Model** (direct CAT), **Connect / Connecting... / Disconnect**, **Auto-connect at startup** box, **Virtual COM port…** (rig sharing, since 1.49; on the 1st row since 1.70), **TCI server…** (since 1.71), **Open log** (sdrlink.log in Notepad), **Dark mode** box, **Palette** square, **Look ▾**, **Control panel**, **Text size…**, **Check for updates** button with its box, **Import/Export ▾**, **Pseudo/Call**.
2. **2nd row (interface settings)**: depending on the interface, COM **Port** (with ↻ to reread the list), **Baud rate**, **Stop bits**, **CI-V address** (Icom), **RTS** / **DTR**; or **OmniRig rig**; or **Host** / **Port** (TCI, HRD, Hamlib, wfview); **TX detection (HRD)**. Then **Language**, **SDRLINK cable ▾** and **Shortcuts**. With Hamlib, an extra row: **Start rigctld**, rigctld path, **Hamlib model no.**, **Download Hamlib…**.
3. **3rd row (synchronisation)**: **Sync** (Both ways, Rig → WebSDR, WebSDR → Rig, Off), **Sync mode**, **WebSDR offset (Hz)**, **Mute WebSDR while transmitting** (right-click: receivers concerned) and **restore after (ms)**, **Auto notch (DNF)** (click: on / off, green button when on; right-click: options, original, adaptive or spectral type and its level, colours), **DNR** (noise reduction, since 1.46; click: on / off, right-click: classic, improved or AI type and its level), **Scan setup**, **▶ Scan**.
4. **4th row (display and tuning)**: **PTT** button, **RIG** frequency and mode, **WEBSDR** frequency and mode (click either one: **frequency keypad** and **Mem** list, since 1.26), **USB, LSB, AM, FM, DIGI, CW** buttons, **kHz** entry (with history), **QSY**, **Save**, **Memories** and **▾** (last 20), wheel **Step**, **BW** (bandwidth, since 1.38; also sent to the rig, ExpertSDR and ColibrinanoLink since 1.72, right-click to choose), **Reduced view**, **Mini view**, **Always on top**, **PTT view** boxes, then the **TUNE** button (since 1.49), same shape as PTT and aligned with it.
5. **5th row (WebSDR)**: **WebSDR** address (favorites list, suggestions while typing), favorites **list** shown, **Go**, **◀ Back**, **Reload**, **★ Add to favorites**, **Remove from favorites**, **Manage favorites…**, **Find WebSDRs…**, **FreeDV auto V1 / V2** (since 1.24), **digital modes** button (SSTV, FT8, CW, WEFAX…, since 1.25), **Mode?** (search for the mode being heard, since 1.38), **Translation** button (since 1.62; on this row since 1.67).
6. **Audio row**: **⇄**, **Mute WebSDR**, **Mute TRX**, **Mute ExpertSDR**, **Mute HDSDR**, **WebSDR volume** ("FreeDV volume" during FreeDV speech, since 1.45), **TRX volume on PC** (when "Also hear the rig on the PC" is ticked, since 1.45), **TRX volume**, **ExpertSDR volume**, **HDSDR volume** (only the sounds available), then **REC**, **Reset WebSDR** (since 1.31) and the **Diversity** button (since 1.40), followed, when diversity is set **on two WebSDRs**, by the **second WebSDR** box (since 1.44), then the **EQ** button (10-band equalizer, since 1.54).
7. **The WebSDR page** with its **share**, **+** and **−** round buttons (since 1.43), then the **status bar** (messages, update link).

## All right-clicks

| Where | What the right-click offers |
|---|---|
| Connect | colour when connected / disconnected / rig not answering yet |
| Open log, Look, Control panel, Text size, Check for updates, Scan setup, QSY, Save, Go, Back, Reload, Add / Remove / Manage favorites, Find WebSDRs, Pseudo/Call | button colour |
| FreeDV auto | no menu: right-click switches between RADE V1 and RADE V2 (since 1.24) |
| Digital modes (button and window over the page) | the 14 modes (left-click: choose and start; right-click: choose and open the settings), **<mode> settings…**, **Clear the received text**, **Open the image folder**, **Reset the <mode> window**, **Reset the windows** (since 1.25), **Separate window**, **Full screen**, **Choosing a mode: go to its nearest frequency** (since 1.38), colour when off / on / receiving a signal (since 1.41) |
| Import/Export | **Reset the program…** (since 1.22), button colour |
| SDRLINK cable (also on left-click) | output receiving the WebSDR audio, SDRLINK name, VB-CABLE download, colour when on / off |
| TCI server… | colour when off / running (settings on left-click) |
| Scan | **Scan of the band** you are in and its profiles, **Resume the scan**, current setting, other profiles, **Scan setup…**, **Media keys**, **Scan voice command** (since 1.52; the left click resumes the scan), **Voice detection** (language, engines, since 1.74), colour when stopped / while scanning |
| PTT | TX safety timeout, **PC microphone to the rig** (box, microphone, rig transmit sound card; since 1.51), **microphone 10-band equalizer, noise gate, compressor / limiter** (since 1.54), **Floating PTT key when SDRLink is no longer visible** and its screen corner (since 1.75), colour when receiving / transmitting |
| TUNE | **rig transmit sound card**, **tone level** (1 to 100 %, slider and box, steps of 1), **duration** (5 s to 1 min), **keying: PTT on or rig VOX**, colour when idle / during Tune, **Close** as the last line (since 1.49) |
| RIG | **VFO A / VFO B** controlled (since 1.49), background colour, text colour (left-click opens the frequency keypad) |
| WEBSDR | background colour, text colour (left-click opens the frequency keypad) |
| Line of the **Mem** list (frequency keypad; also with a long press) | **Store in "Memories"** ▸ chosen list, **Delete from the "Mem" list** (since 1.26) |
| USB, LSB, AM, FM, DIGI, CW | colour of the selected mode / of the others |
| FM (mode button) | WebSDR **FM squelch**: window with a level slider 0 to 10, also set with the mouse wheel (since 1.64); colours: see USB, LSB… |
| kHz entry | remove the value from the history, remove all |
| Memories | store the current frequency, button colour |
| "WebSDR:" (start of the address row) | **Bold text**, **Colour of "WebSDR:"**, **List background colour**, **List text colour** (since 1.91) |
| Favorites list (next to the address) | rename the list |
| Auto notch (DNF) | notch window: off in digital modes and FreeDV, **notch also on the rig audio** and **notch type** (original, adaptive, spectral) (since 1.50), level of the chosen type, explanation, **Button colours…** (notch off / on) (since 1.48; before, right-click only gave the colours) |
| DNR | **type** (classic, improved, AI; since 1.48), with its **level** 1 to 10 in a submenu (right-click the type), **DNR off in digital modes**, **DNR off in FreeDV V1 and V2**, **DNR also on the rig audio** (1.48), colour when DNR is off / on (since 1.46) |
| Voice | button colour, voice off / voice on (since 1.90) |
| Mode? | button colour, colour while searching (since 1.41) |
| Mute WebSDR while transmitting | receivers muted while transmitting: WebSDR, ExpertSDR, HDSDR (check boxes, all ticked at the start) |
| ⇄ | receivers that ⇄ keeps muted (check boxes, two at most), button colour (since 1.41) |
| Mute WebSDR | **WebSDR sound card** and **sound boost** 0 / +10 / +20 dB (since 1.81), **lossless sound on UberSDR** (since 1.82), colour when muted / sound on |
| Mute HDSDR | colour when muted / sound on |
| Mute TRX | **also hear the rig on the PC**, **mute the TRX while hearing the rig on the PC** (since 1.68), **Turn the rig's Monitor off while hearing the rig on the PC** (since 1.74), rig sound card (since 1.23), **sound card for hearing the rig on the PC** and **sound boost** 0 / +10 / +20 dB (since 1.81), **transceiver controlled by TCI** and its port (since 1.57), colour when muted / sound on |
| Mute ExpertSDR | ExpertSDR TCI port, colour when muted / sound on |
| "WebSDR volume" and its slider | **link to the WebSDR page volume** (since 1.82, ticked at first); ExpertSDR TCI port (on "WebSDR volume") |
| "TRX volume" | **transceiver controlled by TCI** and **transceiver TCI port** (since 1.68, as on Mute TRX) |
| REC | rig sound card (a Windows input or, since 1.68, the **transceiver TCI port**), REC button colour |
| Reset WebSDR | **Auto** (restart when the sound is lost) and its time, **full reset** of the current WebSDR, colours of both states (since 1.37) |
| Diversity | reception put in the other ear (rig, ExpertSDR, HDSDR on Windows 11, or **On two WebSDRs** since 1.44), **WebSDR in the right ear**, measured delay (since 1.40), colour when off / measuring the delay / locked (since 1.41) |
| EQ | **receive** equalizer (WebSDR and rig heard on the PC) or **transmit** equalizer (PC microphone), colour when off / on (since 1.54) |
| Translation | on, **Settings** (free Google key, language, model, voice), read aloud, mute received audio while reading, translation window, colours when off / on (since 1.62) |
| WebSDR page | **Hide the WebSDR address** at the top of the page menu (since 1.43), **Open in the browser** (since 1.76) |
| Share, +, − round buttons on the page | **position of the buttons** (6 places, vertical or horizontal), **Page zoom: automatic**, **Hide the WebSDR address** (since 1.43), **Hide all of SDRLink except the WebSDR page** (since 1.77), **Floating PTT key when SDRLink is no longer visible** (since 1.89) |
| Status bar | last 20 messages, message types to hide |

## SDRLink files

- `%APPDATA%\SDRLink\settings.ini`: **all settings** (interface, favorites, memories, colours, window…). This is the file **Import/Export** copies.
- `%APPDATA%\SDRLink\settings.avant-import.ini`: the settings from before the last import.
- `%APPDATA%\SDRLink\settings.avant-reinitialisation.ini`: the settings from before the last reset (since 1.22).
- `%APPDATA%\SDRLink\settings.reset.txt`: reset requested, done at the restart then deleted (it only exists for a few seconds).
- `%APPDATA%\SDRLink\sdrlink.log`: the log (reset at each launch).
- `%LOCALAPPDATA%\SDRLink\WebView2`: WebSDR page data (cookies, cache; the name given to KiwiSDRs and websdr.org is there too); `%LOCALAPPDATA%\SDRLink\runtime`: WebView2Loader.dll; `%LOCALAPPDATA%\SDRLink\runtime\freedv-<size>-<hash>\sdrlink_freedv.dll`: FreeDV decoder, written only the first time FreeDV auto is used (since 1.24).
- Next to `SDRLink.exe`, only during an automatic update: `SDRLink.exe.download` (the download) and `SDRLink.previous.exe` (the old version, deleted as soon as the new one has started, since 1.30).
- `Music\SDRLink`: default REC recordings folder; while recording, a temporary file `SDRLink-REC-*.raw` is in `%TEMP%`.
- `Pictures\SDRLink`: received SSTV, WEFAX and Hell pictures, as PNG (`SSTV_<mode>_<date>_<time>.png`, `WEFAX_<lines>-<IOC>_<date>_<time>.png`, `Hell_<date>_<time>.png`; `_partiel` if the picture did not reach the end) (since 1.25).
- `%LOCALAPPDATA%\SDRLink\whisper\ggml-base.bin`: Whisper model of the offline voice detection (142 MB, only if it was downloaded); `%LOCALAPPDATA%\SDRLink\runtime\lid-…\sdrlink_lid.dll`: the engine, written when first used (since 1.74).
- `%LOCALAPPDATA%\SDRLink\runtime\digi-…\sdrlink_digi.dll`: FT8 / FT4 / FT2 and Olivia / Contestia decoders, written only when these modes are first used (since 1.25).
- Registry, `HKEY_CURRENT_USER\Software\Classes\sdrlink` (since 1.46): written at each start, without administrator rights, so that `sdrlink://` links (the "Open in SDRLink" button of the share page) open this SDRLink. If SDRLink is removed from the PC, this key can be deleted by hand; left there, it does no harm.

## Interfaces ("Interface" menu)

| Interface | Settings | Notes |
|---|---|---|
| COM port (direct CAT) | Brand, model, port, baud rate, stop bits, RTS/DTR, CI-V address (Icom) | The port must not be open in another program; to share it, **Virtual COM port…** (see below) |
| OmniRig | Rig 1 / Rig 2 | The rig is configured in OmniRig; lets you share the rig with other programs. **If OmniRig does not work, use OmniRig version 1, run as administrator** (see Troubleshooting) |
| TCI | Host / port (40001 by default) | ExpertSDR (SunSDR), Thetis… enable the TCI server |
| Ham Radio Deluxe | Host / port (7809 by default) | Enable the IP server in HRD Rig Control |
| HamRadioLink (since 1.68) | Host / port (7809 by default) | **Serveur** button in HamRadioLink; same link as Ham Radio Deluxe, named separately so you know what to choose |
| Hamlib (rigctld) | Host / port (4532 by default), "Start rigctld", Hamlib model no. | See below |
| wfview Client | Host / port (4533 by default) | Enable rigctld in wfview; see below (since 1.61) |

### Connect button and link check (since 1.34)

- **Connect**: no link with the rig.
- **Connecting...** (orange): the link is started but the rig has not answered yet, or no longer answers. A click stops the attempt.
- **Disconnect**: the rig really answers; a click closes the link.
- The link is checked **15 s after "Connect", then every minute**. If the rig does not answer, the status bar says so with the last error message. A frozen link (OmniRig or a COM port that no longer answers) is seen as lost: "Link lost: the rig has not answered for X s", the button goes back to "Connecting..." and returns to "Disconnect" by itself when the rig answers again. Each problem is written to the log.
- **Auto-connect at startup without an answer** (since 1.65): if the rig does not answer at the first check (15 s), SDRLink switches to **"disconnected" for this session** (the WebSDR can still be used on its own) and says so in a message, with the last error message. The **Auto-connect at startup** box stays ticked: the next start tries again. To try again at once: **Connect**.
- **With OmniRig**, if the rig does not answer, a **help window** opens (once per connection, without blocking SDRLink): use **OmniRig version 1**, start **both OmniRig and SDRLink as administrator** (it says whether SDRLink already is), check the model, COM port and baud rate in OmniRig; with the link to the OmniRig page.

### Windows never block (since 1.65)

- No window opened by SDRLink prevents clicking in the main window or **closing SDRLink**: messages, settings (Scan setup…), file choice.
- **Messages** (rig link, Hamlib, update…) open **in the middle of SDRLink, on its screen**; you can move them elsewhere. Without an answer, they close **by themselves after 2 minutes**. Settings windows never close by themselves.
- If closing gets stuck (rig driver no longer answering), SDRLink stops anyway after 15 s. If the window stops responding for 10 s, the log says so (line "Fenêtre de SDRLink figée").

### VFO A or B (since 1.49)

**Right-clicking the RIG frequency** chooses the rig VFO controlled by SDRLink: **VFO A** or **VFO B** (rigs with two VFOs), before the colours. With VFO B, the display shows "RIG B". Changed while connected, the link is restarted at once.
- Recent **Yaesu**, **Kenwood**, **Elecraft**, **OmniRig**, **TCI**, **HRD**: VFO B's frequency is read and set directly (`FB`, `FreqB`, channel 1 over TCI…), without changing the VFO shown by the rig.
- VFO B mode: `MD1` on dual-receiver Yaesus (FT-2000, FTdx9000, FTdx5000, FTdx101, FTX-1), `MD$` on Elecrafts; on the others, the mode read and set stays the one of the VFO in use.
- **Icom** and **Hamlib**: the rig is switched to VFO B on connection (CI-V `07 01`, `V VFOB`), then controlled normally; going back to A switches it back to VFO A once.
- Old binary-protocol Yaesus (FT-817, FT-1000MP…): VFO A only (noted in the log).

### Virtual COM port: sharing the rig with another program (since 1.49)

In direct CAT, SDRLink holds the rig's COM port: another program (WSJT-X, logging program…) can no longer open it. The **Virtual COM port…** button (1st row, after "Auto-connect at startup") sets up sharing through a **com0com virtual COM port pair**:
- SDRLink opens one of the two ports of the pair; the other program opens the **other port**, with the **same rig model** (the baud rate does not matter on a virtual port), as if it were connected to the rig.
- Its commands are passed to the rig unchanged, between SDRLink's own, and it receives the rig's answers (Yaesu / Kenwood / Elecraft text, Icom / Xiegu CI-V, old binary Yaesus).
- **com0com** (free driver, GPL licence): if it is not on the PC, the window installs it (**Install com0com…** button, signed installer shipped with SDRLink; Windows asks for administrator permission). **Create a pair…** adds one: two drop-down lists offer the free COM numbers (COM1 to COM60, neither already in Windows nor taken by a pair), the first for SDRLink, the second for the other program. SDRLink suggests two consecutive numbers up to COM20, because **OmniRig only connects up to COM20**. If creation fails, the message includes com0com's answer. Existing pairs are offered. **Remove the chosen pair…** deletes one, after confirmation (Windows asks for permission; never the one SDRLink is using right now).
- **Windows 11 and com0com (since 1.84)**: since the April 2026 update, Windows 11 no longer trusts old "cross-signed" drivers, com0com 3.0.0.0 included (no Microsoft-signed version exists). The pairs seem to be created, but their ports do not exist (driver stopped, error code 52 in Device Manager). The window then shows it **in red** with an **Allow com0com…** button: after confirmation, SDRLink removes **only** the Windows rule that blocks these drivers (`CiTool.exe --remove-policy "{8F9CB695-5D48-48D6-A329-7202B44607E3}"`, Windows asks for administrator permission), then offers to **restart the computer**. **Secure Boot and memory integrity stay on.** After the restart, start SDRLink again: the pairs work. If CiTool.exe is not on the PC (Windows without the July 2026 update), the message says to install the Windows updates or to follow Microsoft's manual procedure ("The Windows Driver Policy" page). On Windows 10, nothing changes. The `sdrlink.log` file keeps the error code and CiTool's answer.
- Sharing starts when the rig connects (chosen while connected: the link is restarted at once). The button turns **green** while the virtual COM port is active (colours by right-click); the status bar shows the port to choose in the other program. With OmniRig, TCI, HRD or Hamlib it is not needed: they already share the rig.

### TCI server: controlling the rig through SDRLink from other programs (since 1.71)

The **TCI server…** button (1st row, after "Virtual COM port…") turns SDRLink into a **TCI server**, like ExpertSDR or Thetis: a logging program, JTDX, MSHV… connects to SDRLink by TCI, and SDRLink keeps the link with the rig. Useful for example with a rig in direct CAT (FT-891…): SDRLink keeps its controls (volume, Mute TX, power…) and the other program follows and sets the rig by TCI.
- **Off by default.** In the window: **Turn on the TCI server** box, **port** (41001 at first), **Accept other computers on the local network** box (unticked: only this PC can connect, no firewall question).
- In the other program: TCI, address **127.0.0.1** (or this PC's address on the local network) and the same port.
- **Port not free yet at startup** (since 1.78): SDRLink tries again every 2 s for 30 s before showing "the port is already in use". Up to 1.77, after an **automatic update**, the new version wrongly kept the old one's port and the TCI server only started after restarting SDRLink; fixed, and 1.78 closes that inherited port by itself.
- **Works with every interface** (direct CAT, OmniRig, TCI, HRD, HamRadioLink, Hamlib, wfview Client), at the same time as the virtual COM port.
- **What connected programs may do** (one box each):
  - **change the frequency and mode** (ticked at first): the WebSDR follows as if the rig's VFO had been turned;
  - **transmit (PTT, Tune)** (ticked at first): same as SDRLink's PTT button (WebSDR audio muted, transmit time limit); a program that disconnects while transmitting puts the rig back on receive;
  - **set the power** (unticked at first): in % of the rig's power, never above SDRLink's ceiling;
  - **set the rig's volume** (unticked at first);
  - **receive the rig's audio** (ticked at first): the input of the rig sound card chosen by right-clicking **REC**, sent as a TCI stream (8, 12, 24 or 48 kHz, 1 or 2 channels, float32 / int16 / int24 / int32, as the program asks);
  - **send their transmit audio to the rig** (unticked at first): the audio the program sends by TCI is played on the transmit sound card chosen by right-clicking **Tune**.
- Other TCI commands (filters, AGC, NB, NR, split, RIT/XIT, spots, CW…) are accepted and echoed back to the program, but change nothing on the rig. No IQ stream (there is no SDR receiver behind SDRLink). The S-meter is not sent.
- The button turns **green** while the server is running and shows the port and the number of connected programs (colours on right-click). Stopped, it costs nothing; running, the load is negligible (a little more with audio, per program receiving it).
- Not tried with a real rig at the time of 1.71 (tests on an isolated copy: commands, several programs, receive audio).

## Hamlib

Hamlib is the free rig-control library used by WSJT-X, fldigi, JTDX… It supports more than 300 models. SDRLink talks to **rigctld**, Hamlib's small network server.
- **Start rigctld** (ticked by default): SDRLink starts rigctld itself on connection and stops it on disconnection. It uses the rig, COM port, baud rate and stop bits (and RTS/DTR if ticked) from the settings row, which is then shown.
  - The location of `rigctld.exe` is found automatically (Hamlib installation, PATH, then WSJT-X/JTDX). Otherwise, the **…** button lets you point to it.
  - **Download Hamlib…** opens the official page (github.com/Hamlib/Hamlib/releases). Take `hamlib-w64-….exe` (installer) or the `.zip`.
  - The `rigctld-wsjtx.exe` supplied with WSJT-X or WSJT-Z does not always start on its own, outside WSJT: in that case, install Hamlib.
- **Hamlib model no.**: filled in from the chosen model (FT-2000 = 1029, FTdx10 = 1042, IC-7000 = 3060…). For another rig, type the number from the Hamlib list (`rigctl -l`).
- **Unticked**: SDRLink connects to an already running rigctld, at the **Host / Port** address given (even on another PC).
- A COM port can only be used by one program: do not start rigctld on a port already opened by HRD or OmniRig.
- Functions: frequency, mode (DIGI mode goes through PKTUSB/PKTLSB, on Icoms too), PTT, transmit status, volume (Mute TRX, TRX volume) if the rig allows it.
- In case of error (COM port busy, unknown model…), the rigctld message is shown in the status bar and in the log.

## Rigs in direct CAT

In the **Model** list, rigs are sorted by number (FT-100, FT-450… FT-2000, then FTdx…, FTX-1). The list was compared with those of Hamlib, OmniRig and Ham Radio Deluxe; the protocols come from Hamlib.

- **Yaesu** (40):
  - current protocol (text commands): FT-450/450D, FT-710, FT-891, FT-950, FT-991/991A, FT-2000, FTdx10, FTdx101D/MP, FTdx1200, FTdx3000, FTdx5000, FTdx9000, FTX-1;
  - old binary protocol: FT-100/100D, FT-600, FT-650, FT-747GX, FT-757GXII, FT-767GX, FT-817, FT-817ND, FT-818, FT-818ND, FT-840, FT-847, FT-857, FT-857D, FT-890, FT-897, FT-897D, FT-900, FT-920, FT-990, FT-1000, FT-1000D, FT-1000MP, FT-1000MP Mark-V, FT-1000MP Mark-V Field;
  - command only (the rig sends nothing back): FT-757GX, FT-736R.
- **Icom** (55): IC-78, IC-271, IC-275, IC-375, IC-471, IC-475, IC-575, IC-703, IC-705, IC-706, IC-706MKII, IC-706MKIIG, IC-707, IC-718, IC-725, IC-726, IC-728, IC-729, IC-735, IC-736, IC-737, IC-738, IC-746, IC-746PRO, IC-751/751A, IC-756, IC-756PRO, IC-756PROII, IC-756PROIII, IC-761, IC-765, IC-775, IC-781, IC-820H, IC-821H, IC-905, IC-910H, IC-970, IC-1275, IC-7000, IC-7100, IC-7200, IC-7300, IC-7300MK2, IC-7400, IC-7410, IC-7600, IC-7610, IC-7700, IC-7760, IC-7800, IC-7850, IC-7851, IC-9100, IC-9700
- **Kenwood** (23): TS-50S, TS-60S, TS-140S, TS-440S, TS-450S, TS-480, TS-570, TS-590S/SG, TS-680S, TS-690S, TS-711, TS-790, TS-811, TS-850S, TS-870S, TS-890S, TS-930S, TS-940S, TS-950S, TS-950SDX, TS-990S, TS-2000, TS-B2000
- **Elecraft** (5): K2, K3/K3S, K4, KX2, KX3
- **Xiegu** (5, Icom-compatible CI-V): G90, X108G, X5105, X6100, X6200

Not in the list: the **FT-850 and FT-870 do not exist at Yaesu** (they are the Kenwood **TS-850S** and **TS-870S**, which are in the Kenwood list; Yaesu made the FT-840, FT-890 and FT-900). The **FT-980** is not available in direct CAT (its protocol is only a test version in Hamlib): use the Hamlib interface (no. 1031) or HRD. Receivers (IC-R…, FRG…, R-5000) and FM handhelds are not offered.

When you choose a model, the baud rate, stop bits and CI-V address are set to the factory values (Hamlib's). They must match the rig's menu:

- **FT-2000**: CAT RATE menu (4800 by default). Tested on F5PBG's station: 38400, 1 stop bit, RTS unticked.
- **FTdx10**: CAT RATE menu; over USB, use the "Enhanced" COM port. If nothing answers, try RTS ticked/unticked.
- **FTdx9000**: 4800 baud, 2 stop bits by default. **FTX-1**: 38400 baud, 1 stop bit by default (set them as in the rig's CAT menu).
- **IC-7000**: CI-V address 70 (hex), CI-V baud rate from the menu (often 19200 or Auto). CI-V Transceive can stay ON.
- **FT-817/818, FT-857/857D, FT-897/897D**: Yaesu's old binary CAT protocol, 2 stop bits, baud rate as set in the rig's CAT RATE menu (4800 by default). The rig volume (Mute TRX, TRX volume) cannot be controlled with this protocol.
- **FT-847, FT-650**: same commands as the FT-817; SDRLink puts the rig in CAT mode when connecting and takes it out when disconnecting. Suggested baud rate: 57600 for the FT-847 (CAT RATE menu), 4800 for the FT-650. The FT-847 has no data mode: a data mode on the WebSDR puts it in USB or LSB. Only FT-847s built from the 8G05 series on can report their frequency (according to Hamlib).
- **FT-990, FT-1000, FT-1000D, FT-1000MP, Mark-V**: old binary CAT protocol (the same as Hamlib), 4800 baud, 2 stop bits, no baud rate setting on the rig. Frequency in 10 Hz steps. No PKT on the USB side: a USB data mode on the WebSDR puts the rig in USB. The rig volume (Mute TRX, TRX volume) cannot be controlled. The FT-1000MP and Mark-V do not reliably report over CAT whether they are transmitting: in direct CAT, automatic muting while transmitting therefore does not work with them (the FT-990 and FT-1000/1000D do report it). The FT-990 is slow to receive commands (50 ms per byte, as in Hamlib), so VFO tracking is a little slower. Through OmniRig or HRD, choose the rig in those programs; through Hamlib, the model number is filled in automatically (FT-990: 1016; if your FT-990 has an old ROM and does not answer, try 1048).
- **FT-100/100D, FT-600, FT-747GX, FT-757GXII, FT-840, FT-890, FT-900, FT-920**: old binary CAT protocol, 4800 baud, 2 stop bits (no baud rate setting on these rigs). SDRLink reads the rig's status block, as Hamlib does. The rig volume cannot be controlled. Specifics:
  - **FT-747GX**: the rig sends back a long block (344 bytes), so one reading takes almost 1 second; it does not answer while transmitting ("The rig does not answer" may appear during a long transmission, then everything resumes);
  - **FT-757GXII**: no PTT command over CAT (on this rig, transmit is keyed by a pin of the CAT socket): SDRLink's PTT button has no effect, but transmitting is detected;
  - **FT-600**: the transmit state cannot be read (no automatic muting while transmitting), no FM;
  - **FT-920**: DATA-L / DATA-U data modes are recognised.
- **FT-767GX**: special protocol (the rig echoes each command, which is then acknowledged), 4800 baud, 2 stop bits. SDRLink puts the rig in CAT mode for each reading, then releases it: the front panel is locked for those few tenths of a second. No PTT command over CAT; transmitting is detected.
- **FT-757GX** (the first one, without "II") and **FT-736R**: these rigs receive commands but send nothing back. SDRLink therefore cannot read their frequency: it shows the last frequency it sent, and only the **WebSDR → Rig** direction makes sense (choose it in **Sync**). The FT-736R is put in CAT mode when connecting; it accepts PTT, not AM; above 1.2 GHz the frequency is encoded as in Hamlib. The FT-757GX has no PTT over CAT.
- **Older Kenwoods** (TS-50S, TS-60S, TS-140S, TS-440S, TS-450S, TS-680S, TS-690S, TS-711, TS-790, TS-811, TS-930S, TS-940S, TS-950S/SDX): 4800 baud, 2 stop bits (IF-232C interface or equivalent). They do not answer the `MD;` mode query: SDRLink notices this at the first reading and then reads the mode from the `IF;` answer (the log says so). The TS-140S, TS-680S, TS-711 and TS-811 do not report over CAT whether they are transmitting (no automatic muting while transmitting). **TS-850S**: 4800 baud, 2 stop bits. **TS-B2000**: same as the TS-2000.
- **Icom**: each model has its factory CI-V address (IC-7760: B2, IC-706: 48, IC-706MKII: 4E, IC-7300MK2: B6, IC-905: AC…); if the rig was set differently, type its address in **CI-V address**. The 1980s Icoms (IC-271, 275, 375, 471, 475, 575, 725, 726, 728, 729, 735, 751, 761, 765, 781, 1275) are offered at **1200 baud**, their original CI-V speed. The **IC-735** uses a 4-byte frequency (handled automatically). On older Icoms, transmit-state reading and volume are not available: SDRLink detects this and then hides TRX volume and Mute TRX.
- **Xiegu**: the CI-V address depends on the firmware. If the rig does not answer, try another address:
  - G90: 88 (factory value according to Hamlib and the Radioddity manual), otherwise 70;
  - X108G, X5105: 70;
  - X6100: A4, otherwise 70 for firmware older than 1.1.8;
  - X6200: A4.
  Set the baud rate as in the rig's CI-V menu.

These new models (version 1.14) were written from Hamlib and checked against simulated data blocks, not on real rigs: if something goes wrong, the log (**Open log**) helps to understand, and the **Hamlib** interface remains a fallback.

## Compatible WebSDRs

The type is detected automatically (shown in brackets):
- **websdr.org** (PA3FWM), e.g. Twente
- **UberSDR** (v2 interface), e.g. https://wessex.zapto.org/v2/
- **PhantomSDR** (with the CATsync module), e.g. http://linkz.ddns.net:8088/ (French Alps WebSDR)
- **KiwiSDR**
- **OpenWebRX / OpenWebRX+** (only within the range of the band displayed)

**Waterfall zoom kept** (fixed in 1.36 for KiwiSDRs): when SDRLink changes the frequency or the mode of the WebSDR (sync with the rig, frequency keypad, memories, scan), the zoom chosen on the page does not change. If the new frequency is outside the visible part, the waterfall moves to show it, at the same zoom. Before 1.36, a KiwiSDR went back to the whole-band view every time.

### Arriving on a page (since 1.20)

- **Audio without a click**: the audio starts by itself. SDRLink clicks "Click to start" (UberSDR) and removes the "Tap to enable audio" veil (PhantomSDR, French Alps) itself, within 30 seconds of opening.
- **Name given automatically**: KiwiSDRs and websdr.org receivers that ask for a name before the audio get the one of the **Pseudo/Call** button (see below).
- **Full KiwiSDR**: SDRLink presses **Enter queue** once; the KiwiSDR reloads the page by itself as soon as a channel is free. With password-protected channels, "Queue or Camp" leads to that screen first. Leaving the queue on purpose is not undone.
- **Squelch open**: on WebSDRs that have one ("squelch" box of websdr.org, slider of OpenWebRX), the squelch is opened, **except in FM from 30 MHz up** (repeaters, VHF/UHF FM) where it is put back as the page had it. It is only changed when the page opens and when entering or leaving VHF FM: a squelch set by hand is left alone.
- **Right frequency heard**: after switching WebSDR, the audio matches the frequency displayed (on UberSDR and PhantomSDR, SDRLink waits for the audio to start before tuning).
- **websdr.org showing a single band** (Bordeaux…): when the rig frequency is in another band, SDRLink switches band like the page's 80, 40, 20… buttons: the waterfall and the cursor move to the right band and the rig's mode is kept (the page swapped LSB/USB). The mode reminder next to the S-meter is kept up to date. A user click on a band button of the page makes the rig follow (frequency and mode of the page).
- **PhantomSDR (French Alps)**: a click in the spectrum or the waterfall makes the rig follow, not only typing the frequency. If the page audio drops to zero after a frequency change (a fault of the page: you had to change mode and back), SDRLink sends the mode to the server again and the audio returns within 1 to 2 seconds.

### Pseudo/Call

**Pseudo/Call** button (1st row, after Import/Export): name or callsign given automatically to WebSDRs that ask for one before the audio (**KiwiSDR**, **websdr.org**). **SDRLink** by default.
- A click opens a window showing the current name; **OK** saves it and closes the window, **Cancel** changes nothing. The button only shows "Pseudo/Call".
- The name cannot be **empty** (OK greyed out).
- A name already typed directly on a site is **kept**; only the name SDRLink had put is replaced when the name changes. On KiwiSDR, a one-character name is doubled (KiwiSDR needs two).
- 30 characters at most; the characters ; , = ' " are removed. Saved in `settings.ini` (`Callsign=` line).
- Right-click: button colour.

## On the WebSDR page: share, + and −, hidden address (since 1.43)

- **Three round buttons on the page** (as in PhoneSDRLink): **share**, **+** and **−**. They work with a **left click**; a **right-click** on one of them chooses their **position**: **bottom right**, **bottom left**, **top right**, **top left**, **top centre** or **bottom centre**, each **vertical** (in a column) or **horizontal** (in a row). At first: bottom centre, horizontal. The position is kept (`PageBtnPos=` line of the settings).
- **+ and −** zoom the **whole WebSDR page** in or out (25 % to 300 %), like a browser zoom; **Ctrl + mouse wheel** in the page does the same. The chosen zoom is **kept for this WebSDR** (`PageZoom=` lines of the settings) and comes back on each visit, even after restarting SDRLink; **Reset WebSDR** (click) keeps it, only the **full reset** of the WebSDR (right-click on Reset WebSDR) forgets it and brings back the original display. Other WebSDRs stay at 100 %.
- **Automatic zoom for OpenWebRX**: on some screens, the OpenWebRX **control panel** (on the right: frequency, S-meter, profiles, modes, settings) partly goes **under the top banner** of the page. Without a zoom chosen by hand for this WebSDR, SDRLink reduces the page **just enough** to show it **whole** (the status bar says so), and does it again when the window changes size; never above 100 %, never below 50 %. The right-click on a button shows the current zoom; **Page zoom: automatic** forgets the zoom chosen by hand and goes back to this automatic setting.
- **Share** (SDRLink link since 1.46; before, the PhoneSDRLink one): copies to the **clipboard** a **link on its own**, to paste into a message, an e-mail or a forum. There is no text around it: with text pasted in front, some messaging apps no longer made the link clickable. The link leads to the **SDRLink share page**, which shows the frequency, the mode and the WebSDR, then offers:
  - on a PC: **Open in SDRLink**, which opens this WebSDR **at the same spot** (same frequency, same mode); **Listen in the browser**, on the right frequency for websdr.org, KiwiSDR and OpenWebRX; **Download SDRLink**, which leads to the latest version;
  - on Android: **Open in PhoneSDRLink** (same link format), **Install PhoneSDRLink**, or listen in the browser.
- **Open in SDRLink** works once SDRLink 1.46 (or newer) has been **started once** on the PC: it then registers with Windows for `sdrlink://` links. The browser first asks for permission to open SDRLink. Then:
  - if SDRLink is **already open**, it receives the link (no second SDRLink) and its window comes to the front;
  - otherwise SDRLink starts straight on this WebSDR, instead of the last one opened;
  - the frequency and mode are applied **like recalling a memory**: the **rig** follows too, if sync goes from the WebSDR to the rig (Sync off: the WebSDR only). If the rig connects afterwards, the rig takes the shared frequency.
- A share link (from SDRLink or PhoneSDRLink) **pasted into the WebSDR box**, then Enter or Go, does the same.
- **Hidden address**: **right-click the WebSDR page**, **Hide the WebSDR address** (at the top of the menu; also on the right-click of a round button). The address box stays in place but shows only **stars**; its arrow still opens the favourites list, and the address can no longer be copied. The same right-click (ticked item) brings it back. Handy for a screenshot or a video. Kept (`HideUrl=` line of the settings).
- **WebSDR page only** (since 1.77, off at first): **right-click a round button** (share, +, −), **Hide all of SDRLink except the WebSDR page**. All the rows (connection, settings, sync, PTT and frequencies, WebSDR, sound) and the status bar disappear; the page fills the whole window, which keeps its size. The round buttons stay on the page: the **same right-click** (ticked item) brings everything back, in the view used before (normal or reduced). No effect in mini view (no page). Kept (`PageOnly=` line of the settings).
- **WebSDR no longer answering** (since 1.76): when the page does not open (connection refused, timed out, address not found), SDRLink at once tries, in the background and within a few seconds, **nearby addresses on the same machine**: http instead of https (or the reverse), close ports, usual WebSDR ports (8073, 8901, 8080…), no port. Only a page that looks like a WebSDR (title or scripts) is kept. If one is found, SDRLink asks whether to **open it and correct the favourite** (nothing changes without "Yes"); otherwise it says so at the bottom of the window ("the WebSDR is stopped or has moved"). The same address is searched only once every 10 minutes. Hidden address: the question only shows the port. To compare, **right-click the page > Open in the browser**.

## Favorites

- The drop-down list in the WebSDR bar shows the favorites by **name**. Choosing one opens the WebSDR.
- **Lists that stay open** (since 1.56): the **WebSDR** list, the favorite **lists** menu and the **second WebSDR** box (diversity) no longer close by themselves (on Windows 11 especially, they closed as soon as opened and you had to click several times). An open list only closes with a **new click** on the arrow, the **choice** of a line (click, or ↓ / ↑ then **Enter**), **Esc**, **F4** or **Alt+↑**, and, since 1.91, a **click in the box where you type** or **typing** itself: only the search suggestions then stay on screen. **Debounce**: a second click less than 0.35 s after opening is ignored. Neither the WebSDR page, nor a click elsewhere, nor another window closes it; it follows the window when moved, and the mouse wheel scrolls it. Before, only the lists menu was opened again if it closed less than 0.5 s after being opened (1.41).
- **WebSDR bar colours** (since 1.91): **right-click "WebSDR:"**, at the start of the row. **Bold text** makes this text bold; three submenus choose the colour of "WebSDR:", and of the list **background** and **text**: **Default**, 15 colours, or **Other colour…** for your own. The list colours apply to the box, the open list and the suggestions. If only the background is chosen, the text turns black or white so that it stays readable.
- **Suggestions while typing** (since 1.19): as soon as you type a word (two letters at least) in the WebSDR bar, the WebSDRs whose **name or address contains that word** are shown just below, as in a search engine. **One of the words** typed is enough ("twente", "kiwi", "brittany"…), regardless of capitals and accents; the best matches are at the top. A **click** on a suggestion opens the WebSDR; with the keyboard, **↓ / ↑** to choose, **Enter** to open, **Esc** to close. Only the WebSDRs of the **list chosen** in the menu on the right are suggested. The **arrow** of the drop-down list always shows **all** the WebSDRs of the list, even if text is typed. A full address typed then **Enter** (without choosing a suggestion) opens as before.
- **Favorite lists**: from 1 to **10 lists** (4 at the start: "HF", List 2, List 3 and "To sort", since 1.83) to sort the WebSDRs.
  - The menu just to the right of the WebSDR list chooses the list shown.
  - **Right-click** this menu to rename the list (e.g. "HF France", "VHF"…).
  - Each time you add one (★, manager, search), SDRLink **asks for the list** to save to (the list shown is suggested). Imported favorites go into their own list (see Import). Existing favorites are in list 1.
  - In "Manage favorites…":
    - the **List** menu filters the display (or "All lists"); right-click it to rename the list;
    - **New list** adds a list at the end (10 at most) and asks for its name;
    - **Delete list…** deletes the list shown **and its favorites**, after confirmation (at least one list always remains). The following lists move up one place; a list that was never renamed takes the name of its new position ("List 5" becomes "List 4");
    - **Move to ▸** moves the ticked favorites (or, failing that, the selected favorite) to another list;
    - a "List" column shows the list of each favorite.
- **★ Add to favorites**: adds the page shown, named after the page title (editable), to the list chosen in the window. If it is already in that list, it is not added a second time (a message says so). The same page can be in several lists.
- **Remove from favorites**: removes the page shown from the **list shown only**, after confirmation. It stays in the other lists.
- **Manage favorites…** opens the manager:
  - **Add favorite…**;
  - a **tick box** in front of each favorite. **Remove…** removes all the ticked favorites at once, or the selected favorite if none is ticked.
  - **Rename…**, **Move up**, **Move down** for the selected favorite;
  - **Check favorites**:
    - queries each address (10 at a time, 8 s maximum each) and shows the result in the Status column;
    - **duplicates** (same address in the same list) are **removed automatically**: only the first is kept;
    - **dead links** (no answer, unknown host, connection refused, page not found 404) are **ticked automatically** and shown in red;
    - all that remains is to click "Remove…". A server that answers, even with an access refusal, is considered alive.
  - **Check all** / **Uncheck all** (favorites shown);
  - **Name** and **Address** fields: they show the selected favorite and can be edited directly. The list updates as you type. A field left empty is not applied.
  - **Listen to selection**: opens the selected favorite in SDRLink to listen to it, without closing the manager (as in the WebSDR search).
  - **Open** or double-click: opens the WebSDR and closes the manager. The Delete key removes, Enter opens.
  - **Export…**: **all** favorites, from all lists:
    - **HTML** (offered first): bookmarks file in **Firefox** format, which can also be imported into Edge and Chrome. It contains an **SDRLink** folder with one sub-folder per list, named after the list (all lists, even empty ones). The volume of each WebSDR is kept there for SDRLink; browsers ignore it.
    - **CSV** (readable by Excel): `nom;adresse;volume;liste;numéro de liste` (name; address; volume; list; list number).
    - In Firefox: Bookmarks > Manage Bookmarks (Ctrl+Shift+O) > Import and Backup > **Import Bookmarks from HTML**. The SDRLink folder appears in the bookmarks menu.
  - **Import…**: each favorite goes **into its own list**:
    - file exported by SDRLink, or exported by Firefox (Import and Backup > **Export Bookmarks to HTML**): only the contents of the **SDRLink** folder are imported, wherever it is in the bookmarks (toolbar, menu…). Each sub-folder goes into the list with the same name, otherwise into the list at the same position (1st sub-folder → list 1…), created if needed (up to 10 lists). A list that was never renamed takes the name of its sub-folder.
    - bookmarks from a browser without an SDRLink folder: a folder named after a list goes into that list; the rest goes into the list shown in the manager.
    - CSV file `nom;adresse;volume;liste;numéro` (name; address; volume; list; number), or `nom;adresse` (name; address), or a plain list of addresses: the list with the same name, otherwise the one with that number (created if needed); an unknown list name without a number creates a new list if there is room left; without a list column, the list shown.
    - a WebSDR already in its list is not added a second time. The final message gives the number imported per list.
    - the volume is taken from an SDRLink export (HTML or CSV); Firefox does not keep it.
- Starting favorites (since 1.83): the **HF** list (20 HF WebSDRs, each with its volume); the websdr.org, KiwiSDR and OpenWebRX directories remain available through **Find WebSDRs…**. See **Starting > First start**.
- If SDRLink starts on a blank page ("about:blank"), it opens the **Wessex** WebSDR straight away (since 1.66).

## Finding WebSDRs

The **Find WebSDRs…** button (WebSDR bar) queries three public directories:
- **websdr.org**;
- the official **KiwiSDR** list;
- **ReceiverBook** (OpenWebRX, WebSDR, KiwiSDR).

Duplicates are removed. The list is shown **sorted by distance from your position** (since 1.30).
- **Position (Grid locator)**: leave the box **empty** to use the **computer's position**, given by the Windows location service (GPS, Wi-Fi or network; **Settings > Privacy > Location** must be on, with "Allow desktop apps to access your location"). Or type your **locator** (JN18 or JN18du) or your **coordinates** (48.85, 2.35; 48,85 2,35; 48.85N 1.5W…). What you type is remembered for next time.
  - On the right, SDRLink shows the position used, as a locator: "typed position: JN18du" or "computer: JN18eu". A wrong position is shown in red.
  - **Computer's position**: empties the box and asks Windows for the position again.
  - Computer's position unknown (Windows location turned off) and nothing typed: distances start from the **centre of France**, as before 1.30; this is written in red.
- **Max distance from the current position** (1000 km by default; from the centre of France: France, Belgium, Luxembourg, Switzerland, northern Italy and Spain, western Germany, the Netherlands, southern England…). Increase or reduce as you like.
- **Filter**: free text (town, callsign, département…). **Type**: websdr.org, KiwiSDR, OpenWebRX…
- Receivers **already in favorites** (in any list) are not offered; the bottom of the window shows how many are hidden this way. KiwiSDR proxies (xxx.proxy.kiwisdr.com) with or without :8073 count as a single receiver.
- Click a column heading to sort by that column.
- **Country**: estimated from the name (country mentioned, French callsign F…/TK…) or, for France, from the GPS position. Empty if unknown.
- **Listen to selection** (or double-click): opens the receiver in SDRLink to try it.
- Tick the ones you are interested in, then **Add checked to favorites**: SDRLink asks which list to save them to. They can then be renamed in "Manage favorites…".

**First start**: SDRLink asks for the position (Windows, otherwise a blocking window: locator, coordinates or country), then puts every WebSDR **within 2000 km** in the last list, **"To sort"**, and opens the first WebSDR of the **HF** list. Details: see **Starting > First start**.

Internet access is required. If a directory does not answer, the others are still shown: the bottom of the window shows the result for each source.

## FreeDV auto (FreeDV RADE reception)

**FreeDV auto V1** button (WebSDR bar, after "Find WebSDRs…", since 1.24): automatic decoding of **FreeDV RADE** digital voice.
- **Click**: on / off (off at the start). **Right-click**: **RADE V1** (FreeDV 2, the current mode) or **RADE V2** (FreeDV 3, still under development); the button shows "FreeDV auto V1" or "V2".
- Colours: normal when off, **green** while listening, **orange** while decoded speech plays.
- When on, the audio being listened to is decoded all the time. As soon as a FreeDV signal is received (after 0.3 s of continuous decoding; 0.6 s before 1.56), the **raw audio is muted** and the **decoded voice** is played in the PC speakers. The status bar shows for example "FreeDV RADE V1: speech decoded (WebSDR, SNR 15 dB)", with the SNR kept up to date. 1.5 s after the end of the signal, the normal audio comes back. While transmitting, the decoded voice is muted.
- The audio is decoded **as received**, in the mode chosen by the operator: on USB if the rig or the WebSDR is on USB, on LSB if it is on LSB. A FreeDV signal listened to on the wrong sideband is not decoded (you hear the raw audio).
- **Only one receiver** is decoded, in this order:
  1. **the rig**: if Mute TRX is off and a rig sound card is chosen (REC's, right-click REC or Mute TRX); the rig volume must therefore be remotely controlled. During speech, listening to the rig on the PC is muted; the rig's own volume is not touched;
  2. **the WebSDR**, if Mute WebSDR is off: the page is set to volume 0 during speech (Mute WebSDR does not change);
  3. **ExpertSDR**, through its **TCI audio stream** (since 1.40; ExpertSDR's TCI server enabled, same port as for Mute ExpertSDR), then **HDSDR** (capture of the program's audio, **Windows 11** only since 1.40: on Windows 10 this capture only gives silence). Their raw audio **stays audible** under the decoded voice: muting a program in the Windows mixer would also mute what the decoder receives.
- **Speech volume** (since 1.45): while decoded speech plays, the **WebSDR volume** slider becomes **FreeDV volume** and sets the volume of the decoded voice, whichever receiver is decoded (rig, WebSDR, ExpertSDR or HDSDR). When the speech ends, it becomes WebSDR volume again and gets the WebSDR's value back. The two values are **separate**: the FreeDV volume can only be set during FreeDV speech, the WebSDR volume the rest of the time. The FreeDV volume is kept after a restart and is part of settings export and import (Configuration part). Before 1.45, the decoded voice was played at a fixed level.
- **Better decoding** (1.56), to do as well as FreeDV 2.4.1 (whose RADE receiver is the same, line for line): the audio is brought to 8 kHz by a real filter (before: a plain average, which distorted the signal at 44.1 kHz), the vocoder starts as in FreeDV 2.4.1 and is no longer reset at each resync, and the played speech keeps 250 ms ahead at start (before: 60 ms, and any delay over 300 ms was thrown away: the voice was **choppy**). At each end of speech the log writes "FreeDV : fin de parole (trous N, sauts M)" (gaps, skips).
- Speech is only played if the SNR is at least −8 dB (−5 dB before 1.56: fading dips chopped the voice): below that, the decoder can lock wrongly and would only output gibberish.
- **When off, FreeDV uses no resources**: the decoder is not even loaded. When on, it takes about 10 to 15% of one processor core.
- The decoder is FreeDV's (radae_nopy, by David Rowe and Peter B Marks, BSD licence; Opus FARGAN vocoder, BSD licence), the same as in FreeDV 2.4.1 and PhoneSDRLink. Tried live on 7 MHz in LSB (1.56).

## Digital modes: SSTV, FT8, CW, WEFAX… (reception)

**Digital modes** button (WebSDR bar, after "FreeDV auto", since 1.25): one button for all the decoders taken from PhoneSDRLink, plus WEFAX. Its text is the name of the chosen mode ("SSTV" at first).
- **Click**: on / off (off at first). Colours: normal when off, **green** when listening, **orange** while receiving (SSTV or WEFAX picture in progress, text or message decoded less than 2 s ago, Hell picture being written).
- **Right-click** (on the button or on the mode window): menu of the modes. **Left-click on a mode**: it becomes the button's mode and decoding starts. **Right-click on a mode**: the same, and the **settings** window of that mode opens; if it was already the chosen mode, only the settings window opens. At the bottom of the menu: **<mode> settings…**, **Clear the received text** (text modes), **Open the image folder**, **Reset the <mode> window** (only the window of the mode shown goes back to its original place and size), **Reset the windows** (every mode window goes back to its original place, bottom left, and its original size).
- **Automatic tuning** (since 1.38): choosing a mode in the menu tunes to **its usual frequency nearest** to the current one ("Digital modes" list of the Memories, chosen IARU region), with the receiver mode (USB, CW…), following the sync direction. For example around 7100 kHz: FT8 → 7074, RTTY → 7040, CW → 7030. Untick **Choosing a mode: go to its nearest frequency** in the same menu to stop it.
- **Separate window** and **full screen** (since 1.38), in the same menu: **Separate window (can go on another screen)** takes the mode window out of the page: it becomes a normal window, to place and resize wherever you want, for example on a **second screen**. **Full screen** puts it over the whole screen it is on; also **F11** or a **double-click** in the window, **Esc** to leave. Closing the separate window puts it back on the page (decoding goes on). Position, separate window and full screen are kept, even after a restart; **Reset the window** brings it back next to SDRLink.
- **Mode?** button (since 1.38), right after the digital modes button: **search for the mode being heard**. For **33 s at most** (the button turns orange with a countdown), the sound is tried at the same time with FT8, FT4, FT2, JS8, SSTV, WEFAX, RTTY, PSK31, CW and Olivia. An FT8, FT4, FT2 or JS8 message, an SSTV header or a WEFAX start tone give a sure answer at once; for RTTY, PSK, CW and Olivia, the decoded text is scored (callsigns, CQ, DE, 73, RST…). The recognised mode becomes the button's mode and its decoding starts, **without changing frequency**. Click again: stop the search. WSPR, JT9 and Hell are not searched (it would take several minutes). The decoders only run during the search.
  - **Several signals in the passband** (since 1.39): each clear signal gets its own CW, PSK and RTTY decoders, set to its frequency (up to 4 signals); a stronger signal next to it no longer prevents reading another one. The message gives the frequency of the recognised signal ("around 620 Hz").
  - **FT8 / FT4 slot rhythm** (since 1.39): even before any message is decoded, SDRLink recognises that all transmissions stop together at the end of each 15 s (FT8) or 7.5 s (FT4) slot. From this it works out the WebSDR's **sound delay**, gives it to the decoder (a delay of more than 2 s prevented any decoding) and waits one more slot to read a message (up to 20 s more). The decoder started afterwards keeps this delay.
  - **Which sound is analysed**: the same as the decoders', in this order: the rig (audio from the receive sound card, if set and the rig not muted), the WebSDR, ExpertSDR, HDSDR. **Mute WebSDR does not prevent the search**: the sound is taken in the page before the volume. If everything is muted, the search listens to the rig or the WebSDR; muted ExpertSDR and HDSDR give no sound.
  - **WSPR** is not searched: a transmission lasts almost 2 minutes and is only decoded once finished (2 to 4 minutes of listening). Choose WSPR in the modes menu.
- **Automatic frequency control**: CW, RTTY and PSK have their **AFC** (ticked at first, in their settings): the decoder follows the signal even slightly off or drifting. Olivia, Contestia and Hell find the signal in the audio themselves; FT8, FT4, FT2, WSPR, JT9 and JS8 decode the whole passband.
- Modes: **FT8**, **FT4**, **FT2**, **WSPR**, **JT9**, **JS8** (UTC slots: the PC clock must be accurate), **CW**, **RTTY**, **PSK31 / PSK63**, **Olivia**, **Contestia**, **Hell** (Feld Hell, Slow Hell, Hell X5, X9, FM Hell 105 / 245, Hell 80), **SSTV** (26 modes), **WEFAX** (weather fax, or amateur FAX). Only one mode decodes at a time; FreeDV auto can run at the same time.
- **Settings window**: an explanation of the mode (usual frequencies, columns shown), **highlight** (text modes: callsigns or texts to spot, separated by commas, highlighted in green) and the decoder settings, the same as in PhoneSDRLink: CW (tone, filter, speed, thresholds, AFC, AGC), RTTY (baud rate, shift, polarity, frequency, AFC, UOS, squelch), PSK (frequency, PSK31 / PSK63, AFC, squelch), Olivia and Contestia (tones, bandwidth, centre, reversal, search, sync), Hell (variant, frequency, squelch, tone swap, **Clear the screen**, **Save the picture**), JS8 (speed), SSTV (sensitivity, data loss, automatic saving), WEFAX (see below). **Default values** resets the mode's settings. Everything is applied at once and **remembered, even after a restart**, for each mode (like the chosen mode, the highlight and on / off).
- When on, a **window** is placed over the WebSDR page, at the **bottom left** at first, with the decoder state as its caption. Text modes: the latest lines, the newest at the bottom (FT8, FT4, FT2, WSPR, JT9, JS8: the two periods in two colours; CW, RTTY, PSK, Olivia, Contestia: a line stamped in UTC about every 70 characters). SSTV: the picture line by line. Hell: the scrolling writing strip. WEFAX: the bottom of the picture in progress.
- **Moving the window**: **long press** (0.4 s, the frame turns orange), then drag up, down, left or right, and release.
- **Resizing the window**: like a Windows window, drag an **edge** or a **corner** with the left button (the pointer becomes a double arrow; no long press needed). The window stays inside the page.
  - **SSTV** and **Hell**: the window's proportions are **fixed** (those of the picture); width and height change together and the decoded picture is **enlarged accordingly**, without distortion. In SSTV, when a picture of another format arrives (for example PD120, 640 × 496), the window keeps its width and takes the height of that format. If the enlarged window no longer fits at the bottom of the page, it moves up.
  - **Text modes**: free width and height; a taller window shows more lines. **WEFAX**: free too; a taller window shows more lines of the chart.
  - When the SDRLink window changes size, the mode window follows in proportion.
- Each mode has **its own window**: position and size are **remembered for each mode, even after a restart** (enlarging the CW window changes nothing in the SSTV window). **Reset the <mode> window** (menu) resets only the one of the mode shown, **Reset the windows** resets them all.
- **Original size**: SSTV, the picture fits in 42 % of the page width and height; text modes, 68 % of the page height (up to 74 characters wide); Hell and WEFAX, twice the height of the picture alone (Hell up to 92 % of the page width).
- The decoded receiver is chosen **as for FreeDV auto**, only one at a time: **the rig** (Mute TRX off and rig sound card chosen), otherwise **the WebSDR** (Mute WebSDR off), otherwise **ExpertSDR**, then **HDSDR**. The **audio is not muted**.
- **All receivers muted** (since 1.28): decoding **goes on** with the rig or the WebSDR (the one being decoded, otherwise the rig, otherwise the WebSDR) while the audio stays muted; FreeDV speech is then not played. A muted ExpertSDR or HDSDR cannot be decoded: Windows no longer passes on anything from a muted program.
- **SSTV**: the mode is recognised automatically from the VIS code: Robot 36 and 72, Robot 8, 12 and 24 B&W, Martin M1 to M4, Scottie S1 to S4 and DX, PD50, PD90, PD120, PD160, PD180, PD240, PD290, Wraase SC2-120 and SC2-180, Pasokon P3, P5 and P7. A picture picked up **midway** is also recognised, from the rhythm of its sync pulses. If the signal is lost, the picture waits for the "data loss" time (12 s at first) then stops. If the transmission **goes on past the bottom of the picture** (picture picked up midway, then the next one without a VIS code), the picture **scrolls up one line for each line received**, the newest at the bottom (since 1.28); at the end of the transmission, the saved picture is the one shown (the last lines received), so usually the whole next picture.
- **WEFAX**: tune **USB 1.9 kHz below the published frequency** (for example DWD 7880 kHz → 7878.1 kHz). Black 1500 Hz, white 2300 Hz. The picture starts at the **start tone** (IOC 576 or 288 recognised), the line start is aligned on the **phasing lines**, and it ends at the **stop tone**. Settings: lines per minute (60, 90, **120**, 240), IOC without start tone, wait or not for the start tone, stop tone, alignment, centre frequency, **slant correction** (in ppm, if the picture slants), **Start a picture now**, **End the picture and save it**.
- **SSTV** and **WEFAX** pictures of at least 16 lines are **saved as PNG** in `Pictures\SDRLink` (`SSTV_Robot36_20261107_101500.png`, `WEFAX_120-576_20261107_101500.png`; `_partiel` if the picture did not reach the end). **Hell**: with **Save the picture** (`Hell_<date>_<time>.png`).
- **When off, nothing runs** and the window is hidden.
- The decoders are those of PhoneSDRLink: ft8_lib (Kārlis Goba, MIT licence) for FT8, FT4 and FT2; Pawel Jalocha's MFSK library (the one in fldigi, GNU GPL) for Olivia and Contestia; the others written for PhoneSDRLink. WEFAX is written for SDRLink. They have been tried on test signals and recordings, **not yet on real signals received live** in SDRLink: your feedback is welcome.

## WebSDR volume

The audio row, always at the start of the row below the WebSDR bar, reads from left to right: the ⇄ button, Mute WebSDR, Mute TRX, Mute ExpertSDR, Mute HDSDR, then WebSDR volume, TRX volume on PC (since 1.45), TRX volume, ExpertSDR volume and HDSDR volume, each with its slider and its value in %. Mute TRX and TRX volume only appear if the rig volume is remotely controlled, Mute ExpertSDR and ExpertSDR volume only if ExpertSDR is running and answers (Windows audio or TCI), Mute HDSDR and HDSDR volume only if HDSDR is running, and ⇄ only if there are at least two audio sources to switch between. Missing controls leave no gap: the row closes up to the left. The **WebSDR volume** slider only sets the WebSDR audio, not that of Windows or other programs.
- It works on all WebSDR types. The audio starts without a click, even on UberSDR ("Click to start") and PhantomSDR ("Tap to enable audio"), since 1.20.
- The volume is **remembered for each favorite**: when you reopen a favorite, you get its volume back.
- WebSDRs that are not in favorites share a common volume, which is also remembered.
- An added favorite keeps the current volume. Export (HTML or CSV) includes the volume, and import restores it.
- **During FreeDV speech** (FreeDV auto, since 1.45), the same slider is called **FreeDV volume** and sets the decoded voice; it has its own value, kept apart. As soon as the speech ends, it becomes WebSDR volume again with the WebSDR's value (see FreeDV auto).

### The volumes at a glance (1.45)

| Slider | What it sets | When it is shown | Kept |
|---|---|---|---|
| **WebSDR volume** | the WebSDR audio (and both ears in diversity on two WebSDRs) | always, except during FreeDV speech | per favorite; one common volume for WebSDRs that are not favorites |
| **FreeDV volume** (same slider) | the decoded FreeDV voice | only during FreeDV speech | one value, in the settings |
| **TRX volume on PC** | the rig audio played again in the PC speakers | when "Also hear the rig on the PC" is ticked and Mute TRX is shown | one value, in the settings |
| **TRX volume** | the rig's own AF gain, over CAT | when the rig volume is remotely controlled | in the rig |
| **ExpertSDR volume**, **HDSDR volume** | the program's volume (Windows mixer or TCI) | when the program is running | in the program |

All the volumes kept by SDRLink are part of settings export and import.

**Windows volume mixer** (since 1.80): a single **SDRLink** slider sets all SDRLink sound (WebSDR, rig heard on the PC, FreeDV…). It is there as soon as SDRLink starts, even without sound. Before, the WebSDR sound appeared separately, under “Microsoft Edge WebView2”. SDRLink remembers the level of this slider; when closing, it puts the web engine back to 100 % so the volume of other programs using it (Teams…) is not changed.

**Sound card and boost of the WebSDR and the rig** (since 1.81): right-click **Mute WebSDR** (WebSDR sound) or **Mute TRX** (rig heard on the PC).
- **Sound card**: “Windows default output” (at first, as before) or a given card: headphones, virtual cable for OBS, Discord, a recorder or a decoder… The rest of the computer does not change. With a given card, SDRLink takes the sound of the WebSDR page (after volume, Mute, notch, DNR, EQ) and plays it itself on that card, with about 0.1 to 0.2 s more delay; the translation voice follows. FreeDV speech and the DIGI mode cable keep their output.
- **Sound boost**: 0 dB (none), +10 dB or +20 dB, for a sound that is too weak (mixer or OBS meters almost at zero). Peaks that are too strong are rounded off (soft clipping) instead of saturating.
- A card held **in exclusive mode** by another program (for example VoiceMeeter's cable) cannot be used: the status bar says so.
- ExpertSDR, ColibrinanoLink and HDSDR play their sound themselves: their card is chosen in their own settings.

**Lossless sound on UberSDR** (since 1.82): right-click **Mute WebSDR**, below "Sound boost". Ticked, every UberSDR page gets its sound **uncompressed** (the page's "Lossless" format instead of Opus) as soon as it opens, and the option stays ticked after a restart. On the first visit of an UberSDR site, the page is reloaded once to take this format. It uses more bandwidth: about twice as much on SSB, three times on AM and FM. Unticked, the open page goes back to normal sound (Opus). The other WebSDR types do not offer this choice.

**Volume linked to the WebSDR page** (since 1.82): the **WebSDR volume** slider and the volume slider of the WebSDR page move together. Moving one moves the other, and the volume is still kept per favorite. Right-click the WebSDR volume slider (or "WebSDR volume"): **Link to the WebSDR page volume**, ticked at first.
- Works with **websdr.org**, **KiwiSDR**, **OpenWebRX / OpenWebRX+**, **UberSDR** and **PhantomSDR**. On another page, SDRLink sets the volume itself as before.
- Both sliders are **at the same position**: 0 % = bottom of the page scale, 100 % = top of the scale (websdr.org -20 to +6 dB, KiwiSDR 0 to 200, OpenWebRX 0 to 150, UberSDR and PhantomSDR 0 to 100). 0 % mutes the sound.
- The top of the scale **amplifies** on websdr.org, KiwiSDR, OpenWebRX+ and PhantomSDR: at the same volume in SDRLink, these pages sound louder than in 1.81. The volume kept for each favorite does not change; just lower it once if needed.
- Volume set back by the page on its own (its cookies, while loading): SDRLink gives it its own volume again.
- Mute WebSDR, diversity, FreeDV speech and translation still mute the sound without touching the page slider.
- Unticked: SDRLink sets the volume alone, without touching the page slider.

**1 % steps** (since 1.47): on all these sliders (WebSDR / FreeDV volume, TRX volume on PC, TRX volume, ExpertSDR volume, HDSDR volume), one **wheel** notch, one **arrow key** or one **click** beside the thumb changes the volume by **1 %**. Before, the wheel moved by the number of lines set in Windows (often 3 or 6), and a click by 10 %. The thumb can still be dragged with the mouse to go fast.

## wfview (since 1.61)

wfview is the free remote control software for Icom rigs (and a few Kenwood and Yaesu rigs), connected by USB or remotely over the network. SDRLink drives the rig through wfview, which must be running and connected to the rig.
- **In wfview**: Settings > External Control, tick **Enable RigCtld** (port **4533** by default); leave the virtual serial port on "None".
- **In SDRLink**: Interface **wfview Client** (name since 1.86), **Host** 127.0.0.1 if wfview runs on the same PC as SDRLink, even when it is itself a client of a remote wfview server (otherwise the address of the PC running wfview), **Port** 4533 (the same as in wfview), then **Connect**.
- **Without a link** (since 1.86): 15 s after "Connect" (or at start with auto-connect), a help window opens. At the top, the **reason found** by SDRLink: wfview not running on this PC, port refusing the connection (RigCtld not enabled or another port), no answer (address, PC switched off, firewall), or port open but **no frequency** (wfview not linked to the rig: wfview server or rig switched off, network down). Then the things to check in wfview Client. The diagnosis is also written to the log.
- Functions: frequency, mode, PTT, transmit state, VFO B, preamp and power (if wfview handles them for this rig), as with Hamlib.
- **Mute TRX and TRX volume** set the volume of **wfview in the Windows volume mixer** (as for ColibrinanoLink), not the rig's AF gain, which does not change the audio wfview receives. They are available as soon as wfview plays audio; the volume is restored on disconnection.
- **Audio**: wfview plays the rig audio on the output chosen in its audio settings (for example the PC speakers) and takes the transmit audio from the chosen input. To use the rig audio in SDRLink (REC, FreeDV auto, digital modes, "Also listen to the rig on the PC"), set wfview's output to a **virtual audio cable** and choose that cable as the **rig sound card**. For TUNE or "PC microphone to the rig", set wfview's input to another virtual cable and choose it as the **rig transmit sound card**.

## Muting and rig volume

To the right of the WebSDR volume:
- **⇄** (small square button): switches the audio from one receiver to another among **Mute WebSDR**, **Mute TRX**, **Mute ExpertSDR** and **Mute HDSDR** (only those available: Mute TRX if the rig volume is remotely controlled, Mute ExpertSDR if ExpertSDR answers, Mute HDSDR if HDSDR plays through Windows audio):
  - nothing muted: one click mutes them all;
  - only one source active: it is muted and the next one is restored; each click moves to the next (WebSDR → TRX → ExpertSDR → HDSDR → WebSDR…);
  - everything muted: the first is restored; several sources active (but not all): all muted.
  - **Right-click** ⇄: tick the mutes that ⇄ ignores, **two at most** (or "None" to untick them all). A ticked mute is muted at once and stays muted; ⇄ then only switches between the remaining receivers. With four receivers, ticking two lets you switch between the other two only. When two are ticked, the others are greyed out: untick one to choose another. The choice is kept.
- Mute button colours: **green with white text** when the audio is passing (like the selected mode button), **red with white text** when it is muted, grey when muting is not available.
- **Sources remembered** (since 1.90): when it closes, SDRLink remembers which receivers you were listening to and restores them at the next start. The first time, only the WebSDR is heard. The rig is restored as soon as it is connected, if its volume is remotely controlled; when muted, its AF gain stays at 0 until you click Mute TRX, and comes back when SDRLink closes. ExpertSDR and HDSDR are restored only if they are already running when SDRLink starts.
- **Mute WebSDR**: mutes the WebSDR audio (red button); a second click restores it at the set volume.
- **Mute TRX**: mutes the **transceiver** audio by setting its AF gain to zero over CAT, then restores the volume on the second click. The audio is also restored on disconnection.
  - **Transceiver controlled by TCI** (since 1.57, right-click Mute TRX, unticked at first): Mute TRX and TRX volume go through the transceiver's **TCI server** instead of the rig interface (CAT, OmniRig, HRD, Hamlib…). For a **Brick SDR** or a **Hermes-Lite** run by **Thetis** (TCI server enabled in Thetis, version 2.10.2.2 or later), for ExpertSDR, or for any transceiver with a TCI server. SDRLink uses the standard TCI commands, common to all these programs: `volume:` in dB, from −60 dB (muted, Mute TRX) to 0 dB (100 %), and `volume;` to read the volume. **Since 1.60**, SDRLink preferably sets the **receiver 1 volume** (`rx_volume:0,0,` in dB): in Thetis, `volume` is the Master AF, which does not change the sound sent to the **VAC**; the receiver 1 volume also acts on the VAC (Brick SDR heard through the Thetis VAC). If the server does not know `rx_volume`, SDRLink keeps `volume`. The log says which one is used. **Transceiver TCI port…** (same right-click): server port, 40001 at first. The server must run on the same PC. The log says "Volume du poste par TCI : liaison établie" (link up) or "pas de serveur TCI" (no TCI server).
  - Since 1.57, the **Mute TRX** button stays shown (greyed out) as soon as the rig is connected, even if its volume is not remotely controlled: its right-click stays available. A click on the greyed Mute TRX points to this option.
  - **Also hear the rig on the PC** (since 1.23, right-click Mute TRX, unticked at the start): the audio coming from the rig on the **rig sound card** (the same as REC's, for example "USB AUDIO CODEC") is also played in the **PC speakers** (Windows default output), with a delay of a few hundredths of a second, **as long as Mute TRX is off**. Mute TRX on (by hand, by ⇄ or while transmitting): the PC goes silent too, and the audio comes back as soon as Mute TRX is released. Only works with the rig connected, when Mute TRX is shown; the choice is kept.
  - **Mute the TRX while hearing the rig on the PC** (since 1.68, just below, unticked at first): while listening on the PC is on, SDRLink sets the **rig's AF gain to 0** (its speaker goes silent) and the audio only comes from the PC. TRX volume keeps its value: the AF goes back to that level when listening stops, when the option is unticked or on disconnecting. Avoid it if the rig's audio output to the PC depends on its AF gain: the PC would go silent too.
  - **Turn the rig's Monitor off while hearing the rig on the PC** (since 1.74, just below, unticked at first): while listening on the PC is on, SDRLink **turns the rig's MONI off** if it was on, and **turns it back on** when listening stops (or on disconnection, or at the next start after a crash); never while transmitting. Useful when the rig AF is at 0: on an FT-2000, MONI on then makes a relay click at each switch to transmit. MONI is controlled through HamRadioLink (1.70 or later), HRD (if it offers the MONI button), TCI, Hamlib or direct CAT of recent Yaesu rigs (ML0); otherwise the log says "MONI : non pilotable".
  - No card chosen, or card missing: ticking the option opens the **Rig sound card** window (list of the Windows inputs) instead of an error message; Cancel changes nothing. **Rig sound card…** (same right-click menu) opens this window at any time. A card unplugged meanwhile is reported in the status bar; the audio starts again on its own when it comes back.
  - **Transceiver TCI port** (since 1.68, at the top of the **Rig sound card** window and in the REC right-click menu): for a rig that works in **TCI** (Thetis, ExpertSDR, SunSDR…), the rig audio comes **through the TCI server** instead of a Windows input. It is used wherever the rig sound card is used: listening on the PC, REC, diversity and the decoders (FreeDV auto, digital modes). Server used: the interface's one if the interface is **TCI** (host and port on the 2nd row), otherwise the **transceiver TCI port** on this computer (set by right-clicking Mute TRX or TRX volume).
  - **TRX volume on PC** (since 1.45): slider placed between WebSDR volume and TRX volume, shown only when this option is ticked (and Mute TRX is shown). It sets the rig's level **in the PC speakers**, from 0 to 100 %; 100 % is the fixed level of earlier versions. It touches **neither the rig** (TRX volume sets the rig's AF gain) **nor what the other features capture**: REC, diversity and the decoders (FreeDV auto, digital modes) each take the audio of the rig sound card directly, before this volume. Even at 0 % they get the full audio. The value is kept after a restart and is part of settings export and import (Configuration part).
  - The USB output of many rigs does not follow their volume knob (nor TRX volume): TRX volume on PC (or the Windows volume) sets what you hear on the PC. Do not make a rig's transmit input the Windows default output: this audio would go back into it (like the WebSDR audio).
- **Mute ExpertSDR**: only appears when the **ExpertSDR** software (2 or 3) is running and answers. It mutes and restores ExpertSDR's audio without going into ExpertSDR:
  - through the **Windows volume mixer** if ExpertSDR plays through Windows audio;
  - otherwise (audio coming out of the rig itself, MB1, or through ASIO) through the **TCI** `mute` command: you must then enable the TCI server in ExpertSDR (Options > TCI). SDRLink keeps a TCI link with ExpertSDR as long as it is running, even if the rig is connected some other way (HRD…): a mute or a volume set in ExpertSDR is also shown in SDRLink. A message explains this if the TCI server does not answer.
  - **Right-click** Mute ExpertSDR, or "WebSDR volume": ExpertSDR TCI server port (**40001** by default), to be set as in ExpertSDR. As long as ExpertSDR does not answer, Mute ExpertSDR and ExpertSDR volume are hidden and the status bar says to use "WebSDR volume".
  - If SDRLink muted ExpertSDR, the audio is restored when SDRLink closes.
  - **ColibrinanoLink** (since 1.59): when it runs on the same PC, it is handled like ExpertSDR: the buttons become **Mute ColibrinanoLink** and **ColibrinanoLink volume**, with the same actions (mute, volume, ⇄, mute while transmitting). The volume goes through the **Windows volume mixer** (ColibrinanoLink has no TCI server). Since **1.73**, with **ColibrinanoLink 1.39** or later, **Mute ColibrinanoLink** and ColibrinanoLink's own **Mute** key are one and the same (local Windows message): muting in one shows in the other, also in **exclusive mode** (minimum latency), where only the volume stays unavailable. With an older ColibrinanoLink, Mute goes through the mixer and the controls stay hidden in exclusive mode. If ExpertSDR runs at the same time, the buttons keep the ExpertSDR name and control both. ColibrinanoLink is not offered as a reception for FreeDV or diversity (ExpertSDR TCI audio only).
- **Mute HDSDR**: only appears when the **HDSDR** software is running (on the same PC), whether it is connected to the rig through HRD, OmniRig or otherwise. It mutes and restores HDSDR's audio in the **Windows volume mixer**, without touching HDSDR or its CAT link, and without any extra COM port. ExpertSDR and HDSDR can run at the same time: each has its own Mute and volume.
  - HDSDR must play through Windows audio (MME or WDM output, the usual setting). If its reception is stopped or its audio goes out through ASIO, Mute HDSDR stays grey, HDSDR volume shows "—" and clicking Mute HDSDR explains this in the status bar.
  - A mute or a volume set in the Windows mixer is also shown in SDRLink (read again every 3 seconds).
  - If SDRLink muted HDSDR, the audio is restored when SDRLink closes.
  - **Right-click** Mute HDSDR: colour when muted / sound on.
- **TRX volume**: sets the transceiver volume (AF gain, in %). The slider also follows the rig's knob: it is read back about every 2 seconds.
- **TRX volume** and **Mute TRX** are only shown if the rig volume is remotely controlled (rig connected, and an interface that allows it).
- **ExpertSDR volume** (to the right of TRX volume): ExpertSDR volume, through the Windows mixer or through TCI (`volume:` from −60 to 0 dB), like Mute ExpertSDR. Shown when ExpertSDR is running; greyed out as long as neither path answers.
- **HDSDR volume** (to the right of ExpertSDR volume): HDSDR volume in the Windows mixer (0 to 100 %). Shown as soon as HDSDR is running, it disappears when HDSDR is closed; greyed out as long as HDSDR does not play through Windows audio.

Commands used (checked against the Yaesu CAT manual and Hamlib):
- **Yaesu**: `AG0nnn;`, from 000 to 255.
- **Kenwood**: `AGnnn;` or `AG0nnn;` depending on the model, detected automatically. From 000 to 255.
- **Elecraft**: `AGnnn;`, from 000 to 250 (K3, KX3, KX2) or from 000 to 060 (K4).
- **Icom / Xiegu**: CI-V `14 01`, value from 0000 to 0255.
- **TCI**: `volume:` from −60 to 0 dB.
- **HRD**: "AF gain (main)" slider in HRD Rig Control (otherwise "AF gain" or "Volume"), via `get/set slider-pos`. It is looked up on connection, and again when you change rig in HRD (FT-2000, FTdx10, FTdx5000…) without reconnecting SDRLink; the log shows this with the line "HRD curseur volume …". If HRD has no volume slider for the rig, TRX volume and Mute TRX are hidden and the log lists the available sliders.
- **Not available** with Yaesus using the old binary protocol (FT-100, FT-600, FT-650, FT-736R, FT-747GX, FT-757GX/GXII, FT-767GX, FT-817/818, FT-840, FT-847, FT-857, FT-890, FT-897, FT-900, FT-920, FT-990, FT-1000/1000D/1000MP: no command), with older Icoms and Kenwoods that do not know the command (detected automatically) and with OmniRig (no volume control): TRX volume and Mute TRX are then hidden.

## Dark mode

The **Dark mode** box, to the right of "Open log", switches the whole interface to dark colours: window, title bar (Windows 10 20H1 and later, Windows 11), lists, buttons and favorite manager. The WebSDR page keeps its own colours.
- **At the first start** (since 1.83), dark mode is on, with a black background (0A0A0A); in light mode, the starting background is bluish (D4E4F5).
- Frequencies, PTT and mode buttons take lighter shades, readable in low light.
- Settings greyed out while connected remain readable.
- **Palette**: the small multicoloured square to the right of "Dark mode" opens a choice of background colours: 64 shades, in two halves of 32 on either side of the button (neutral and cool shades on the left, warm shades on the right).
  - In dark mode: dark shades only (blacks and graphites, bluish greys, night blues, teal and dark greens; purples, plums, burgundies, very dark reds, browns, olives).
  - In light mode: light shades only (whites and pearl greys, blues, aqua, soft greens; lavenders, pinks, salmon, creams, pale yellows, sands, beiges).
  - **Your own colour** (below the palette): type the **Red**, **Green**, **Blue** values (0 to 255) then **Apply** (or Enter); the "Text" preview shows the background with this mode's text colour, so you can check it stays readable. **Other colour…** opens the Windows colour picker. The boxes are filled in with the current colour.
  - The rest of the interface (fields, buttons, borders) adjusts automatically. "Default" returns to the original colours.
  - The choice is remembered separately for dark mode and light mode.
- **Look ▾** (since 1.33), to the right of the palette: the style of all the buttons, chosen from a menu. The buttons keep exactly their size and place; only the drawing changes.
  - **Classic**: the usual style (default before 1.83).
  - **Win3.11**: grey, black frame and period bevel, for fun.
  - **AI Neon**: dark glass (pearly in light mode), cyan-violet gradient outline, glow on hover. Starting style since 1.83.
  - **Modern**: flat, slightly rounded corners, Windows 11 style.
  - **Glass**: shiny blue buttons with a highlight.
  - **Terminal**: black background, phosphor-green text, inverted when pressed.
  - **Metal**: brushed aluminium with a slight bevel.
  - **Resize keeping the proportions** (since 1.58, at the bottom of the menu; ticked at first since 1.83): the window keeps the **width / height ratio of the screen** when you drag an edge or a corner, and **all its content follows its size**: text, buttons, lists, spacing and the WebSDR page. You get the full-screen view, only smaller, with the rows of buttons wrapped at the same places. In full screen, everything is back to 100%. The window does not go below 30% of the screen. The option only works in the normal view (not reduced, mini or PTT); "Text size…" and the zoom chosen for each WebSDR add to it. At about 50% of the screen or less, the text becomes very small (Windows button borders and check boxes do not shrink) and a row may wrap rather than be cut. Unticked: same behaviour as before.
  - **Prevent the computer screen from going to sleep** (since 1.66, below the previous line, unticked at first): while SDRLink is open, Windows no longer turns the screen off, no longer puts the computer to sleep and no longer starts the screen saver (turned off for the session only, no Windows setting is changed). Unticked, or SDRLink closed: sleep comes back exactly as before ticking. The choice is kept at the next start.
  - Meaningful colours stay visible in every look (PTT while transmitting, active mode, Scan, REC, colours chosen by right-click); the look follows dark or light mode and the palette. The choice is kept at the next start and is included in the settings export.
- **Control panel** (since 1.35), right after Look: each click moves the **control panel** (from the "Interface:" row down to and including the Mute row) from the **top of the window** to **below the WebSDR page**, and back. The button always keeps the same name. The **status bar stays at the very bottom**. The page is not reloaded (the audio goes on). The reduced and mini views also work with the panel at the bottom (reduced: the page at the top, then Sync, PTT and WebSDR/Mute). The position is kept at the next start and is included in the settings export.

## Button colours (right-click)

Right-clicking most buttons offers their **background colour**. If the button already had a right-click menu (PTT, Memories, SDRLINK cable, Mute ExpertSDR…), that menu is kept and the colours are added at the end.
- **One choice** ("Button colour"): Open log, Look, Control panel, Text size, Scan setup, QSY, Save, Memories, Go, Back, Reload, Add to favorites, Remove from favorites, Manage favorites, Find WebSDRs, Import/Export, ⇄.
- **Two choices, one for each state**:
  - **Connect**: when connected / when disconnected / when the rig is not answering yet (orange by default);
  - **SDRLINK cable**: when on / when off;
  - **Scan**: scan stopped / while scanning;
  - **Reset WebSDR**: Auto off / Auto on ("Auto Reset WebSDR");
  - **PTT**: when receiving / when transmitting (PTT on);
  - **RIG** and **WEBSDR** (frequency and mode): background colour / text colour (when transmitting, RIG always turns red);
  - **USB, LSB, AM, FM, DIGI, CW**: selected mode / other modes (the choice applies to all six buttons);
  - **Mute WebSDR**, **Mute TRX**, **Mute ExpertSDR**, **Mute HDSDR** (each its own): muted / sound on. An unavailable Mute stays greyed out.
  - **Auto notch (DNF)**: notch off / on (since 1.41; the former single colour applies to both until they are chosen);
  - **Mode?**: idle / while searching (since 1.41);
  - **Diversity**: off / measuring the delay / locked (since 1.41);
  - **EQ**: equalizer off / on (since 1.54; green by default when on);
  - **Translation**: off / on (since 1.62; green by default when on, orange when Google's daily quota is used up);
  - **digital modes** button (SSTV, FT8…): decoding off / on / signal being received (since 1.41).
- **FreeDV auto** has no colour setting: its right-click switches straight between RADE V1 and V2, without a menu.
- Colours offered: **Default** (the original colour, which follows dark mode and the palette), navy blue, blue, sky blue, teal, green, red, burgundy, purple, pink, brown, grey, black, yellow, orange, white, or any colour with **Other colour…**.
- The text turns black on light colours and white on dark ones; a border outlines the button.
- The choices are kept, including when switching between light and dark mode.
- The REC button keeps its own menu (sound card and colour, see "Recording (REC)").

## Language

The **Language** menu, on the 2nd row, changes the language of the whole interface, immediately and without restarting. The choice is kept.
- **At the first start** (since 1.83), the language is taken from the **country** chosen in the position window (otherwise the Windows language): see **Starting > First start**.
- Languages: French, English, German, Spanish, Italian, Dutch, Portuguese, Polish, Czech, Slovak, Slovenian, Croatian, Hungarian, Romanian, Bulgarian, Greek, Swedish, Danish, Norwegian, Finnish, Estonian, Latvian and Lithuanian.
- Languages other than French and English are translated from English. Any missing text is shown in English.
- The diagnostic log stays in French.
- To correct a translation: file `lang\<code>.txt` (English text, tab, translation), then `tools\langgen.ps1` and rebuild.

## Synchronisation

- **Both ways** / **Rig → WebSDR** / **WebSDR → Rig** / **Off**
- When you choose **Both ways** or **Rig → WebSDR**, the WebSDR is immediately re-tuned to the rig's frequency.
- When you choose **WebSDR → Rig**, it is the rig that immediately tunes to the WebSDR's frequency and mode.
- **When SDRLink starts, the rig never changes** frequency or mode: in Both ways or Rig → WebSDR, it is the WebSDR that tunes to the rig; in WebSDR → Rig or Off, nothing changes. Likewise, for the 8 seconds after a page loads or the rig connects, a change made **by the page alone** does not control the rig: a page that is still settling sometimes reports its old frequency, or moves elsewhere by itself (UberSDR on a first visit); it is put back on the rig. On the other hand, **a click, a key or the mouse wheel of the user in the page** is followed at once (since 1.20): you can click in the waterfall as soon as the page is tuned to the rig, and the rig follows in about 0.2 second. On Twente, it is the frequency scale under the waterfall that sets the frequency, not the waterfall.
- In **Both ways**, the **rig is the reference**: if the WebSDR stays off frequency for more than 3 seconds, it is re-tuned to the rig. This happens if a setting is lost or if the page is slow. In "Rig → WebSDR", on the other hand, you can move the WebSDR away from the rig (mouse wheel or click in the waterfall): it is only re-tuned at the next VFO movement.
- **OpenWebRX with several profiles** (one profile per band, e.g. "HF_7MHz", "VHF_144-146MHz"): if the requested frequency is outside the active profile, SDRLink automatically switches to the profile that covers it, based on its name, then sets the frequency. The profile change applies to all listeners of that receiver, just as when done by hand.
- **WebSDR offset (Hz)**: added to the rig frequency on the WebSDR side (transverter, calibration error…)
- **◀ Back** (WebSDR bar): returns to the previous page, like a browser's back arrow. Useful after following a link, for example in a WebSDR directory.
- **Changing WebSDR without the rig** (since 1.28): when the rig is disconnected, or sync is **Off** or **WebSDR → Rig**, the new WebSDR (favorite, address, link, **◀ Back**, **Reload**) takes the **frequency and mode** of the one you just left; if it moves elsewhere by itself while it settles, it is put back. Rig connected in Both ways or Rig → WebSDR: the rig sets the frequency, as before.
- If the rig is in DATA-U and the WebSDR in USB, SDRLink does not change the rig's mode (same family).
- **Sync Off: the WebSDR only** (since 1.32). The **kHz** box with **QSY**, recalling a **memory** (Memories button, Mem list of the frequency keypad), the **scan** (frequencies or memories) and the **mode buttons** (USB, LSB, AM, FM, DIGI, CW) only tune the WebSDR: the transmitter's frequency and mode do not change. The mode buttons light up from the WebSDR's mode, and the WebSDR's frequency is the one taken by **Save**, "Store the current frequency", the Mem list and scan resume. The mouse wheel on the RIG frequency still tunes the rig alone.

## PTT button

The large **PTT** button, to the left of "RIG", puts the rig into transmit over CAT: one click to transmit (the button turns red, "● TX"), a second click to return to receive. It is the equivalent of HRD's MOX button.
- **Transmission seen whatever starts it** (since 1.56): the button also turns red "● TX" when the rig transmits through its **VOX** (for example with FreeDV), the foot switch, the microphone or another program; the RIG frequency turns red. SDRLink reads the rig's transmit state all the time (before 1.56: only when "Mute WebSDR while transmitting" was ticked). The remaining time of the TX safety delay is only shown for a transmission started by this button. If the rig stops answering CAT while transmitting (RF in the cable, another program on the same port), SDRLink cannot see it.
- It sends `TX1;`/`TX0;` to Yaesus, `TX;`/`RX;` to Kenwoods and Elecrafts, `1C 00` to Icoms, `trx` over TCI.
- With OmniRig, it acts on the `Tx` property; with HRD, on the MOX button.
- The audio of the chosen receivers (the WebSDR and, depending on the right-click menu, the rig, ExpertSDR, HDSDR) is muted as soon as you click, even if the rig does not report its transmit status (if "Mute WebSDR while transmitting" is ticked).
- For safety, if you disconnect or close SDRLink during a transmission started with this button, the rig goes back to receive.
- **TX safety timeout** (right-click PTT): Off, 30 s, 1, 2, 3, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50 or 55 min.
  - While transmitting, the button shows the time remaining ("● TX 1:45").
  - When it expires, SDRLink returns to receive and says so at the bottom of the window.
  - This timeout applies to transmissions started with SDRLink's PTT button, not the footswitch or the microphone.
- **Floating PTT key when SDRLink is no longer visible** (since 1.75, right-click PTT, unticked at first): as soon as SDRLink's PTT button is no longer visible (window minimised or covered by another program), a plain PTT key, with no border and nothing around it, appears in a **screen corner** and stays **on top**; it disappears when SDRLink is visible again. Clicking it does exactly what the PTT button does (transmit / receive, safety timeout, time remaining, chosen colours) and does not take the keyboard away from the current program. The corner is chosen in **Screen corner of the floating PTT key**: top or bottom, left or right (bottom right at first), on SDRLink's screen, without covering the taskbar. Right-clicking the floating key gives the same two settings. Since 1.89, the box is also in the **right-click menu of a round button** of the page (share, +, −), so that it can be ticked in WebSDR page only view; and clicking the key with no rig connected shows **"Rig not connected"** on it for 3 s.
- **PC microphone to the rig** (since 1.51, right-click PTT): the PC microphone is sent to the **rig transmit sound card**, with no window and nothing played back on the PC.
  - **PC microphone**: the microphone to use (Windows inputs). **Rig transmit sound card**: the PC output connected to the rig's modulation / USB input, **the same as Tune's** (changing it on one side changes it on the other). The box **PC microphone to the rig ("microphone" → "card")** turns it on or off; it is not ticked at first, and the choice is kept after a restart.
  - The microphone stays available to other programs: Windows shares it, SDRLink does not take it for itself.
  - The audio goes out continuously, as is (no notch or DNR), with about 20 to 40 ms of delay. The rig only transmits it when transmitting (SDRLink's PTT, footswitch, mic PTT, VOX), and only if its **modulation source** is USB / rear (DATA, "REAR"). With the rig's VOX set on USB, room noise may trigger it.
  - During **Tune**, the microphone is silent: only the tone goes out.
  - The level is set in Windows (microphone level) and on the rig (USB / DATA input gain).
  - **Microphone 10-band equalizer, noise gate, compressor / limiter…** (since 1.54, same right-click): see "10-band equalizer" below.
- **Transmitting without modulation** (seen on an FTdx10): CAT PTT does put the rig into transmit, but the transmitted audio depends on the rig's **modulation source**. If it is set to the rear connector or USB ("REAR", often the case for FT8), the microphone is not transmitted. On the FTdx10, check in the transmit settings menus (TX AUDIO) the SSB modulation source (MOD SOURCE: MIC) and the mic gain. Other programs that key the rig over CAT, such as WSJT-X, behave in the same way.

## TUNE button (since 1.49)

The **TUNE** button, at the end of the PTT row (after the Always on top / PTT view boxes), same shape as PTT and aligned with it, transmits a **1500 Hz tone** to adjust an antenna tuner or an amplifier.
- **Click**: transmit over CAT (like PTT) and tone sent to the **rig transmit sound card**; the button turns red and counts the seconds ("● TUNE 8"). Second click, click on PTT, or end of the duration: the tone stops (without a click) and the rig returns to receive. If PTT was already transmitting before Tune, it stays so. With **Rig VOX** (right-click), SDRLink sends no PTT: only the tone goes out, and the rig's VOX keys the transmitter (no CAT link needed).
- **Right-click**: the **rig transmit sound card** (PC output connected to the rig's modulation / USB input; the same as for the PC microphone to the rig, since 1.51), the **tone level** (small window always in front, to the left of the Tune menu which stays open, OK goes back to the menu: slider and box from 1 to 100 %, in steps of 1: wheel, arrows or typed value; applied at once, even while transmitting; 5 % at first), the **duration** (5, 10, 15, 20, 30, 45 s or 1 min; 10 s at first) and the colours.
- The rig must take its modulation from USB / the rear (DATA, "REAR") to transmit the tone; set the power on the rig before tuning.

## Muting while transmitting

Tick **"Mute WebSDR while transmitting"** (on by default): while the rig is transmitting, the receivers' audio is muted so you do not hear yourself. The **● TX** indicator is then shown in red next to "RIG". Untick it to keep the audio while transmitting.

**Receivers concerned** (since 1.19): **right-click** the box to tick those muted while transmitting. All are ticked at the start:
- **WebSDR**: audio of the page. Since 1.85 the audio is muted both by the page's speaker and by the volume inside the page (like **Mute WebSDR**): for some users, muting the speaker alone let the audio through and caused feedback. Nothing changes when the box is unticked;
- **Rig**: since 1.74, no longer in the list: the transmitting rig does not receive, so its AF is no longer set to zero when transmitting (the command switched a relay for nothing); its listening on the PC is not muted either (the abrupt cut of the hiss sounded like a click): the rig goes silent by itself while transmitting;
- **ExpertSDR**: through the Windows volume mixer, otherwise through the TCI link (like Mute ExpertSDR);
- **HDSDR**: through the Windows volume mixer (like Mute HDSDR).

The menu stays open so you can tick or untick several receivers; the choice is kept. A receiver that is not there (program closed, rig volume not remote-controlled) is simply ignored. While transmitting, the Mute buttons of the muted receivers turn red. A receiver **already muted by hand** before transmitting is left alone: it stays muted afterwards. Unticking a receiver (or the box) while transmitting restores its audio at once. When SDRLink closes, everything it muted is restored.

**"restore after (ms)"** (1000 by default): WebSDR audio arrives 0.5 to 2 s late, so it still contains the end of your transmission after you release the PTT. This delay applies to **all** the muted receivers: they are restored together at the end of the delay. Increase this value if you hear the end of your overs; set 0 to restore the audio immediately.

Reading the transmit status, depending on the interface:
- Yaesu: `TX;` command
- Kenwood/Elecraft: `IF;` command
- Icom: CI-V command `1C 00`
- OmniRig: `Tx` property
- TCI: `trx` message
- HRD: `MOX`, `TX`, `PTT` buttons (and `VOX`, see below)

If the rig does not provide this information, the log says so and the audio is never muted.

**With HRD, the footswitch or microphone PTT is not always seen.** HRD's IP server has no "transmit status" command. With the FT-2000, the MOX button only changes if you click it in HRD. With the footswitch, only the VOX button changes state. The **"TX detection (HRD)"** menu offers two choices:
- **MOX/TX/PTT buttons**: transmit only if one of these buttons is pressed.
- **MOX/VOX/TX/PTT buttons**: in addition, SDRLink reads the value of the VOX button on connection, then treats any other value as transmitting.
  - Connect while the rig is in receive.
  - HRD takes about 1 s to update this button.
  - Avoid this if you actually use the rig's VOX.

Changing the choice automatically reconnects to HRD.

**Fastest solution if the rig is shared through virtual ports** (com0com + hub4com, HRD on one port): connect SDRLink as **COM port (direct CAT)** on another virtual port of the share, with HRD still open. SDRLink then queries the rig directly (`TX;` command), without going through slow HRD.

## Mode buttons

The **USB, LSB, AM, FM, DIGI, CW** buttons, to the right of the WEBSDR frequency, change the mode of the rig **and** the WebSDR at the same time. The button of the current mode is green.
- **"Sync mode" unticked** (since 1.69): the mode buttons, the mode of a memory or a scan and a mode change in the WebSDR page only set **the WebSDR**; the rig's mode is not touched, and the rig's mode is not passed to the WebSDR either. The buttons then light up from the WebSDR's mode.
- **DIGI**: the rig's data mode (PKT, DATA, USB-D… depending on the brand), USB or LSB on the WebSDR side. Clicking DIGI again while it is lit toggles between **DIGI U** (DATA-USB) and **DIGI L** (DATA-LSB).
- **CW**: clicking CW again while it is lit toggles between **CW U** (normal CW) and **CW L** (CW-R). WebSDRs have only one CW mode. Over TCI, there is only one CW mode.
- Icom in direct CAT: DATA mode cannot be controlled through this interface; DIGI puts the rig in USB or LSB.
- **FM squelch** (since 1.64): **right-click FM** = small window with a slider from **0 to 10** (one wheel notch = one level), kept in the settings (FmSquelch). 0 = always open. It mutes the speaker while the WebSDR only gives noise and opens again as soon as a station comes in; the higher the level, the stronger a station must be. The page does not give the RF level: it is a noise squelch on the audio, like in an FM rig (opens on a recognised voice or when the noise clearly drops under a carrier, even unmodulated; opens in 0.1 s, closes after 0.6 s without signal). It only works when the **WebSDR is in FM**; the SDRLINK cable, the decoders and the translation always receive the sound. Not on the second WebSDR of diversity. Setting: start low and go up until the noise is cut.
- **Mode per band** (since 1.52, like PhoneSDRLink): when you move into another amateur band (160 m to 6 m, 4 m in region 1, 2 m, 70 cm, and the extended 27 MHz band) with the wheel, a typed frequency, the frequency keypad, a click in the WebSDR page or the rig's dial, SDRLink sets the **mode kept for that band**, otherwise its usual mode: **LSB** on 160, 80 and 40 m; **USB** on 60 m and from 30 m up, up to 2 m and 70 cm (choose FM once in the band to have it kept there); **AM** on 27 MHz. The mode you choose in a band (mode button, WebSDR page, rig) is **kept for that band** and used the next time (BandModes setting). **Within 0.5 MHz of a band** (e.g. 6800 kHz, 0.2 MHz below 40 m), it is the mode of that band, as if you were in it (the nearest band if there are two). Nothing changes within the same band (margin included) or further from the bands; a recalled memory keeps its mode; a scan with its own mode keeps it; in a digital mode (DIGI, RTTY: WSJT-X changing band…) or while a decoder runs, the mode is not touched. A **new memory** also suggests the mode of the band of the typed frequency, as long as you have not chosen the mode yourself.

## SDRLINK cable (WebSDR audio to WSJT-X…)

The WebSDR audio is copied **all the time, in every mode**, to a virtual audio cable. The other end of the cable, named **SDRLINK**, appears in the list of **audio inputs** of WSJT-X, JTDX, fldigi…
- The copy is not affected by **Mute WebSDR**, volume at 0, muting while transmitting or the notch: you can decode without hearing the WebSDR.
- **A virtual cable driver is required.** SDRLink cannot create a cable itself: Windows requires a signed driver for that. Install **VB-CABLE** from VB-Audio, free: **SDRLINK cable ▾** button › "Download VB-CABLE".
  - If VB-CABLE is already used for something else, VB-Audio also offers additional cables ("VB-CABLE A+B", "C+D").
- **SDRLINK cable ▾ button** (2nd row):
  - choice of the output that receives the audio (the "playback" end of the cable, e.g. "CABLE Input"), or **Off**;
  - **Name the other end of the cable "SDRLINK"**: renames the "recording" end ("CABLE Output") to `SDRLINK`, as the Windows Sound panel does. Windows asks for administrator permission. Then restart WSJT-X and choose the **SDRLINK** input.
- Automatic choice: the cable whose other end is called SDRLINK, otherwise a VB-Audio cable that has kept its original name (CABLE Input, CABLE-A Input…). A cable already renamed, the speakers or a radio's sound card are **never** picked automatically. Choosing them by hand requires confirmation.
- Never choose a radio's **transmit** sound card (e.g. "Emission FT2000"): the WebSDR audio would be transmitted.
- If the status bar says "output already used in exclusive mode", another program has reserved the cable. In the Sound panel, open the cable's properties, Advanced tab, and untick "Allow applications to take exclusive control of this device". Otherwise, close that program.

## Keyboard shortcuts and hidden buttons (since 1.87)

**Shortcuts** button (2nd row, after **SDRLINK cable ▾**): it opens the **Shortcuts** window (non-blocking). The **Keyboard shortcuts on** box, at the bottom of the window, turns them on or off (ticked at first).

The window shows the list of SDRLink commands, sorted by row of the window (Interface, Language, Sync, PTT and frequencies, WebSDR, audio, WebSDR page).

In the window:
- **Set a shortcut**: double-click the command (or Enter, or **Set shortcut…**), then type the keys together, for example Ctrl+Alt+P, Ctrl+Shift+S or F5. Esc cancels; Del or **Clear shortcut** removes it. If the shortcut already belongs to another command, SDRLink asks whether to take it from that command.
- **Refused shortcuts** (the reason is shown in red):
  - a key alone or with Shift, which is used to type in the kHz and address boxes: Ctrl or Alt is needed, or a key F2 to F24;
  - Windows shortcuts: Windows key, F1, F10, Alt+F4, Ctrl+F4, Alt+Tab, Alt+Esc, Ctrl+Esc, Ctrl+Shift+Esc, Ctrl+Alt+Del, Alt+Space, Alt+Enter, Print Screen, Ctrl+Alt+arrows, and the copy-paste and typing ones (Ctrl+A, C, V, X, Z, Y, Ctrl+Ins, Ctrl+Backspace, Ctrl+Del, Ctrl+left or right arrow, Ctrl+Home or End);
  - Ctrl+Alt+key when it types a character on the keyboard in use (like AltGr: €, @, #, ~…);
  - a shortcut already taken by Windows or by another open program (checked when it is learnt).
- **Hide a button**: tick the box in front of the command. The button disappears at once from the main window; the command can still be used with its shortcut.
  - Always shown: Connect, PTT, Shortcuts, Mute WebSDR while transmitting, the Mute buttons, Reduced, Mini and PTT view, Always on top.
  - Commands without a button (sync, frequency one step, next step, volume, page zoom, go to the kHz box…) only have a shortcut.
  - Buttons that open a menu where they stand (Look, Import/Export, SDRLINK cable, palette, last memories) can be hidden but have no shortcut.
- **Reset the display**: shows all hidden buttons again; the shortcuts are kept.

Good to know:
- shortcuts work while the SDRLink window is in front, WebSDR page included; not in the other windows (frequency keypad, Memories…) nor in other programs;
- a key held down repeats only the frequency, step, volume and zoom; PTT, TUNE and the boxes toggle only once;
- shortcuts and hidden buttons are part of the settings (Import/Export included).

## The voice (since 1.90)

**Voice** button (2nd row, after **Shortcuts**): SDRLink speaks, so that it can be used without looking at the screen. The voice is off at first: tick **Turn the voice on**. Everything happens on the PC, without Internet. The button is **red** when the voice is on; **right-click** it to choose its two colours, voice off and voice on.

- **Voice**: the Windows voices in SDRLink's language and, in French only, **F5PBG**, a real recorded voice supplied with the program (1931 words: announcements, windows, menus, languages, sound card names). When it lacks a word (very technical term, proper name), the Windows voice says the whole sentence. No voice in the list: Windows Settings > Time & language > Speech > Add voices.
- **Speed**, **Volume**, **Sound output**: the rig's transmit sound card and the virtual audio cable are refused.
- **I use headphones**: the voice also speaks while transmitting. Without this box it goes silent as soon as the rig transmits, because the microphone would pick it up. During a recording (REC) it only answers your commands.
- **Announcements**, one box each: frequency once it stops moving, band, mode, start of transmission (with headphones only; the return to receive is never spoken), WebSDR ready, messages of the bottom line, button or box reached with Tab, and "SDRLink" when you pick it in the **Alt+Tab** list. During a scan the frequency is only said when the scan stops on a signal. A kind of message hidden in the bottom line is not spoken either.
- **Commands**: double-click to try. The keys below are suggested the first time the voice is turned on, except those you already gave to something else; **Change a key…** opens the **Shortcuts** window, "Voice" group.

| Key | SDRLink says | Key | SDRLink says |
|---|---|---|---|
| F5 | the frequency | F12 | nothing: it goes silent |
| F6 | the mode | Shift+F5 | the list of keys |
| F7 | the WebSDR volume | Shift+F6 | the UTC time |
| F8 | which WebSDR is open | Shift+F7 | headphones, yes or no |
| F9 | the rig status | Shift+F11 | the last sentence again |
| F11 | everything | Ctrl+F12 | voice on or off |

These keys work when the SDRLink window is in front; with the voice off they keep their usual role (except Ctrl+F12).

### Every window, from the keyboard

A window that opens says its title. Inside it, **Tab** moves forward, **Shift+Tab** moves back, and SDRLink says each button, box or field with its state. A **yellow frame** surrounds it on the screen; it goes away after 30 seconds without a key or when another program comes to the front. The **arrow keys** change a value or move through a list or a menu; **Space** presses the chosen button; **Esc** closes the open menu or window, even with the voice off; in a submenu it first goes back to the previous menu. In the WebSDR page, where Tab goes on without being spoken, **Esc** brings you back to **Mute WebSDR**. The order "close the window" also closes it. SDRLink messages waiting for an answer are read in full. A key hidden by dots is never spoken. The box **Button or box reached with Tab** turns all this off.

When the voice is on, the **+** and **−** keys replace the mouse:

| Where | + | − | + + (twice in a row) |
|---|---|---|---|
| Main window, on the element reached with Tab | left click | right click | a single click |
| Main window, on a slider or a number | increases | decreases | |
| Menu or drop-down list | up | down | runs the line |
| Other window | previous element | next element | presses, ticks, opens |
| List, slider or number in a window | up or increases | down or decreases | in a list: like a double-click |

- **PTT** and **TUNE** need a second + within 4 seconds: SDRLink says so, and does not transmit on the first one.
- If the yellow frame has gone, the first press only says where you are.
- In a field where you type, only the + and − of the **numeric keypad** act; those of the main keyboard are typed.
- **Tab** leaves a list or a slider.

### With a screen reader or HamRadioLink

- **NVDA, JAWS or Narrator** running: the SDRLink voice has priority and interrupts it when it speaks, so that you do not hear two messages at once. JAWS has a command for this; for the others SDRLink makes a short press on Ctrl. Not yet tried with the real programs. NVDA uses the numeric keypad: use the + and − of the main keyboard then, or put NVDA to sleep in SDRLink (NVDA+Shift+S).
- **HamRadioLink** speaking: SDRLink skips its announcements (frequency, band, mode, messages). It still answers your commands and still says the element reached with Tab. When the frequency or the mode changes in both programs, HamRadioLink says it and SDRLink keeps quiet, so that you do not hear it twice. Needs a version of HamRadioLink that signals when it speaks (from 2.48).

### Spoken orders

In the **Voice** window, tick **Turn spoken orders on**. Then: **hold the Menu key** (left of the right Ctrl), wait for the beep, speak, release. SDRLink carries out the order and answers.

- **Examples**: "14 230", "7 0 74", "go to 40 meters", "up 5 kilohertz", "mode U S B", "volume 40", "notch on", "turn off the notch", "frequency", "memories", "favorites", "frequency keypad", "close the window", "undo", "help". **List of orders…** shows them all.
- **"Go to…"** followed by the name of a button, box, list or slider of the window selects it without pressing it: "go to P T T", "go to tune", "go to L S B mode", "go to volume", "go to bandwidth", "go to manage favorites". Then press **+** or Space. A hidden or greyed element answers "cannot be used now".
- **Sync off**: the rig and the WebSDR each have their own frequency. Add **"radio"** or **"web S D R"**: "frequency radio", "7 0 74 web S D R". Otherwise SDRLink asks which one: hold the key and answer in one word, or say "cancel". The same goes for bands and "up…". The F5 key says both frequencies.
- **The key** works even when SDRLink is not in front. A short press on Menu keeps its usual role. Other choices: right Ctrl, Scroll Lock, Pause, F13 to F16. On some keyboards the key left of the right Ctrl is Fn or Windows: choose another key then.
- **Safety**: no order makes the rig transmit, and none is accepted while transmitting. A sentence not understood changes nothing; when in doubt, SDRLink asks yes or no. **Turn the rig's VOX off**: it would take the order for a call.
- **Microphone**: open only while the key is held; nothing goes over the Internet and nothing is recorded. The WebSDR audio is silent meanwhile, except during a recording (REC) or when the SDRLINK cable is in use.
- **Languages**: English, French, German, Spanish, Italian, Portuguese; in any other language the orders are in English. Windows speech recognition must be installed for that language: Windows Settings > Time & language > Language > Options > Speech recognition.
- Listening runs in a second SDRLink.exe program, visible in Task Manager: this is normal, it stops with SDRLink.

## Automatic notch (DNF)

**Auto notch (DNF)** button, at the end of the Sync row : like the FT-2000's DNF, it automatically removes **steady carriers and whistles** from the WebSDR audio.
- **Click** the button: notch on / off (since 1.48; before, a box inside the button). When on, the button is **green**; when off, it takes the colour of the other buttons. The choice is remembered.
- **Right-click** the button: the notch window (since 1.48; before, it opened with a click on the button):
  - **Auto notch off in digital modes** (ticked at first): the notch is paused, without turning the button off, while a digital mode decoder runs or **DIGI** is the mode;
  - **Auto notch off in FreeDV V1 and V2** (ticked at first): off while FreeDV auto runs;
  - **Notch also on the rig audio played by SDRLink (listening on the PC, diversity)** (ticked at first, since 1.50): see below;
  - **Notch type** (since 1.50): **original**, **adaptive (NLMS)** or **spectral (FFT)**, see below. Choosing a type turns the notch on;
  - **Notch level** from **1** to **10**, for the chosen type (each type keeps its own; 5 at first for adaptive and spectral);
  - the explanation, **Button colours…** (notch off / on), then **Close** (or a click elsewhere, or Esc). Everything applies at once and is remembered.
- **The three types** (since 1.50; before, only the original type existed):
  - **Original**: the one of earlier versions. It detects steady tones every 100 ms and puts a narrow filter on each one, which follows it if it drifts. Level **1** (the original setting) to **10**: the number of whistles handled goes from 4 to 8, they are detected faster and lower above the noise, and each cut is wider. At level 1: up to 4 tones at a time, each detected in about 0.6 s; measured attenuation about 48 dB, down to the noise level.
  - **Adaptive (NLMS)**: a filter that learns everything that **repeats** in the audio and removes it, like the auto notch of older transceivers. It handles as many whistles as there are, even **drifting** ones. The level sets its learning speed: a high level follows faster but can affect the voice.
  - **Spectral (FFT)**: the audio is split into frequencies; each frequency **clearly above its neighbours for a while** is brought down to their level. The cleanest: it only touches steady tones. The level sets the threshold and the strength.
- **Measurements** (synthetic voice + steady 2300 Hz whistle, level 5): whistle down by about 50 dB (original), 32 dB (adaptive) and 29 dB (spectral). This very steady synthetic voice is a worst case: it loses 3 to 9 dB depending on the type. With a voice whose pitch moves a little, at level 1, the original type leaves it untouched, spectral takes 0.5 dB off and adaptive 3 dB. Tip: start with a low level, go higher only if a whistle remains.
- **Delay**: none for the original type. On the WebSDR page, adaptive and spectral use the same audio processing as the DNR: 0 to about 0.1 s of delay depending on whether the WebSDR is https or http, plus about 43 ms for spectral (its frequency split).
- Speech moves too much to be caught (a high level can however affect a voice holding a note). A steady **CW** signal, however, is removed, as with the rig's DNF: turn it off for CW.
- Only the audio you hear is filtered; the SDRLINK cable and the decoders receive the raw audio. The notch comes **before** the DNR when both are on.
- **Rig audio** (since 1.50): as with the DNR, when SDRLink plays the rig audio itself (**listening to the rig on the PC**, **rig ear in diversity**), the same notch applies to it: same on / off, same type, same level and same switch-offs in digital modes and FreeDV as for the WebSDR, if the box **Notch also on the rig audio played by SDRLink** is ticked. Added delay: none for the original and adaptive types, about 43 ms for spectral. The rig's loudspeaker, REC, the SDRLINK cable and the decoders are not affected.

## Noise reduction (DNR) (since 1.46; three types since 1.48)

**DNR** button, right after **Auto notch (DNF)**: it reduces the **hiss** (background noise) of the WebSDR audio, like the DNR of a transceiver.
- **Click**: on / off. When on, the button is **green** and shows the type and level: "DNR 3" (classic), "DNR+ 5" (improved), "DNR AI 5" (AI). When off, it takes the colour of the other buttons. The choice is kept.
- **Right-click**:
  - the **three types** of DNR, the one in use ticked. **Click** a type: it is chosen (the menu stays open). **Right-click** a type, or just hover over it: its **level** submenu, from **1** (gentlest) to **10** (strongest). Each type keeps its own level. Choosing a type or a level turns the DNR on;
  - **DNR off in digital modes** (ticked at first): paused, without turning the button off, while a digital-mode decoder is running or **DIGI** is the mode. Applies to all three types;
  - **DNR off in FreeDV V1 and V2** (ticked at first): paused while FreeDV auto is running. Applies to all three types;
  - **DNR also on the rig audio played by SDRLink (listening on the PC, diversity)** (ticked at first, since 1.48): see below;
  - **Colour when DNR is off** and **Colour when DNR is on**.
- **The three types**:
  - **Classic (Wiener filter)**, the one from 1.46 (level 3 at first). The audio is cut into 20 to 30 ms slices; for each audio frequency, SDRLink follows the noise level (the lowest heard over about 1.6 s) and attenuates what does not rise above it. Good on steady hiss, but at high levels it also "eats" the voice, which sounds metallic or underwater.
  - **Improved (MMSE-LSA)** (level 5 at first). Same slicing, but the noise is estimated from the **probability that speech is present** in each frequency (it follows changing noise faster), and the attenuation is computed on the ear's scale (Ephraim and Malah method), without over-estimating the noise. Result: for the same reduction, the **voice is much less distorted**, and raising the level lowers the noise without damaging the voice further. As light to compute as the classic one.
  - **AI (RNNoise)** (level 5 at first). A **neural network** trained to separate speech from noise (RNNoise, by Jean-Marc Valin, Xiph.Org and Mozilla, BSD licence), built into SDRLink: **no external website**, nothing is sent over the Internet. It "recognises" the voice and can remove the noise almost completely between words. The level sets the attenuation floor (from -6 dB at level 1 to about -34 dB at level 9); at level **10**, RNNoise works without a floor and the silence between words becomes total. It was trained on **speech**: it suits SSB and AM, not CW or digital modes (hence the switch-offs above).
- **Measurements** (real voice filtered as in SSB, with strong hiss, 12 kHz audio): noise lowered by 9 dB (level 3) to 16 dB (level 10) with the classic type, the voice degrading as the level rises; by 8 to 23 dB with the improved type and by 6 dB to nearly 50 dB with the AI type, the voice staying equally clear at all levels.
- **Resources**: classic and improved, less than 1 % of one processor core. **AI**: about **4 to 5 % of one core** per WebSDR (twice that in diversity on two WebSDRs), and about a hundred KB more in the exe. The network is only loaded if this type is chosen.
- **Delay**: the WebSDR audio gets about **20 to 30 ms** more delay on an **https** WebSDR, whatever the type, and a little more (up to about 0.1 s) on an **http** WebSDR, which is the case of most websdr.org and KiwiSDR receivers. On those pages, the browser only offers the old audio processing, which works in longer blocks.
- It acts **before the volume**, after the auto notch when both are on. Like the notch, it only affects **the sound you hear**: the SDRLINK cable and the decoders get the raw audio. In diversity, it also applies to the WebSDR's ear, and to both ears in diversity on two WebSDRs.
- **Rig audio** (since 1.48): when SDRLink itself plays the rig audio, that is **listening to the rig on the PC** (right-click Mute TRX, TRX volume on PC slider) and the **rig's ear in diversity** (source "rig (rec sound card)"), the same DNR applies: same on / off, same type, same level and same digital-mode and FreeDV switch-offs as for the WebSDR. Just leave the **DNR also on the rig audio played by SDRLink** box ticked. The audio goes through the DNR in mono (average of both channels), then to both ears. Added delay: about 20 to 30 ms; the AI type takes about 3 to 6 % more of one core. The sound heard **on the rig's own speaker** does not go through the computer: the DNR cannot process it. REC, the SDRLINK cable and the decoders keep the raw audio.
- It does not touch the ExpertSDR or HDSDR audio (they have their own DNR).

The buttons always keep the same place: the RIG and WEBSDR areas have a fixed width. The WebSDR mode is shown there in short form (USB, LSB, CW, AM, FM). Transmitting is shown by the RIG frequency in red and by the PTT button. FM becomes NBFM on KiwiSDR and NFM on UberSDR and OpenWebRX.

## Entering a frequency

- Type a frequency in **kHz** in the "kHz" field (e.g. `7074`, `14074,5` or `14074.5`), then **Enter** or **QSY**: the rig and the WebSDR tune to it.
- The drop-down menu keeps the **last 100** frequencies, the most recent at the top. Choosing a value from the list tunes to it directly.
- **Save** adds the current frequency to the list.
- **Right-click** the field: "Remove "…" from the list" (the value shown) or "Remove all" (confirmation is requested).
- The list is kept for the next launch.

## Frequency keypad and Mem list (since 1.26)

The same keypad and "Mem" list as in PhoneSDRLink.

- **Left-click the RIG or WEBSDR frequency**: the keypad opens below the frequency you clicked. It shows that frequency in kHz in large digits and, below it, the full value (`= 14.074.000`).
  - Keys **7 8 9 / 4 5 6 / 1 2 3 / . 0 ⌫**, in rounded boxes. The first key replaces the value shown; only one decimal point; 11 characters at most.
  - **⌫** deletes the last digit; **long press on ⌫**: clear everything.
  - The PC keyboard works too: digits (top row or numeric keypad), dot or comma, **Backspace**, **Delete** (clear everything), **Enter** (OK), **Esc** (Cancel).
  - Accepted frequencies: from 1 kHz to 100 GHz. A value outside this range is marked ✗; OK is then refused with "Invalid frequency" and the keypad stays open.
  - **OK**: same rule as the mouse wheel (see "Mouse wheel on the frequencies"). With Bidirectional sync, the rig and the WebSDR go to the frequency typed. Otherwise, depending on the sync direction, only the frequency you clicked changes. The frequency is also added to the history of the "kHz" field. A running scan stops.
  - **Cancel**: changes nothing.
  - While the keypad is open, the wheel over RIG / WEBSDR does not change the frequency.
- Below the keys: **Mem ▾**, **Store** and **Auto N min**.
  - **Store** puts at the top of the Mem list right away: the current frequency (the rig's, otherwise the WebSDR's), the mode, and the digital mode if one is running (FT8, SSTV, CW…). FreeDV auto is not recorded. If the same line is already at the top, only its time is updated; a duplicate further down is removed.
  - **Auto**: automatic storing in the Mem list after **0** (never, the default), **1, 2, 3, 5, 10, 15, 20 or 30 minutes**. The frequency is stored only if the frequency, the mode and the digital mode have not changed during that time. Any change resets the countdown. After that, it is stored again at each interval (the line already at the top gets the new time).
- **Mem ▾** opens the **Mem** list, to the right of the keypad without covering it. If there is no room on the right, it opens on the left.
  - Since 1.85 the keypad stays usable while the list is open: the keypad's **Cancel**, **OK** or **Esc** also close the list; clicking **Mem ▾** again closes the list alone.
  - The **last 20** frequencies, the most recent at the top, each in a rounded box: frequency, mode, digital mode, time and date (`14074 kHz  USB  FT8  10:26 8/11/2026`).
  - A **scroll bar** appears if the list does not fit on the screen; the wheel scrolls it.
  - **Click a line**: the list and the keypad close. The rig and the WebSDR go to the frequency and mode of the line, and the line's digital mode starts.
  - **Right-click or long press a line**:
    - **Store in "Memories"** ▸ chosen list: copies the frequency and mode to the memories (without the digital mode or the time);
    - **Delete from the "Mem" list**: deletes the line, after confirmation.
  - Empty list: "Store" or the automatic storing fills it.
- The list and the Auto setting are kept after a restart (`settings.ini`, `MemHist=` and `MemHistMin=` lines). For Import/Export and Reset the program, the Mem list is part of the "memories".

## Mouse wheel on the frequencies

Hover the mouse over **RIG** or **WEBSDR** and turn the wheel. What moves depends on the synchronisation:

| Sync | Wheel over RIG | Wheel over WEBSDR |
|---|---|---|
| Both ways | rig and WebSDR | rig and WebSDR |
| Rig → WebSDR | rig and WebSDR | WebSDR only |
| WebSDR → Rig | rig only | rig and WebSDR |
| Off | rig only | WebSDR only |

- The **step** is chosen in the "Step" list on the same row: 10 Hz, 25 Hz, 50 Hz (since 1.38), 100 Hz, 250 Hz, 500 Hz, 1 kHz, 2.5 kHz, 5 kHz or 10 kHz. Since 1.38 it is **kept for each mode** (CW, USB/LSB, AM, FM, DIGI), even after a restart; at first 10 Hz in CW, 1 kHz in AM and FM, 500 Hz for the others.

## Receive bandwidth (since 1.38)

**BW** list, after "Step": width of the WebSDR receive filter, **kept for each mode** (CW, USB/LSB, AM, FM, DIGI), **on every WebSDR** and **after a restart**, as in PhoneSDRLink.
- Choices: CW 100 to 800 Hz; USB/LSB 2.1 to 5 kHz; AM 6, 8, 10 kHz; FM 8 to 15 kHz; DIGI 200 Hz to 4 kHz; plus **Default filter** (the WebSDR's own) and **Other…** (value in kHz, 0.1 to 15).
- At first: CW 300 Hz, USB/LSB 2.9 kHz, AM 6 kHz, FM 8 kHz, DIGI default filter.
- In USB and LSB the filter starts 300 Hz from the carrier, on the mode's side; in CW, AM and FM it stays centred.
- The width is put back when the mode changes (mode button, rig, page), when you change WebSDR and when the page is reloaded. Tried on KiwiSDR and websdr.org; OpenWebRX, UberSDR and PhantomSDR are supported.
- **Also to the rig, ExpertSDR and ColibrinanoLink** (since 1.72): the chosen width is sent at the same time, **as closely as** each one allows, when you choose it and when the mode changes. Nothing is sent for "Default filter". **Right-click the BW list**: three boxes, ticked at first, "Also set the rig's bandwidth", "… ExpertSDR's (TCI)", "… ColibrinanoLink's".
  - **Rig**: only if its mode is in the same family as the mode shown (CW, USB/LSB, AM, FM, DIGI). Depending on the interface:
    - **COM port (direct CAT)**: Yaesu FT-2000, FTdx10, FTdx101, FT-991, FT-891, FT-710, FTX-1, FTdx9000, FTdx5000, FTdx3000, FTdx1200, FT-950, FT-450 (`SH` filter and `NA` narrow setting; AM and FM: narrow or normal only); Icom with DSP (CI-V command `1A 03`, 50 Hz to 3.6 kHz, AM up to 10 kHz; a rig that refuses is not asked again until reconnection; FM not set); Kenwood TS-590, TS-480, TS-2000, TS-570, TS-870 (`FW` / `SH`); Elecraft K3, K3S, K4, KX3, KX2 (`BW`, 10 Hz steps). Other rigs (TS-890, TS-990, older binary-protocol Yaesu, Xiegu, K2…) are not set.
    - **TCI** (ExpertSDR / SunSDR): `rx_filter_band`; **Hamlib** and **wfview**: `M mode width` (Hamlib picks the rig's width).
    - **OmniRig**, **Ham Radio Deluxe** and **HamRadioLink**: no bandwidth command.
    - Values come from Hamlib's tables; the closest is chosen. **Never tried on a real rig**: if the width you get is wrong, untick the rig box and report it.
  - **ExpertSDR**: through its TCI link (same port as Mute ExpertSDR), filter from 100 Hz to 100 Hz + width on the sideband's side (negative in LSB), centred in CW, AM and FM.
  - **ColibrinanoLink** (version **1.35** or later): by a Windows message, with no port or network, and **no added latency at all** (only the filter edges change, as when dragging the yellow lines). The low edge in USB/LSB is kept, CW stays centred on the pitch; not in WFM.
  - **HDSDR**: no external bandwidth command (its "CAT to HDSDR" only knows frequency, mode, transmit and S-meter): it is not set.
- The frequency is rounded to the step: with a 1 kHz step, you land on whole kHz.
- **Acceleration** if the step is less than 1 kHz, depending on the time between two notches:
  - less than 100 ms: step × 2;
  - less than 60 ms: step × 5;
  - less than 30 ms: step × 10.

## Display

- **Reduced view**: the window starts at the "Sync" row and keeps **everything below**, including the WebSDR page. The connection and interface settings rows are hidden; the window loses their height, the page keeps its size. The window can be resized.
- **Mini view** (formerly "Reduced view"): the window only keeps the rows from "Sync" to "WebSDR volume" (PTT, frequencies, modes, WebSDR bar, volumes), at a fixed height. The WebSDR page is hidden, but the WebSDR keeps playing and following the rig. Since 1.88, the page is not drawn either while the SDRLink window is **minimized to the taskbar** (less work for the processor and the graphics card); sound, sync and decoders go on.
- In reduced and mini views, the PTT / frequencies / modes / boxes row stays **on a single line**: the window cannot become narrower than it (unless the screen is too small), only the height can be adjusted. The window is also kept entirely on screen (bottom visible, above the taskbar); when maximised, reduced view stays maximised (the whole WebSDR page is visible), and so does the return to normal view; mini view, however, is always a small window.
- Only one of the two boxes at a time. **Unticking** the ticked box always returns to normal view (both boxes unticked), even if you had switched from reduced to mini or from mini to reduced.
- Each view gets back the size it had when you left it (normal and reduced), including from one session to the next: sizes are saved on closing, together with the current view. If the window was maximised in normal view, it returns to that.
- **PTT view** (below "Always on top"): a very small window that only shows the **PTT button**, the "PTT view" box and, below it, the **Always on top** box (since 1.21: the small window can be put on top without going back to the large one; it is the same box as in the large window). PTT works normally there (click, right-click for the safety timeout). **Unticking** the box returns to the previous view **exactly as it was**: same view (normal, reduced or mini), same size, same position, maximised state included. Closing SDRLink in PTT view saves the previous view.
- **Always on top**: SDRLink stays above other windows (handy with PTT view).
- **Text size…** (1st row): enlarges or reduces the text of the main window, from 70 to 200% (100% = original size), with the slider or the − / + buttons. The change is visible at once; **Cancel** returns to the previous size, **100 %** to the original size. Fixed-size buttons and sliders follow. The size is kept for the next launch.

These two settings are kept for the next launch.

## Scan

On the "Sync" row, after "Auto notch (DNF)":
- **Scan setup**: choice of scan type.
  - **Frequencies**: **start** and **end** frequency in kHz (in any order), **step** (100 Hz to 100 kHz), **time** on each frequency: 0.05 s, 0.1 s, 0.25 s, 0.5 s (since 1.52), 1 s, 2 s, 5 s, 10 s, 30 s, 1 min, 2 min, 5 min or 10 min. When it reaches the end, the scan starts again from the beginning.
  - **Mode** (since 1.52): **(mode unchanged)** or USB, LSB, AM, FM, DATA-U, CW; the chosen mode is set when the scan starts. For a new scan, the suggested mode follows the band of the start frequency (LSB on 160, 80 and 40 m; USB on 60 m and from 30 m up), as long as you have not chosen it yourself.
  - **Skipped ranges** (up to **10**): **+ Skipped range** button, then "from … to … kHz". The frequencies between the two limits are skipped; the limits themselves are scanned. Example: start 7040, end 7200, range from 7096 to 7103: with a 1 kHz step, the scan stops on 7096 then resumes at 7103. The ranges only appear when they are defined; **✕** removes one; a line left empty is ignored. If all frequencies are in ranges, the scan refuses to start.
  - **Memories**: list of memories with a **tick box** for each (Check all / Uncheck all), and the **time** on each memory (same choices). The stored mode is applied.
  - **Pause on signal** (since 1.52, for both types): tick box, **pause time** (1 s to 30 min) and **signal threshold (S/N)** from 3 to 40 dB, in 1 dB steps (12 dB at first). During the scan, SDRLink measures the signal-to-noise ratio of the **WebSDR** audio (between 250 and 2800 Hz, before the volume, Mute WebSDR and the filters). As soon as it goes over the threshold, the scan **goes back one step** (the sound arrives a little after tuning: the signal heard comes from the previous frequency), stays there for **exactly** the chosen time, even if the signal stops, then goes on **after** the frequency where the signal was found. The status bar shows "Scan paused on 7003 kHz: signal 18 dB, resumes in 0:08". Without the tick, nothing is measured. On a noisy WebSDR, raise the threshold. **Steps back** (0 to 99, 1 at first; 0 since 1.64: no going back, the pause is on the frequency where the signal was found): how many steps the scan goes back before the pause (useful with very short times, where the sound arrives several steps after tuning); on the very first frequency of the scan, it does not go back.
  - Each type keeps its own settings: when switching from Memories back to Frequencies (or the other way round), the previous choices are still there. **Reset** clears the type shown (the other keeps its own; the skipped ranges of the frequency scan are cleared).
  - **OK** saves; **Start scan** saves and starts.
- **Scan profiles** (up to **10**, at the top of Scan setup): a profile keeps the whole setting shown (type, start, end, step, times, mode, pause on signal, skipped ranges, ticked memories). Same format as PhoneSDRLink: profiles go from one to the other through the settings export / import.
  - **Save**: type a name in the **Profile** box, then Save. A name already used offers to replace that profile.
  - **Choose a profile** in the list: its settings are shown (OK or Start scan takes them).
  - **Rename**: choose the profile, change its name in the box, then Rename. **Delete**: choose the profile, then Delete (after confirmation).
  - Profiles are kept even if Scan setup is closed with Cancel.
  - On first install (since 1.52), four example profiles are offered: "40m", "20m", "80m" and "40m total".
- **▶ Scan** (since 1.52, like PhoneSDRLink): a **click** resumes **at once**, without asking anything, the scan set in Scan setup, from the current frequency; if no scan is set, the one of the **first profile**; if there is no profile, the Scan setup window opens. The button turns red, "■ Stop scan"; a click on the red button stops the scan. The status bar shows the current frequency or memory (without filling the message history).
- **Right-click on Scan** (since 1.52; before, this list came with a click):
  - first, when the frequency is in an amateur band (160 m to 6 m, 4 m in region 1, 2 m and 70 cm, limits of the IARU region of Windows, and the extended 27 MHz band, 26000 – 28000 kHz: "Scan of the extended 27 MHz band"), **Scan of the 40 m band — 7000 – 7200 kHz** (in bold): the whole band, with the step and time of the current setting; then the **profiles** that fit in this band;
  - **Resume the scan**: the scan of the Scan setup setting restarts from the **current frequency** instead of the start. The list shows where it will restart (e.g. "Resume the scan — at 7074 kHz").
    - Frequency scan: if the current frequency is between start and end, the scan restarts from it, then goes on with the chosen step (from 7074.3 it moves to 7075 with a 1 kHz step); if it is in a skipped range, it restarts at the end of the range. **Out of range**, it restarts from the **first frequency** of the scan ("from the start (7000 kHz): current frequency out of range").
    - Memory scan: it restarts from the checked memory on the current frequency, otherwise from the first memory.
  - **Current "Scan setup" setting**: the scan always restarts from the start;
  - the **other profiles** with their summary (e.g. "40 m CW — 7040 – 7200 kHz, 1 kHz, 5 s, CW, pause on signal 10 s, skipped ranges: 1"): the chosen profile becomes the Scan setup setting and the scan starts;
  - **Scan setup…**, **Media keys**, **Scan voice command** and **Voice detection** (see below), then the button colours.
- **The ready scan follows the band** (since 1.52): when you move into another amateur band (wheel, rig, memory, page…) with no scan running, the frequency scan that is set becomes the one of the new band: the first profile that fits in it, otherwise the whole band (mode unchanged). A click on ▶ Scan therefore scans the band you are in. Nothing changes within the same band, nor for a memory scan.
- **Media keys** (since 1.52, tick in the right-click menu of Scan, unticked at first; like the headset buttons of PhoneSDRLink): **Play/Pause** (or Stop) on the keyboard, headset or Bluetooth earphones **stops** the scan, or **resumes** it; when these keys stopped it, **Next** or **Previous** **goes back one step** (the signal has already gone by), as many times as you like, then Play/Pause resumes from there. While the tick is on, these keys are taken from the whole of Windows: other programs (music player…) no longer get them.
- **Scan voice command** (since 1.52, tick in the right-click menu of Scan, unticked at first; like PhoneSDRLink): **Windows speech recognition**, offline, with nothing to download, using the **Windows default microphone**. It only understands four orders: "**stop**" (stops the scan), "**start**" (resumes it), "**plus one**" and "**minus one**" (one wheel step up or down, scan stopped). The microphone only listens **during the scan and for 5 minutes after it stops**: during that time the Scan button is **green**; a click on the green button turns the microphone off. Language: SDRLink's if Windows has speech recognition for it (French, English, German, Spanish), otherwise English. In French, the orders are « stop », « start », « plus un » or « avance », « moins un » or « recule ».
- **Voice detection** (since 1.74, right-click Scan > **Voice detection**, off at first): the scan only stops on a **voice in the chosen language** (**Language** submenu, SDRLink's language at first). Detection listens to **the reception of the usual listening**: the **rig** (rig sound card, or TCI sound, if Mute TX is not on), otherwise the **WebSDR**, otherwise **ExpertSDR** (TCI sound), otherwise **ColibrinanoLink** or **HDSDR** (program capture, **Windows 11 only**; on Windows 10 another reception is listened to and a message says so); during diversity, the decoders' one. During the whole scan, **everything is silent**: WebSDR sound muted, rig listened to on the PC muted, **rig AF at 0**, ExpertSDR / ColibrinanoLink / HDSDR muted or lowered (detection still hears the listened reception); sounds and AF come back when the scan stops, without SDRLink's Mutes or volumes having moved. On each signal (S/N above the **threshold** of Scan setup), the scan stops, goes back by **Steps back**, **listens for 4 s**, checks that it sounds like speech (a carrier, a digital mode or noise are skipped without asking anything), then asks for the language:
  - **three engines, tried in order**; when one has used up its free quota or does not answer, the next one takes over: **1. Google Gemini** (the Translation key; its two models each have their own quota), **2. Groq Whisper** (separate free key, separate quota: **Free Groq key…**, https://console.groq.com/keys), **3. Offline Whisper** (whisper.cpp on the PC, **no Internet and no limit**, about 2 s per listen; "base" model of **142 MB downloaded once** with **Download the offline Whisper model**, checked by its SHA-256). Each engine can be ticked or unticked; without a key or model it is skipped;
  - **chosen language**: the scan stops and the sound comes back ("Scan stopped: French voice on 14215 kHz (Offline Whisper)"); **another language**: the scan goes on, and that frequency is passed **without listening again for 3 minutes** (1 minute if it was not speech); resuming after a stop therefore goes further;
  - each signal takes about **6 to 8 s** (listening + answer): detection suits quiet bands, repeaters, VHF/UHF best; on weak or crowded SSB, some stops can be missed. With Gemini and Groq, the sound listened to (4 s) is sent to the service; the offline engine sends nothing.
- The scan sets the rig and the WebSDR, like entering a frequency. It stops as soon as the rig goes into **transmit** (SDRLink's PTT or the rig's); it cannot start while transmitting. **Sync Off** (since 1.64): the scan only tunes the WebSDR; transmitting on the rig neither stops it nor prevents it from starting, and a frequency change on the rig does not stop it either. With very short times (0.05 to 0.25 s), some rigs on CAT cannot keep up: the WebSDR does.
- **Click in the page during a scan** (since 1.22): a click anywhere in the WebSDR page (waterfall, the page's buttons…) **stops the scan** on the current frequency (or memory). If the click moved the page's frequency (click in the waterfall), it is **put back at once** on the scanned frequency, and the rig does not move. The status bar shows "Scan stopped: click in the page, stopped on 7001 kHz". The next click tunes normally. SDRLink's buttons and controls (volumes…) do not stop the scan; the ■ Stop scan button stops it as before.
- **Frequency changed during a scan** (since 1.53): turning the **rig's VFO**, changing the frequency **in the WebSDR page** (wheel, keys), turning **SDRLink's wheel** or typing a frequency **stops the scan**, and you stay on the new frequency (the other side follows it, depending on the sync direction). The status bar shows "Scan stopped: frequency changed on the rig, stopped on 7123 kHz" (or "on the WebSDR"). Rig or page readings lagging behind the scan (frequencies the scan has just set) do not stop it.

## Recording (REC)

- **REC** button, on the audio row, right after the last volume shown (it moves left when TRX volume, ExpertSDR volume or HDSDR volume are not shown): **navy blue** when idle (colour can be changed), **orange** while recording.
- One click starts recording **everything heard in the speakers** (Windows default audio output): WebSDR, ExpertSDR, rig connected to the PC, Windows sounds… The Windows volume and the Mute buttons do not change what is captured before them: what the output plays is what gets recorded.
- Another click stops and opens the **Save the recording** window:
  - **Name**: suggested from the date, time, frequency and mode at the start (editable);
  - **Folder**: `Music\SDRLink` by default, **Browse…** to choose another one (the last folder chosen is remembered);
  - **Format**: **MP3** (default, 128 kbit/s, Windows encoder), **WAV** (lossless, large) or **FLAC** (lossless, about half the size);
  - **Delete** discards the recording (after confirmation).
- The file is written in the background; the status bar shows the progress, then "Recording saved". If it fails, the window comes back: the audio is not lost.
- **Right-click REC**: choice of the **rig's sound card** (its input in Windows, for example "USB AUDIO CODEC" or "USB Sound Device"), or "None (always the speakers)". This card is recorded **instead of the speakers** only if you are listening to the rig alone when you press REC: **Mute WebSDR** on (red), **Mute ExpertSDR** on (red) if ExpertSDR is running and **Mute HDSDR** on (red) if HDSDR is playing. Otherwise, the speakers are recorded. If the card is unplugged, the speakers are recorded and the status bar says so. The choice is kept.
- **Right-click REC > REC button colour**: colour of the button when idle (navy blue by default, blue, sky blue, teal, green, red, burgundy, purple, pink, brown, grey, black, yellow, or any colour with "Other colour…"). The text turns black on light colours; while recording, the button stays orange. The choice is kept.
- Silences are kept (the file length is the real duration). Closing SDRLink during a recording offers to save it before quitting.

## Reset WebSDR (since 1.31)

**Reset WebSDR** button, on the audio row, right after REC: it restarts the WebSDR shown when it has stopped, for example after its **idle timeout** (the websdr.org page only shows "Idle time out.", a KiwiSDR drops the connection), or when the audio does not come back.

- **Click**: restart **keeping all the settings**. The page is reloaded, then SDRLink puts back the **frequency** and the **mode**, and, on websdr.org and KiwiSDR, the **filter** (passband) and the waterfall **zoom** as they were, even if the page had already stopped. SDRLink's volume, Mutes, notch and name are put back too. OpenWebRX and the other WebSDRs keep their own settings when reloaded. The status bar shows "WebSDR restarted keeping its settings", then "WebSDR restarted: filter and zoom restored".
- **Right-click**: a menu (since 1.37):
  - **Auto: restart the WebSDR when the sound is lost** (tick box): see "Auto Reset WebSDR" below;
  - **Time without sound before the restart**: 10 to 60 s, in steps of 5 s (30 s at first);
  - **Full reset of the WebSDR (as on a first visit)**: the cookies and the settings saved by this site (page storage) are cleared, and the page is reopened **as on a first visit** (without the part of the address after "#", where OpenWebRX keeps frequency and mode); the frequency of the previous WebSDR is not carried over. The name of the Pseudo/Call button is given again. If synchronisation goes from the rig to the WebSDR, the rig still imposes its frequency. SDRLink's settings (favorites, volume…) and those of other sites are not touched. (Up to 1.36, the right-click made this reset directly.)
  - the button **colours**: one for "Reset WebSDR" (Auto off, theme colour by default), one for "Auto Reset WebSDR" (Auto on, teal by default).

### Auto Reset WebSDR (since 1.37)

Automatic restart of the WebSDR when its sound is lost (server drop, idle timeout, "session timed out"…), like PhoneSDRLink's "Automatic WebSDR reset".
- Tick **Auto** in the right-click menu: the button becomes **Auto Reset WebSDR** and changes colour. It keeps **the same width** in both states (that of the longer of the two texts in the chosen language).
- Every **10 seconds**, SDRLink checks how long the WebSDR page has produced no sound. Beyond the chosen time, the page is restarted **keeping its settings**, like a click on the button; the status bar says so ("No sound for 30 s: WebSDR restarted automatically"). The restart therefore happens between the chosen time and 10 s more.
- **No restart when the sound is cut in the page**: **page volume slider** at zero, or **page "mute" button** pressed (websdr.org, KiwiSDR…). When the sound is back on, the count starts again from zero.
- SDRLink's **Mute WebSDR**, **WebSDR volume** at 0, FreeDV speech or diversity only cut the PC sound: **since 1.55 the WebSDR is restarted anyway** (it still feeds the SDRLINK cable, the decoders and the S-meter; a KiwiSDR stopped after its 15-minute idle timeout did not come back with the volume at 0).
- A page whose sound never started is not restarted.
- **3 attempts in a row at most**: if the sound does not come back after 3 restarts, SDRLink waits. The count starts again when the sound really comes back, when you change WebSDR or when you click the button.
- In FM with a closed squelch, the silence counts as a loss of sound (3 restarts at most).
- The choices (Auto, time) are kept.

## Diversity listening (since 1.40)

**Diversity** button, on the audio row right after Reset WebSDR: the **WebSDR in one ear**, the **local receiver in the other** (the rig, ExpertSDR or HDSDR), like two receivers on two distant antennas. Your ears combine both: a signal fading on one side stays readable on the other (QSB), and QRM or local noise on one side is less disturbing. Use headphones or two speakers.
- A WebSDR's audio always comes **late** (0.3 to 5 s depending on the server). SDRLink **measures this delay continuously** by comparing both sounds (rhythm of syllables, of CW keying, of fading) and **delays the local audio by the same amount**: both ears hear the same thing at the same moment. If the WebSDR's delay changes, it is found again by itself (in about 8 s).
- **A signal heard on both sides** (same frequency, same mode) is needed to measure the delay. Until it is found, the button is **orange** and shows "Diversity …"; then it is **green** and shows the delay applied ("Diversity 1.8 s"), also given in the status bar. On noise alone nothing is locked: both sounds are played without alignment.
- Both ears are brought **to the same level** automatically, whatever the volume of each receiver.
- **Click**: on / off (a plain button since 1.41, without a check box; its width does not change). **Right-click**:
  - **In the other ear**: **Rig (REC sound card)**, **ExpertSDR (audio over TCI)**, **HDSDR**. Only the receivers available are offered: rig connected with its sound card chosen (right-click REC), ExpertSDR running, HDSDR running **on Windows 11**;
  - **WebSDR in the right ear** (left otherwise);
  - when on, the state: measured delay, or searching.
- During diversity, SDRLink **silences the usual output** of each receiver and plays both sounds itself, on Windows' default audio output:
  - **WebSDR**: the page is set to volume 0 (the audio is taken in the page before the volume);
  - **rig**: its **AF gain is set to 0** (the audio received by the rig's sound card does not depend on it) and the rig on the PC is muted. This needs a rig whose volume SDRLink sets (TRX volume shown); otherwise, turn its volume down by hand. Turning the rig's volume knob sets its ear, and the speaker is silenced again;
  - **ExpertSDR**: its audio comes through the **TCI audio stream** (ExpertSDR's TCI server enabled, same port as for Mute ExpertSDR); ExpertSDR is muted in the Windows mixer if it plays there, otherwise through TCI. Since 1.45, SDRLink waits until ExpertSDR is ready (TCI `ready` message) before asking for its audio stream: before, the request could arrive too early and be ignored, and ExpertSDR's ear stayed silent. If, once muted through TCI, ExpertSDR still sends no audio after 4 s, SDRLink unmutes it and turns its **volume down to the minimum** (−60 dB) instead, then brings its ear back up; the previous volume is restored when diversity stops. The log (`sdrlink.log`, lines "Son TCI :" and "Diversité :") tells what ExpertSDR sent;
  - **HDSDR** (Windows 11): turned down to −60 dB in the mixer; its audio is captured by Windows and brought back up.
- **Mute** and **Volume** of each receiver set **its ear** (Mute WebSDR silences the WebSDR's ear, TRX volume the rig's…), without changing anything on the receiver itself.
- **Except Mute TRX** (since 1.46): during diversity the rig's loudspeaker is **already silent** (AF gain at 0), and the audio taken from the REC sound card does not depend on it. Mute TRX therefore **no longer silences the rig's ear**: diversity goes on with both channels. To lower the rig's ear, use **TRX volume**. Mute TRX pressed during diversity takes effect when it stops: the rig then stays muted instead of getting its volume back. Before 1.46, Mute TRX silenced the rig's ear and only one channel was heard.
- **When transmitting**: the ears of the receivers ticked in the right-click menu of "Mute WebSDR while transmitting" are silenced as soon as you transmit, and stay silent afterwards for the delay applied plus the restore time ("restore after (ms)"): the end of your transmission, played late, is not heard. The rig's ear is silent while transmitting in all cases.
- When it stops (box unchecked, rig disconnected, program closed, or SDRLink closed), **each receiver gets its own audio back**: page volume, rig AF gain, ExpertSDR and HDSDR as before.
- The **auto notch** also applies to the WebSDR's ear (since 1.41; before, the audio was taken before it), and so does the **DNR** (since 1.46). If the SDRLINK cable or a decoder is also listening to the WebSDR, the audio is still taken before them (raw audio for them).
- The receiver chosen and the WebSDR's side are kept; diversity itself is off at each start.

### On two WebSDRs (since 1.44)

With no rig or SDR at home, or to compare two distant stations: **two WebSDRs**, one in each ear (space diversity).
- **Right-click Diversity**: **On two WebSDRs (the second one chosen in the box after Diversity)**. A **box** appears right after the Diversity button, with the same favorites list as the WebSDR box. Choose the **second WebSDR** there (or type its address, then Enter). It is remembered.
- **Click Diversity**: the **WebSDR shown** in one ear, the **second one** in the other. The second one opens in a **hidden page** (it is not displayed) and only during diversity; it closes when diversity stops.
- **All the controls stay on the WebSDR shown**: the second one takes its **frequency** and **mode** by itself (and the auto notch when it is on), at each change.
- **WebSDR volume** and **Mute WebSDR** set **both ears**; "WebSDR in the right ear" puts the WebSDR shown on the right.
- Either WebSDR may arrive first: SDRLink delays the one that is ahead (the second one may be up to 4 s behind the WebSDR shown, or about ten seconds ahead). Once locked, the button shows the **gap** between them ("Diversity 0.6 s") and the status bar says which one arrives first.
- A signal **heard on both WebSDRs** is needed to find the delay; both must cover the frequency (for OpenWebRX, the band profile is chosen by itself).
- Hidden address (right-click the page): the second WebSDR box shows stars too.
- Going back to the rig, ExpertSDR or HDSDR (same right-click) hides the box; the second WebSDR chosen is kept.
- Two WebSDRs at once means twice the data received; a full KiwiSDR may refuse the second connection.

## 10-band equalizer (since 1.54)

**EQ** button, on the audio row just after Diversity. One window sets two equalizers, taken from HamRadioLink:

- **Receive (WebSDR and rig heard on the PC)**: **click EQ**. The WebSDR audio goes through 10 peaking filters (31 Hz to 10 kHz, ±12 dB; slider up = gain), after the notch and the DNR, before the volume. The WebSDR ear in diversity (and the second WebSDR) is equalized too. The **rig heard on the PC** ("Also hear the rig on the PC", right-click Mute TRX) goes through the same equalizer as soon as it is on. The **SDRLINK cable** and the decoders keep the raw audio.
- **Transmit (PC microphone to the rig)**: **right-click PTT** (or right-click EQ). The microphone sent to the rig goes, in this order, through the **noise gate**, the **equalizer**, the **compressor** and the **limiter**. It only works when **PC microphone to the rig** is ticked.

In the window:

- **Equalizer on**: on / off; the sliders keep their settings when it is off. **Preset…**: Flat, Clear voice (presence), Bass cut, Warm, Softened treble, DX (boosted midrange). **Right-click a slider**: back to 0 dB. The curve shows the resulting response.
- **Noise gate** (transmit): mutes the microphone while its level stays below the **threshold** (-80 to -10 dB, -50 at first); it opens in 2 ms, stays open 100 ms after the last sound, then closes in **Close time** ms (150 at first). "Gate: open / closed" shows its state.
- **Compressor / limiter** (transmit): **threshold** (-40 to 0 dB), **ratio** (1:1 to 20:1), **output gain** (0 to 24 dB), **attack** and **release** (ms); the **limiter** never lets the peak go above its **ceiling** (-12 to 0 dB). "Gain reduction" shows the current compression.
- Each setting applies at once and is kept after a restart (and in the settings export).
- The button shows what is on: **EQ RX** (receive), **EQ TX** (transmit, microphone sent to the rig), **EQ RX+TX**; it is green when either one runs (colours of your choice, right-click).

## Translation of received speech (since 1.62)

**Translation** button, on the WebSDR row just after **Mode?** (since 1.67; before: audio row, after EQ). Received speech is transcribed and translated by **Google Gemini**, shown, and read aloud by a Windows voice if you wish.

- **Free key (once)**: right-click Translation > **Settings**, open https://aistudio.google.com/apikey (Google account), "Create API key", paste the key, then **Test the key**. The key is stored encrypted for your Windows account: unreadable in settings.ini, to be pasted again after importing the settings on another PC.
- **Click Translation**: on / off (without a key, the settings open). The translation window opens on SDRLink's screen: time, language heard, text heard in grey, translation in bold (text only if it is already in your language). Buttons **Read aloud**, **Always on top**, **Clear**, **Settings…**. **Closing the window stops the translation.**
- **Reception listened to**: the same as the decoders (FreeDV, digital modes): the rig, otherwise the WebSDR, ExpertSDR or HDSDR. On the WebSDR, the audio is taken after the notch and the DNR.
- **Settings**: translation language (the interface language at first), Gemini model (gemini-3.5-flash-lite; gemini-3.5-flash takes over if the first one is overloaded or has used up its quota), voice (automatic: the first Windows voice of the language) and speed, **Read the translation aloud**, **Mute received audio while reading**.
- **Voice**: played by the WebSDR page, so on the same output as the WebSDR, regardless of its volume and of Mute WebSDR. One sentence at a time; if several arrive, only the latest one waits its turn. While reading (option ticked at first), the WebSDR and the rig heard on the PC are muted, but the reception is still listened to and translated; the voice is never translated again. If Windows has no voice for the language, a message says so (Windows Settings > Time & language > Speech).
- **Splitting**: a sentence ends after 0.8 s of silence (15 s at most); noise alone is not sent; one request every 4 s at most (waiting sentences are sent together).
- **Transmitting**: if the translation listens to the rig, nothing is listened to or read while transmitting. A WebSDR is still translated (another program may transmit FT8 meanwhile).
- **Google servers overloaded** (503 "high demand" error, since 1.63): this is not a quota problem. Message "Google servers overloaded (not a quota problem), new try in a few seconds"; the sentence is sent again once 4 s later, then dropped if Google is still overloaded.
- **Free quota**: per-minute quota reached = "new try in 1 minute". Daily quota used up on both models = "resumes around HH:mm" message, nothing more is sent, **orange** button, then automatic restart (reset by Google at midnight Pacific time, 9 am in France).
- The received audio is sent to Google while translating. Good results on a strong, clean signal; on a weak signal, recognition makes mistakes.

## Frequency memories

- **Memories** button (frequency row, after Save): opens the memories window.
  - **Store the current frequency…**: same window as for adding a favorite, with **Name** (nickname, optional), **Frequency** in kHz, **Mode** (or "mode unchanged"), **List**, **Preamp** and **Power** (see below).
  - **Clicking a memory** changes the frequency at once (rig and WebSDR) and the mode if it is stored; the window stays open so you can move on to another one. Enter does the same.
  - **Edit…**, **Remove…** (or the Delete key).
  - Memory lists as for favorites: **List** menu (or "All lists"), right-click to rename, **New list** (10 at most), **Delete list…** (with its memories, after confirmation).
  - **Digital modes** list (last in the **List** menu, since 1.28, as in PhoneSDRLink): the **usual frequencies** of the chosen digital mode, amateur bands from **1.8 to 440 MHz**, from the WSJT-X and JS8Call lists, the IARU band plans and common practice (Olivia, Contestia, Hell, WEFAX stations). It follows the **mode in use**: when a decoder is running (digital modes button or FreeDV auto), the window opens directly on this list and this mode. On the right: the **mode** (FT8, FT4, FT2, WSPR, JT9, JS8, CW, RTTY, PSK, Olivia, Contestia, Hell, SSTV, WEFAX, FreeDV) to see the frequencies of another mode, and the **IARU region** (1 Europe-Africa at first, 2 Americas, 3 Asia-Pacific; remembered): frequencies specific to a region are marked (R1), (R2)… A click goes there, with the frequency's mode (USB, LSB, CW or FM); **Edit…** chooses its **preamp** (since 1.41) and its **power** (since 1.42); only these fields can be changed; kept for that frequency, `MemDigiPre=` and `MemDigiPwr=` lines of the settings; **Copy…** (in place of Remove…) adds it to one of your lists. These are frequencies in common use: they may change and do not replace each country's band plan.
- **Right-click** Memories: store the current frequency without opening the window.
- **▾** button on the right: the **last 20 memories used**, the most recent at the top. A memory that has a name (nickname) is shown by its name, otherwise by its frequency. One click goes there. At the bottom: Memories… and Clear this list.
- Memories are kept in the settings (`settings.ini`, `Mem=` lines).

### Stored preamp (since 1.41)

- In a memory's window (Store the current frequency…, Edit…), the **Preamp** choice: **(preamp unchanged)** at first, or a setting of the rig's preamp. When the memory is recalled (click, ▾ list, memory scan), the rig switches to that setting **just after the frequency** (most rigs keep the preamp per band). The status bar says so ("Memory "40 m": 7074 kHz, AMP1"). **Preamp** column in the memory list.
- The settings offered are those of the **synchronised rig**: Yaesu **IPO** (no preamp), **AMP1**, **AMP2**; on the **FTdx5000**, **IPO1**, **IPO2**, **AMP1**, **AMP2** (IPO2: preamp bypassed, direct feed to the first mixer); Icom **OFF**, **P.AMP1**, **P.AMP2**; Kenwood and Elecraft **OFF**, **PRE** (PRE 1 / PRE 2 on the TS-890S, K3 and K4). With no rig connected: no preamp, preamp 1, preamp 2.
- Yaesu's IPO means "no preamp" on other brands. A memory made for another rig gets the nearest setting: AMP2 becomes AMP1 on a rig with a single preamp, IPO2 becomes IPO (or OFF) on rigs other than the FTdx5000.
- Rigs controlled, settings offered and exact CAT command for each: see the table "Preamp: by interface and by rig" below.
- Through the **other interfaces**:
  - **Hamlib**: `L PREAMP`, from the preamp list given by rigctld, only for a rig of the list above (the FTdx5000's IPO2 is not available through Hamlib);
  - **OmniRig**: the command of the model chosen in OmniRig is sent as is (Icom: the model's default CI-V address);
  - **Ham Radio Deluxe**: HRD has no preamp command; SDRLink uses the preamp drop-down list or buttons of the rig's HRD window (IPO, AMP 1, AMP 2, P.AMP…; on the **FT-2000**, the **Pre 1** and **Pre 2** buttons: IPO = both off, AMP1 = Pre 1, AMP2 = Pre 2), found when connecting and written to the log. To go to AMP1 or AMP2, only the wanted button is switched on and the other one is **never** switched off (HRD may leave it shown as on; switching it off would send the rig to IPO): AMP1 ↔ AMP2 goes straight across, without IPO in between. Only going back to IPO switches off the button that is on (checked on the FT-2000). The buttons' state is read before writing, then read again at +0.5 s, +1.5 s and +3 s and sent again if the rig reloaded its per-band preamp memory after the frequency change;
  - **TCI** (ExpertSDR, Thetis…): the TCI protocol (up to version 2.1) has no preamp command: nothing is sent.
- **Commands found in HRD 6.8** (the program's internal tables), identical to the manuals: FT-2000 "Pre 1" = `PA01;`, "Pre 2" = `PA02;`, both off = `PA00;` (IPO); FTdx5000 list "IPO 1, Amp 1, Amp 2, IPO 2" = `PA00;` `PA01;` `PA02;` `PA03;` (receiver B: `PA10;`…`PA13;`); Kenwood "Pre" = `PA0;` / `PA1;`; TS-990 "Pre (MAIN)" = `PA00;` / `PA01;`. The HRD IP server has no raw CAT command: SDRLink goes through these buttons and lists, recognised by their name or by their choices (IPO, Amp, P.AMP, Pre).
- If the rig or interface cannot change the preamp, the memory is recalled without it and the status bar says so.
- In `settings.ini`, the preamp is the 6th field of the `Mem=` line (missing = unchanged); versions before 1.41 ignore it.

### Preamp: by interface and by rig

| Interface | How the preamp is switched | Rigs concerned |
|---|---|---|
| COM port (direct CAT) | CAT command of the table below, sent just after the frequency | the rigs of the table |
| OmniRig | the same command, sent as is by OmniRig; the rig is recognised by the name chosen in OmniRig; Icom: the model's default CI-V address | the rigs of the table |
| Ham Radio Deluxe | preamp buttons or list of the rig's HRD window (HRD accepts no raw CAT command), found when connecting and written to the log; FT-2000: **Pre 1** / **Pre 2** buttons | depends on the rig's definition in HRD |
| Hamlib (rigctld) | `L PREAMP <dB>`, values given by rigctld (1st = preamp 1, 2nd = preamp 2) | the rigs of the table, limited to the settings Hamlib knows (no IPO2 on the FTdx5000) |
| TCI (ExpertSDR, Thetis…) | none: the TCI protocol has no preamp command | none |

All SDRLink rigs (commands taken from the manufacturers' CAT manuals and cross-checked with Hamlib, flrig and HRD 6.8; "Hamlib": from Hamlib only, a command the rig does not know is simply refused). Icom: CI-V frame `FE FE <address> E0 16 02 <value> FD`.

| Brand | Model | Settings offered and CAT command | Source |
|---|---|---|---|
| Yaesu | FT-450/450D | IPO `PA00;`, AMP `PA01;` | manual |
| Yaesu | FT-710 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | Hamlib + flrig |
| Yaesu | FT-891 | IPO `PA00;`, AMP `PA01;` | manual |
| Yaesu | FT-950 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FT-991/991A | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FT-2000 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FTdx10 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FTdx101D/MP | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FTdx1200 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | Hamlib + flrig |
| Yaesu | FTdx3000 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FTdx5000 | IPO1 `PA00;`, IPO2 `PA03;`, AMP1 `PA01;`, AMP2 `PA02;` | manual |
| Yaesu | FTdx9000 | IPO `PA00;`, AMP `PA01;` | manual |
| Yaesu | FTX-1 | IPO `PA00;`, AMP1 `PA01;`, AMP2 `PA02;`; 144 MHz `PA10;`/`PA11;`, 430 MHz `PA20;`/`PA21;` | Hamlib |
| Icom | IC-78 | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Icom | IC-703 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-705 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` (> 60 MHz: P.AMP1 max) | Hamlib |
| Icom | IC-706MKIIG | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Icom | IC-718 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-746 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-746PRO | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-756PRO | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-756PROII | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | Hamlib |
| Icom | IC-756PROIII | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | Hamlib |
| Icom | IC-905 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-910H | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-7000 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-7100 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` (> 60 MHz: P.AMP1 max) | Hamlib |
| Icom | IC-7200 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Icom | IC-7300 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7300MK2 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7400 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7410 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7600 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7610 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | Hamlib |
| Icom | IC-7700 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | Hamlib |
| Icom | IC-7760 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | Hamlib |
| Icom | IC-7800 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7850 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-7851 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` | manual |
| Icom | IC-9100 | OFF `16 02 00`, P.AMP1 `16 02 01`, P.AMP2 `16 02 02` (> 60 MHz: P.AMP1 max) | manual |
| Icom | IC-9700 | OFF `16 02 00`, P.AMP `16 02 01` | manual |
| Kenwood | TS-480 | OFF `PA0;`, PRE `PA1;` | Hamlib + flrig |
| Kenwood | TS-570 | OFF `PA0;`, PRE `PA1;` | manual |
| Kenwood | TS-590S/SG | OFF `PA0;`, PRE `PA1;` | manual |
| Kenwood | TS-890S | OFF `PA0;`, PRE 1 `PA1;`, PRE 2 `PA2;` | manual |
| Kenwood | TS-990S | OFF `PA00;`, PRE `PA01;` | manual |
| Kenwood | TS-2000 | OFF `PA0;`, PRE `PA1;` | manual |
| Kenwood | TS-B2000 | OFF `PA0;`, PRE `PA1;` | as TS-2000 |
| Elecraft | K2 | OFF `PA0;`, PRE `PA1;` | manual |
| Elecraft | K3/K3S | OFF `PA0;`, PRE `PA1;`, PRE 2 `PA2;` | manual |
| Elecraft | K4 | OFF `PA00;`, PRE 10 dB `PA11;`, PRE 2 `PA21;` | manual |
| Elecraft | KX2 | OFF `PA0;`, PRE `PA1;` | manual |
| Elecraft | KX3 | OFF `PA0;`, PRE `PA1;` | manual |
| Xiegu | G90 | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Xiegu | X108G | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Xiegu | X5105 | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Xiegu | X6100 | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |
| Xiegu | X6200 | OFF `16 02 00`, P.AMP `16 02 01` | Hamlib |

No CAT preamp command (the preamp is set by hand):
- **Yaesu**: FT-100/100D, FT-600, FT-650, FT-736R, FT-747GX, FT-757GX, FT-757GXII, FT-767GX, FT-817, FT-817ND, FT-818, FT-818ND, FT-840, FT-847, FT-857, FT-857D, FT-890, FT-897, FT-897D, FT-900, FT-920, FT-990, FT-1000, FT-1000D, FT-1000MP, FT-1000MP Mark-V, FT-1000MP Mark-V Field
- **Icom**: IC-271, IC-275, IC-375, IC-471, IC-475, IC-575, IC-706, IC-706MKII, IC-707, IC-725, IC-726, IC-728, IC-729, IC-735, IC-736, IC-737, IC-738, IC-751/751A, IC-756, IC-761, IC-765, IC-775, IC-781, IC-820H, IC-821H, IC-970, IC-1275
- **Kenwood**: TS-50S, TS-60S, TS-140S, TS-440S, TS-450S, TS-680S, TS-690S, TS-711, TS-790, TS-811, TS-850S, TS-870S, TS-930S, TS-940S, TS-950S, TS-950SDX

### Stored power (since 1.42)

- In a memory's window, **Power** line: tick **set to** and enter the **watts**. Unticked (the default), the rig power is **left alone**. When the memory is recalled (click, ▾ list, memory scan), the rig receives this power **just after the frequency**. The status bar says so ("Memory "40 m": 7074 kHz, 50 W"). **Power** column in the memory list.
- Also for the frequencies of the **Digital modes** list: **Edit…** sets their preamp and power there (`MemDigiPwr=` line of the settings), used again when choosing a digital mode tunes to its frequency. Handy for, say, 30 W on FT8 and 100 W on SSB.
- Useful on rigs that keep only one power per **category** (the FT-891 has just six: HF SSB, HF AM, HF other modes, and the same on 50 MHz): the memory gives the wanted power **band by band**.
- **Safeguards** (too much power can damage an amplifier or an antenna):
  - **Ceiling** (same line, 100 W at first): it applies to **every** memory; a memory above it is brought down to the ceiling. Set it for your amplifier and antenna (`PowerLimit=` line of the settings);
  - **never while transmitting**: if the rig is transmitting when a memory is recalled, the power waits for the **return to receive** (the frequency changes at once);
  - the value is also kept within the **rig's limits** (for example 5 W minimum on the FT-891), and the rig limits it itself by band and mode (in AM, the FT-891 does not go above its AM power);
  - when the command is a **proportion** (Icom, Hamlib, TCI), SDRLink counts on the maximum power of the **most powerful version** of the rig: when in doubt, the rig gives **fewer** watts than asked, never more;
  - only rigs whose command is confirmed are driven: the others are recalled without changing the power, and the status bar says so.
- By interface:
  - **COM port** and **OmniRig**: command from the table below (through OmniRig, sent as is for the model chosen in OmniRig; Icom: the model's default CI-V address);
  - **Hamlib**: `L RFPOWER <0 to 1>`, proportion of the maximum power given by rigctld (`\power2mW`), otherwise by the table; only for a rig of the table whose power Hamlib can set;
  - **TCI** (ExpertSDR, Thetis…): `drive` as a percentage, with **% = watts**: exact on a 100 W unit (SunSDR2 DX), fewer watts on a smaller one (on a 20 W SunSDR2 Pro, 50 "W" gives 50 %, that is 10 W). Offered once the TCI server has announced its setting;
  - **Ham Radio Deluxe**: **no power through HRD** in this version. HRD has no raw CAT command, and the scale of its power slider ("RF power percentage", 0 to 255 on the FT-2000) is not documented: a mistake could give more watts than asked. It will be added after a test on a real rig.
- In `settings.ini`, the power is the 7th field of the `Mem=` line (empty or missing = unchanged); older versions ignore it.

### Power: by interface and by rig

| Interface | How the power is set | Rigs |
|---|---|---|
| COM port (direct CAT) | command from the table below, after the frequency, never while transmitting | the rigs of the table |
| OmniRig | the same command, sent as is by OmniRig; rig recognised by the name chosen in OmniRig | the rigs of the table |
| Hamlib (rigctld) | `L RFPOWER <0 to 1>` (watts ÷ maximum power) | the rigs of the table whose power Hamlib can set |
| TCI (ExpertSDR, Thetis…) | `drive:0,<%>;` (or `drive:<%>;` on an older server), % = watts | TCI units, once they have announced their `drive` |
| Ham Radio Deluxe | none (HRD slider scale not documented) | none |

Maximum power: that of the most powerful version of the model (FT-2000D, FTdx101MP, TS-480HX…); the rig itself brings the value within its limits. Icom: CI-V frame `FE FE <address> E0 14 0A <BCD level> FD`, level proportional to the band's maximum power.

| Brand | Model | Power (W) | Command |
|---|---|---|---|
| Yaesu | FT-450/450D | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FT-710 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FT-891 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FT-950 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FT-991/991A | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FT-2000 | 5 to 200 | `PC005;` … `PC200;` |
| Yaesu | FTdx10 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FTdx101D/MP | 5 to 200 | `PC005;` … `PC200;` |
| Yaesu | FTdx1200 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FTdx3000 | 5 to 100 | `PC005;` … `PC100;` |
| Yaesu | FTdx5000 | 10 to 200 | `PC010;` … `PC200;` |
| Yaesu | FTdx9000 | 5 to 400 | `PC005;` … `PC400;` |
| Icom | IC-703 | 1 to 10 | `14 0A 0000` … `14 0A 0255` (255 = 10 W) |
| Icom | IC-705 | 1 to 10 | `14 0A 0000` … `14 0A 0255` (255 = 10 W) |
| Icom | IC-706MKIIG | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on HF / 50, 50 W on 144, 20 W on 430) |
| Icom | IC-718 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-746 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-746PRO | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-756PRO | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-756PROII | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-756PROIII | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-905 | 1 to 10 | `14 0A 0000` … `14 0A 0255` (255 = 10 W) |
| Icom | IC-910H | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on HF / 144, 75 W on 430, 10 W on 1200) |
| Icom | IC-7000 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on HF / 50, 50 W on 144, 35 W on 430) |
| Icom | IC-7100 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on HF / 50, 50 W on 144, 35 W on 430) |
| Icom | IC-7200 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7300 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7300MK2 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7400 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7410 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7600 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7610 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W) |
| Icom | IC-7700 | 1 to 200 | `14 0A 0000` … `14 0A 0255` (255 = 200 W) |
| Icom | IC-7760 | 1 to 200 | `14 0A 0000` … `14 0A 0255` (255 = 200 W) |
| Icom | IC-7800 | 1 to 200 | `14 0A 0000` … `14 0A 0255` (255 = 200 W) |
| Icom | IC-7850 | 1 to 200 | `14 0A 0000` … `14 0A 0255` (255 = 200 W) |
| Icom | IC-7851 | 1 to 200 | `14 0A 0000` … `14 0A 0255` (255 = 200 W) |
| Icom | IC-9100 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on HF / 144, 75 W on 430, 10 W on 1200) |
| Icom | IC-9700 | 1 to 100 | `14 0A 0000` … `14 0A 0255` (255 = 100 W on 144, 75 W on 430, 10 W on 1200) |
| Kenwood | TS-480 | 5 to 200 | `PC005;` … `PC200;` |
| Kenwood | TS-570 | 5 to 100 | `PC005;` … `PC100;` |
| Kenwood | TS-590S/SG | 5 to 100 | `PC005;` … `PC100;` |
| Kenwood | TS-890S | 5 to 100 | `PC005;` … `PC100;` |
| Kenwood | TS-990S | 5 to 200 | `PC005;` … `PC200;` |
| Kenwood | TS-2000 | 5 to 100 | `PC005;` … `PC100;` |
| Kenwood | TS-B2000 | 5 to 100 | `PC005;` … `PC100;` |
| Elecraft | K3/K3S | 1 to 110 | `PC001;` … `PC110;` |
| Elecraft | KX2 | 1 to 12 | `PC001;` … `PC012;` |
| Elecraft | KX3 | 1 to 15 | `PC001;` … `PC015;` |

No power command driven by SDRLink (the power is set by hand):
- **Yaesu**: FT-100/100D, FT-600, FT-650, FT-736R, FT-747GX, FT-757GX, FT-757GXII, FT-767GX, FT-817, FT-817ND, FT-818, FT-818ND, FT-840, FT-847, FT-857, FT-857D, FT-890, FT-897, FT-897D, FT-900, FT-920, FT-990, FT-1000, FT-1000D, FT-1000MP, FT-1000MP Mark-V, FT-1000MP Mark-V Field, FTX-1
- **Icom**: IC-78, IC-271, IC-275, IC-375, IC-471, IC-475, IC-575, IC-706, IC-706MKII, IC-707, IC-725, IC-726, IC-728, IC-729, IC-735, IC-736, IC-737, IC-738, IC-751/751A, IC-756, IC-761, IC-765, IC-775, IC-781, IC-820H, IC-821H, IC-970, IC-1275
- **Kenwood**: TS-50S, TS-60S, TS-140S, TS-440S, TS-450S, TS-680S, TS-690S, TS-711, TS-790, TS-811, TS-850S, TS-870S, TS-930S, TS-940S, TS-950S, TS-950SDX
- **Elecraft**: K2, K4
- **Xiegu**: G90, X108G, X5105, X6100, X6200

## Status bar (messages at the bottom of the window)

- **Right-click** the status bar: the **last 20 messages**, the most recent at the top, with their time.
- Clicking a message **hides that type of message** (ticked ✓): it is no longer shown in the bar, but stays in the list of last messages. Messages that differ only by a name or a number (""A" added to "HF"", ""B" added to "VHF"") are of the same type. Clicking again shows it again.
- **Show all hidden messages again**: cancels all hiding. The hidden types are kept for the next launch.
- The message "SDRLINK cable: no virtual audio cable found" disappears as soon as the cable is set to **Off**.

## Settings import / export

**Import/Export ▾** button (1st row, after "Check for updates"): to get exactly the same configuration on another computer, or to keep a backup. Right-click: button colour.
- All SDRLink settings are in a single file: **`%APPDATA%\SDRLink\settings.ini`** (for example `C:\Users\<name>\AppData\Roaming\SDRLink\settings.ini`). The log `sdrlink.log` is next to it.
- **Export all settings…**: saves this file wherever you want (Documents by default, named `SDRLink-reglages-<date>.ini`), with the current state: interface and rig (COM port, baud rate, TCI, HRD, Hamlib…), synchronisation, offset, favorites and their lists, memories, frequency history, language, dark mode and palette, button look, control panel position, button colours, text size, REC (folder, sound card, colour), Auto Reset WebSDR (Auto, time), SDRLINK cable, scan (setting, skipped ranges and scan profiles), volumes, window size and position, etc.
- **Import settings…**: choose an exported file. A window asks **what to import**, with one tick box per part (just one or several):
  - **Configuration** (rig, interface, display, colours, language…: everything that is not in the next three boxes);
  - **WebSDR** (favorites, favorite lists, last WebSDR opened, volume of WebSDRs that are not favorites);
  - **Frequency memories** (memories and memory lists);
  - **Scan** (Scan setup setting, skipped ranges and scan profiles).
  - A part missing from the file is greyed out ("not in the file"). A part left unticked keeps the current settings.
  - For the favorites, memories and scan profiles already in SDRLink, choose:
    - **keep them and add those of the file** (default, no duplicates: same address in the same list for a favorite, same name, frequency and mode for a memory, identical profile for the scan). Extra lists in the file are created with their name; a profile of the file with the name of another profile is renamed "name (2)"; 10 profiles at most. The current Scan setup setting does not change;
    - **delete them and replace them with those of the file**.
  - A ticked configuration is always replaced by the one in the file.
  - **A setting the file does not mention does not change** (since 1.45): for example, a file exported by an older version, without the FreeDV and TRX-on-PC volumes, keeps the current volumes. Before, a setting missing from the file went back to its default value.
  - Then **Import**: SDRLink restarts with the resulting settings. The previous settings are kept in `settings.avant-import.ini` (same folder): to go back, import that file with everything ticked and "delete them" chosen. The log shows what was added.
- A file that does not contain SDRLink settings is refused (message in the status bar).
- On another computer, check what depends on the machine: rig COM port, sound cards (SDRLINK cable, rig sound card for REC), rigctld path, recordings folder. A missing rig sound card is shown as "not connected" in the REC menu; if the window position falls outside the screens, it is ignored.
- Browsing data of the WebSDR pages (cookies, cache) is not part of the settings and is not exported.

## Resetting the program

**Right-click Import/Export > Reset the program…** (since 1.22): to start again from scratch, fully or partly, for example if the WebSDR pages stay empty (white window, as without Internet) although Internet works.
- **Full reset (all settings, memories and colours are lost)**: SDRLink becomes as at its first installation (starting HF list, new WebSDR search and position asked again if Windows does not give it, no memories, no scan, original colours, browser data deleted).
- **Partial reset** (default choice), one box per part, one or several:
  - **Frequency memories**;
  - **Scan** (setting, skipped ranges and scan profiles);
  - **Colours** (buttons, REC, palette);
  - **WebSDR** (favorites and favorite lists, back to the starting ones: HF list, then a new search for WebSDRs within 2000 km in "To sort");
  - **Configuration** (rig, interface, sync, audio, display, language, name…: everything else);
  - **Built-in browser data** (cache, cookies, settings kept by the WebSDR sites): **try this first if the WebSDR pages no longer show**. SDRLink's settings are not touched.
- **Reset** stays greyed out until something is chosen; **Cancel** is the default button. A confirmation is asked ("No" by default), then SDRLink **restarts** and does the reset at startup.
- The previous settings are kept in `%APPDATA%\SDRLink\settings.avant-reinitialisation.ini`: to go back, **Import/Export > Import settings…** and choose that file. Deleted browser data does not come back (the sites simply ask for their choices again).
- If the browser data cannot be deleted (files still open), SDRLink tries again at the next startup; the log says so.
- **SDRLink updates never reset anything**: the settings are in `%APPDATA%\SDRLink`, not next to SDRLink.exe; replacing the exe keeps them all.

## Updates

**Check for updates** button (1st row, after "Text size…"): since 1.27, the box is **inside the button**, left of the text.
- **Click the box** (ticked by default): automatic check at startup yes / no. Ticking or unticking opens nothing.
- **Click anywhere else on the button** (or Enter / Space when it has the focus): immediate check ("Checking GitHub for updates…" in the status bar), then the update window opens in every case, with a matching text: new version available, "You are using the latest version of SDRLink" or "Could not reach GitHub". At the bottom, it says whether the automatic check is on or off and how to change it.
- **Right-click**: button colour.

Box ticked: at startup, if the Internet answers, SDRLink looks up the latest version published on GitHub. If there is a newer one, a window opens (since 1.18): it shows the version in use and the latest published version, with the direct link to that version's page (download and what's new) and the link to the list of all versions (https://github.com/F5pbgLudovic/SDRLink/releases, where the latest one is marked "Latest"). The **Open the update page** button opens that page in the browser; **Later** closes the window. A green block "⚠ Update Vx.y available: click to download it" (since 1.80; before, an orange link) also stays at the bottom right of the window, in the status bar (also visible in reduced and mini views): one click opens this window again (since 1.27; before, it opened the page). To stop these notices, untick the button's box.

**Automatic update** (since 1.27): in this window, the big green button **➜ Update to Vx.y automatically now** (since 1.80; before, an orange link; it is also the Enter key button) does everything by itself:
- it downloads the new version's `SDRLink.exe` from GitHub, with a progress bar and a **Cancel** button;
- it checks the file: size, **SHA-256 fingerprint** published by GitHub and version number; if it does not match, nothing is changed;
- it puts the new version in place of this one, **with the same name `SDRLink.exe` and in the same folder**: a shortcut on the desktop or the taskbar therefore always starts the new version;
- it closes SDRLink (settings saved as usual) and starts the new version, which waits until the old one has completely closed before starting, then **deletes the old version from the disk** (since 1.30; before, it stayed next to it as `SDRLink.previous.exe`). The status bar then shows "SDRLink has been updated to Vx.y; the old version has been deleted." If Windows still locks the old file, it is deleted at the next start. `SDRLink.previous.exe` copies left by updates before 1.30 are deleted too.

The settings do not move (they are in `%APPDATA%\SDRLink`). If something fails (antivirus blocking or deleting the file, a folder SDRLink is not allowed to write to such as `Program Files`, Internet down…), SDRLink stays as it is, explains why and offers to open the download page. **The links to the version page and to all versions stay in the window**: some antivirus programs do not like a program that replaces itself, so you can always download by hand. The automatic update works from a version that contains it (1.27 or later) to a newer version.

## Troubleshooting

**OmniRig does not work** (no frequency, error on connection): use **OmniRig version 1** (not version 2), run **as administrator** (right-click OmniRig > Run as administrator), and **SDRLink as administrator too**. Since 1.34, SDRLink opens a help window with this advice by itself when OmniRig does not answer.

Settings: `%APPDATA%\SDRLink\settings.ini`. Log: `%APPDATA%\SDRLink\sdrlink.log`. The log is cleared at each launch and contains the connection status and, for HRD, the list of modes received. **Since 1.86** it starts with the computer (Windows, .NET, WebView2, processor, free memory, screens), the **configuration** (interface and link, sync, muting while transmitting, audio outputs, processing…) and the **duration of each start step**. Nothing personal is written (no callsign, position or key). If something goes wrong, send this file.

**Antivirus flagging SDRLink** (for example Norton "IDP.Generic", behavioral protection): this is a **false alarm**. SDRLink is not digitally signed and not widespread, and it does things an antivirus watches: it places its decoders (FreeDV, digital modes, WebView2 loader) in `%LOCALAPPDATA%\SDRLink\runtime` and loads them, it updates itself and may download WebView2 / .NET. What to do: restore the file, add an exclusion for the SDRLink folder and for `%LOCALAPPDATA%\SDRLink` (Norton: Settings > Antivirus > Scans and Risks > Items to Exclude), and if possible report the false positive to the vendor (Norton: https://submit.norton.com). Only download SDRLink from the official GitHub page; the full source code is available there.

Message "Unhandled exception… 0x8007139F" when clicking a `.html` file in the "Import favorites" window: it comes from the **Monaco** preview of **PowerToys**, not from SDRLink (click Continue, the import works). To avoid it: **Alt+P** in the open dialog (hides the preview pane), or in PowerToys > File Explorer add-ons, disable the source code preview (Monaco).

## Licence

Since 1.25, SDRLink is **free software** under the **GNU GPL v3 licence** (`LICENSE` file in the GitHub repository). It comes with no warranty. You may use, study, modify and redistribute it, provided you give the source code under the same licence. Reason: the Olivia / Contestia decoders (Pawel Jalocha's library, taken from fldigi) and JS8 (JS8Call data) are GPL. The other components (FreeDV: BSD; ft8_lib: MIT; RNNoise: BSD; com0com: GPL; WebView2) are listed in `THIRD-PARTY-NOTICES.md`.

## Version history

- **1.91**
  - **Right-click "WebSDR:"**, at the start of the address row: bold text, colour of "WebSDR:", background and text colours of the WebSDR list (box, open list and suggestions).
  - The WebSDR list opened with the arrow closes as soon as you click in the box where you type or start typing: it no longer gets mixed up with the search suggestions. The same goes for the second WebSDR box.
- **1.90**
  - **The voice** (**Voice** button, after **Shortcuts**): SDRLink says the frequency, the band, the mode, the start of transmission, the open WebSDR and its messages, and answers twelve commands. Windows voices in SDRLink's language or, in French, the recorded voice F5PBG (1931 words, supplied: SDRLink.exe grows to 40 MB). Off at first. Red button when on, colours by right-click.
  - **Spoken orders**: hold the Menu key and speak to change the frequency, band, mode, volume, etc. Never any transmission by voice. To be ticked in the **Voice** window.
  - Every window and menu can be used from the keyboard and is spoken; a yellow frame shows the element reached with Tab. The frequency keypad and the Mem list accept Tab.
  - **+** and **−** keys to click, move and confirm; **Esc** closes the open menu or window.
  - "SDRLink" is spoken when you pick it with Alt+Tab.
  - The WebSDR no longer stays in another mode than the rig (WebSDR on LSB with the rig on USB at 7074): with **both ways** sync, it takes the rig's mode back within a few seconds. The mode of the band is only set when changing band.
  - **Sync off**: frequency orders say "radio" or "web S D R"; otherwise SDRLink asks.
  - **Sources remembered**: at start, SDRLink restores the Mute buttons as they were when it closed. The first time, only the WebSDR is heard.
  - The SDRLink voice goes before NVDA, JAWS or Narrator, and lets HamRadioLink speak.
- **1.89**
  - **Floating PTT key**: clicking it with no rig connected shows "Rig not connected" on the key for 3 s (in WebSDR page only view, the status bar message could not be seen); the box is also in the right-click menu of a round button of the page.
- **1.88**
  - **Fewer resources**: SDRLink window minimized to the taskbar = WebSDR page no longer drawn (measured: 1.8 % of the processor instead of 2.9 %, graphics card almost at zero); sound, sync and decoders go on, also in mini view. Grouping the sound in the Windows volume mixer takes half the work. Tried on a test copy, not yet with the rig while the window is minimized.
- **1.87**
  - **Shortcuts** (button after **SDRLINK cable ▾**): list of SDRLink commands; shortcut learnt by typing the keys; Windows shortcuts, typing keys and shortcuts already taken are refused; box to **hide the button** of a command (important commands stay shown); **Reset the display** shows everything again without touching the shortcuts. Shortcuts typed in the WebSDR page have not been tried with a real keyboard.
- **1.86**
  - **Faster start**: the window was created too early, and each text and colour started the layout again. Measured: window shown in 5.5 s instead of 9.9 s, window settings in 1 s instead of 5 s. Same look (compared pixel by pixel).
  - **Log**: at start, the computer, the configuration and the duration of each start step (nothing personal).
  - **wfview Client**: new name of the wfview interface; without a link, a **help window** with the **reason found** (wfview not running, port refused, no answer, no frequency) then the things to check. Never tried with a real wfview linked to a rig.
- **1.85**
  - **Stronger WebSDR muting while transmitting**: with "Mute WebSDR while transmitting" ticked, the audio is also set to zero inside the page (like **Mute WebSDR**), on top of the page's speaker. User report (FT-991A through OmniRig): the log reported the WebSDR audio as muted, but the sound went on and caused feedback. Nothing changes when the box is unticked.
  - **Tooltips** on **QSY** and **Save**.
  - **Frequency keypad**: the **Mem** list no longer blocks the keypad; the keypad's **Cancel** also closes it.
- **1.84**
  - **Windows 11 refuses com0com** (April 2026 update, cross-signed driver, error code 52): the **Virtual COM port…** window detects it, explains it in red and offers **Allow com0com…** (removal of the only Windows rule that blocks these drivers, through CiTool, then restart; Secure Boot and memory integrity kept). Not yet tried on a real Windows 11 that blocks com0com.
- **1.83**
  - **Ready-made first start**: dark mode, black background and AI Neon buttons, proportions kept; **HF** list of 20 tried HF WebSDRs, with their volume; search for WebSDRs **within 2000 km** (instead of 1500) put in "To sort"; "Creating the WebSDR list, please wait…" panel during the search; the first WebSDR of HF opens once the list is created.
  - **Position window** in French and English, **blocking** (on top, in the middle of SDRLink, sound and flashing if you click in SDRLink; only SDRLink's close cross closes it, and the position is asked again at the next start), with a **country choice** in addition (the Windows one already chosen).
  - **Language from the country** at the first start (France: French, Germany: German…, otherwise English).
- **1.82**
  - **WebSDR volume linked to the WebSDR page volume** (websdr.org, KiwiSDR, OpenWebRX, UberSDR, PhantomSDR): both sliders move together, 100 % = top of the page scale. Right-click the WebSDR volume slider to turn it off.
  - **Lossless sound on UberSDR**: right-click Mute WebSDR, kept after a restart.
- **1.81**
  - **Sound card and sound boost of the WebSDR and the rig**: right-click Mute WebSDR or Mute TRX. Choice of the output card (default: Windows output, as before), for example a virtual cable for OBS or headphones, and boost 0 / +10 / +20 dB with soft clipping.
- **1.80**
  - **Update easy to see**: in the update window, “Update automatically” is now a big green button (Enter key) instead of a link; the status bar notice is a green block.
  - **A single SDRLink slider in the Windows volume mixer**: the WebSDR sound, played by the web engine, appeared under “Microsoft Edge WebView2” and the “SDRLink” slider did not move. All SDRLink sound is now set by the single “SDRLink” slider, shown in the mixer as soon as SDRLink starts, even without sound. SDRLink remembers its level and, when closing, puts the web engine back to 100 % so the volume of other programs using it is not changed.
  - **SDRLink no longer opens twice**: two SDRLink open at the same time fought over the radio, the ports (TCI, virtual COM port) and the settings. Starting SDRLink again while it is already open now brings its window to the front.
- **1.79**
  - **Button colours when switching light / dark**: TCI server, Virtual COM port, EQ, Translation, FreeDV auto, TUNE and REC went back to the theme colour (grey) instead of keeping the colour of their state (green when running…) until the next click; fixed.
- **1.78**
  - **TCI server after an automatic update**: it did not start (port wrongly kept by the new version) until SDRLink was restarted; fixed. Port not free yet at startup: new attempt every 2 s for 30 s.
- **1.77**
  - **WebSDR page only** (right-click a share, + or − round button, off at first): all SDRLink rows and the status bar hidden, only the page is left; the same right-click brings everything back.
- **1.76**
  - **WebSDR no longer answering**: search for a nearby address on the same machine (other port, http / https), offered with correction of the favourite; otherwise a clear message. Right-click the page: **Open in the browser**.
- **1.75**
  - **Floating PTT key** (right-click PTT): when SDRLink is no longer visible, a plain PTT key stays on top in the chosen screen corner (top / bottom, left / right); a click switches to transmit or receive.
- **1.74**
  - **Turn the rig's Monitor off while hearing the rig on the PC** (right-click Mute TRX): rig MONI off while listening on the PC, back on afterwards (FT-2000 monitoring relay clicking when transmitting with the AF at 0).
  - **PTT button**: return to receive shown at once (no more intermediate "● TX" state while waiting for the rig); when transmitting, the rig AF is no longer set to zero (relay switched for nothing), nor its listening on the PC muted (click in the speakers): the rig goes silent by itself.
  - Scan **voice detection** (right-click Scan, off at first): listens to the reception of the usual listening (rig, WebSDR, ExpertSDR; ColibrinanoLink and HDSDR on Windows 11), everything silent while scanning (rig AF at 0 included), stops only on a voice in the chosen language; three engines taking over from each other when a free quota is reached: Google Gemini, Groq Whisper, offline Whisper (no Internet, no limit, 142 MB model downloaded once).
- **1.73**
  - **First start cannot be skipped**: the computer's position, otherwise the locator or coordinates are asked; then the WebSDRs within 1500 km are added automatically to the last favorites list, renamed "To sort".
  - **Mute ColibrinanoLink** and the Mute key of **ColibrinanoLink 1.39** are one and the same, both ways, also in exclusive mode.
  - **Bandwidth to ColibrinanoLink**: sent once per setting, without waiting for ColibrinanoLink (its spectrum no longer freezes).
- **1.72**
  - **Bandwidth** (BW list) also sent, as closely as possible, to the **rig** (direct CAT Yaesu, Icom, Kenwood, Elecraft; TCI; Hamlib; wfview), to **ExpertSDR** (TCI) and to **ColibrinanoLink 1.35**; right-click BW to choose. HDSDR: not possible (no external command). Never tried on a real rig.
- **1.71**
  - Built-in **TCI server** (**TCI server…** button after "Virtual COM port…", off by default): other programs control the rig through SDRLink by TCI (frequency, mode, PTT, Tune, power, volume, receive and transmit audio), each permission can be turned off.
- **1.70**
  - **Virtual COM port…** button moved to the 1st row, after "Auto-connect at startup".
  - **Create a pair…**: the two ports are chosen from lists of free COM numbers, up to COM20 by default (OmniRig).
  - Pair creation and removal fixed: com0com could not find its com0com.inf file (error 2) when Windows started it from System32.
  - Help: installation on Windows 7 SP1 and 8.1 (untested).
- **1.69**
  - **"Sync mode" unticked**: the mode buttons (and the mode of memories and the scan) no longer change the rig's mode, only the WebSDR's; the buttons show the WebSDR's mode.
- **1.68**
  - **HamRadioLink** interface in the list, after Ham Radio Deluxe (same link, port 7809, Serveur button of HamRadioLink).
  - **Transceiver TCI port** as the rig sound card: rig audio over TCI for listening on the PC, REC, diversity and the decoders.
  - **Right-click TRX volume**: transceiver controlled by TCI and transceiver TCI port, as on Mute TRX.
  - **Mute the TRX while hearing the rig on the PC** (right-click Mute TRX): rig AF gain at 0 while listening on the PC.
- **1.67**
  - **Translation** button moved to the WebSDR row, just after **Mode?** (before: audio row, after EQ).
- **1.66**
  - **Look > Prevent the computer screen from going to sleep** (unticked at first); unticked: sleep back as before.
  - Start on a blank page ("about:blank"): the Wessex WebSDR instead.
  - Manual and README: running on Linux with Wine (contributed by Thibaut).
- **1.65**
  - **Auto-connect at startup** without an answer from the rig: disconnected for the session, new attempt at the next start.
  - **Windows never block**: SDRLink stays clickable and always closes; messages on SDRLink's screen, closed by themselves after 2 minutes.
- **1.64**
  - WebSDR **FM squelch**: right-click the FM button, slider 0 to 10, also with the mouse wheel.
  - **Scan with sync off**: neither transmitting nor the rig frequency stops it.
  - **Scan setup**: "Steps back" can be 0 (pause on the frequency where the signal was found).
- **1.63**
  - **Translation**: Google 503 error (servers overloaded) explained in plain words, sentence sent again once instead of being lost.
- **1.62**
  - **Translation of received speech** (**Translation** button after EQ) by Google Gemini (free key), shown and read aloud by a Windows voice, received audio muted while reading, free quota handled (one model takes over from the other, orange button).
- **1.61**
  - **wfview interface**: the rig is driven through wfview (its rigctld server, port 4533); Mute TRX and TRX volume set wfview's volume in the Windows mixer.
- **1.60**
  - **Transceiver controlled by TCI**: Mute TRX and TRX volume set the Thetis receiver 1 volume, which also acts on the VAC sound (Brick SDR heard through VAC1); before, only the Master AF changed, with no effect on the VAC.
- **1.59**
  - **ColibrinanoLink detected like ExpertSDR**: Mute ColibrinanoLink and ColibrinanoLink volume, through the Windows mixer (not in exclusive mode; Mute shared with ColibrinanoLink 1.39 since 1.73).
- **1.58**
  - **Look > Resize keeping the proportions**: the window keeps the screen ratio and all its content (text, buttons, WebSDR page) follows its size, like the full-screen view, only smaller. Unticked at first.
- **1.57**
  - **Transceiver controlled by TCI** (right-click Mute TRX): Mute TRX and TRX volume through the transceiver's TCI server (Brick SDR or Hermes-Lite with Thetis, ExpertSDR…), whatever the rig interface; adjustable port. Mute TRX stays shown (greyed out) even without remote volume, to keep its right-click.
- **1.56**
  - **Better FreeDV decoding**, like FreeDV 2.4.1: real filter to go to 8 kHz, vocoder started as in FreeDV 2.4.1, speech played **without choppiness** (250 ms ahead), SNR threshold at −8 dB, speech announced after 0.3 s. The audio is still decoded in the chosen sideband (LSB → LSB, USB → USB).
  - **WebSDR, favorites and second WebSDR lists** **stay open** until a new click, with **debounce** (they closed by themselves, especially on Windows 11).
  - **Transmission by VOX** (FreeDV, foot switch, microphone) **shown**: red "● TX" PTT button and red RIG frequency, the transmit state being read all the time.
- **1.55**
  - **Auto Reset WebSDR**: the WebSDR is restarted when its sound is lost **even with Mute WebSDR on or the WebSDR volume at 0** (they only cut the PC sound); a KiwiSDR stopped after its 15-minute idle timeout did not come back.
- **1.54**
  - **10-band equalizer** (**EQ** button after Diversity) for the WebSDR audio and the rig heard on the PC, and for the PC microphone sent to the rig with **noise gate**, **compressor** and **limiter** (right-click PTT); taken from HamRadioLink.
- **1.53**
  - **Frequency changed during a scan** on the rig (VFO), in the WebSDR page (wheel, keys), with SDRLink's wheel or by typing a frequency: the scan stops and you stay on the new frequency.
- **1.52**
  - **Scan taken from PhoneSDRLink**: **click** on ▶ Scan = the scan that is set resumes at once (otherwise the first profile, otherwise Scan setup); **right-click** = menu with **Scan of the band** you are in (160 to 6 m, IARU region) and its profiles first, resume, current setting, other profiles.
  - **Pause on signal** in Scan setup: when the S/N of the WebSDR audio goes over the threshold (3 to 40 dB), the scan goes back one step, stops for the chosen time (1 s to 30 min), then goes on after the signal.
  - **Shorter times** (0.05, 0.1, 0.25, 0.5 s) and **scan mode** (suggested from the band) in Scan setup; the **ready scan follows the band** when you change band.
  - **Media keys** (headset, keyboard: Play/Pause stops or resumes, Next / Previous goes back one step) and **scan voice command** ("stop", "start", "plus one", "minus one", offline Windows speech recognition), in the right-click menu of Scan.
  - Scan profiles in the same format as PhoneSDRLink (import / export both ways).
  - **Mode per band** (like PhoneSDRLink): when changing band, the mode kept for the band (otherwise LSB on 160, 80 and 40 m, USB elsewhere up to 70 cm, AM on 27 MHz) is set on the rig and the WebSDR, from 160 m to 70 cm; also within 0.5 MHz of a band; the mode chosen in a band is kept; a new memory suggests the mode of the band.
  - **Extended 27 MHz band** (26000 – 28000 kHz, AM) in the band scan and the mode per band; **Steps back** (1 to 99) for the pause on signal; four example scan profiles on first install.
  - UberSDR: the shown mode and the mode button no longer flicker during the scan; a signal on the first frequency of the scan no longer sends it to the end of the range.
- **1.51**
  - **PC microphone to the rig** (right-click PTT): the chosen microphone is sent continuously to the rig transmit sound card (the same as Tune), with no window, no monitoring, about 20 to 40 ms of delay; other programs keep the microphone. Silent during Tune.
- **1.50**
  - **Three types of automatic notch (DNF)**, to choose in the button's right-click window: **original** (the previous one), **adaptive (NLMS)** (follows drifting whistles, handles as many as there are) and **spectral (FFT)** (the cleanest, only touches steady tones). Each type keeps its own level, 1 to 10.
  - **Notch on the rig audio** played by SDRLink (listening to the rig on the PC, rig ear in diversity): same type, same level and same switch-offs as for the WebSDR (box in the notch window, ticked at first).
- **1.49**
  - **TUNE button** at the end of the PTT row, same shape and aligned with it: 1500 Hz tone on the rig transmit sound card, for 5 s to 1 min. Right-click: sound card, **level from 1 to 100 %** (small window with slider and box, to the left of the menu which stays open; OK goes back to it), duration, **PTT on by CAT or rig VOX**, colours, **Close**.
  - **VFO A or B**: by right-clicking the **RIG** frequency (shown "RIG B"), to control VFO B on rigs that have two (all interfaces except old binary Yaesus).
  - **Virtual COM port**: the rig in direct CAT can be shared with another program (WSJT-X, log…) through a com0com pair; com0com installation, pair creation and **removal** from the window; **green** button while the virtual port is active, also settable while connected.
- **1.48**
  - **Three DNR types**, chosen in the DNR button's right-click menu: **classic** (the one from 1.46), **improved** (MMSE-LSA: much less voice distortion for the same reduction) and **AI** (RNNoise, built-in neural network, no external website: the noise can disappear almost completely between words). Each type's level 1 to 10 is in its submenu (right-click the type). The digital-mode and FreeDV switch-offs apply to all three.
  - **Auto notch (DNF) button**: the box is gone; **click** = on / off (green button when on), **right-click** = the notch window (switch-offs, level, explanation), which also gives the button colours.
  - **DNR on the rig audio** played by SDRLink (listening to the rig on the PC, rig's ear in diversity): same type, same level and same switch-offs as for the WebSDR (right-click box, ticked at first).
- **1.47**
  - **Volumes in 1 % steps**: wheel, arrow keys and click on every volume slider (WebSDR / FreeDV, TRX on PC, TRX, ExpertSDR, HDSDR). The wheel was too fast (6 % per notch with Windows set to 6 lines).
- **1.46**
  - **DNR** (noise reduction): new button after Auto notch (DNF). Click: on / off; right-click: level 1 to 10, off in digital modes and FreeDV, colours. It reduces the hiss of the WebSDR audio, from 12 dB at level 3 to 33 dB at level 10.
  - **SDRLink share link** (share round button): the copied link is on its own, with no text around it. Its page offers to open SDRLink at the same spot (even when it is already open), to listen in the browser or to download SDRLink; on Android, PhoneSDRLink. A share link pasted into the WebSDR box is understood too.
  - **Diversity on the rig**: Mute TRX no longer silences the rig's ear (its loudspeaker is already silent); both channels stay, TRX volume sets the rig's ear.
- **1.45**
  - **TRX volume on PC**: new slider between WebSDR volume and TRX volume when "Also hear the rig on the PC" is ticked. It only sets the audio played again in the PC speakers; REC, diversity and the decoders keep the full audio.
  - **FreeDV volume**: during FreeDV speech, the WebSDR volume slider becomes FreeDV volume and sets the decoded voice (before, a fixed level). It keeps its own value, separate from the WebSDR's.
  - Both new volumes are kept after a restart and exported; on **import**, a setting missing from the file no longer changes.
  - **Diversity with ExpertSDR** fixed: SDRLink waits until ExpertSDR is ready before asking for its audio over TCI; if it stays silent once muted, its volume is turned down to the minimum instead.
- **1.44**
  - **Diversity on two WebSDRs**: right-click Diversity, **On two WebSDRs**; the second WebSDR is chosen in the box after the Diversity button. It is heard without being displayed, follows the frequency and mode of the WebSDR shown, and SDRLink aligns both sounds whichever arrives first.
- **1.43**
  - **Share, + and − round buttons on the WebSDR page** (as in PhoneSDRLink), left click; right-click: 6 positions (corners, top centre, bottom centre), vertical or horizontal. + and −: page zoom kept per WebSDR (forgotten only by the full reset of the WebSDR). **Share**: PhoneSDRLink link copied to the clipboard.
  - **OpenWebRX**: page automatically reduced just enough to show the whole control panel (it went under the top banner on some screens).
  - **Hide the WebSDR address** (right-click the page): stars in the box, the list stays usable.
- **1.42**
  - **Stored power** with each memory and for the frequencies of the **Digital modes** list (in watts, **set to** box; nothing by default), sent on recall just after the frequency, through direct CAT, OmniRig, Hamlib and TCI (not through HRD). **Ceiling** shared by every memory, **never while transmitting** (waits for the return to receive), when in doubt fewer watts, never more. 49 models driven: table in the manual.
- **1.41**
  - **Stored preamp** with each memory, and for the frequencies of the **Digital modes** list (Edit…), also when choosing a digital mode tunes to its frequency (IPO / AMP1 / AMP2 on Yaesu, IPO1 / IPO2 on the FTdx5000, P.AMP on Icom, PRE on Kenwood and Elecraft), applied on recall just after the frequency, in direct CAT, through Hamlib, OmniRig and HRD.
  - **Diversity**: a plain button (click = on / off), fixed width; the **auto notch** also applies to the WebSDR's ear.
  - **Colours per state** on right-click: Diversity, Auto notch, Mode?, digital modes button; colour of ⇄.
  - Favorite lists menu opened again if it closes by itself less than 0.5 s after being opened.
- **1.40**
  - **Diversity** check box (after Reset WebSDR): **diversity listening**, the WebSDR in one ear and the rig, ExpertSDR or HDSDR in the other, the local audio **delayed automatically** to match the WebSDR.
  - **ExpertSDR** decoded (FreeDV auto, digital modes, Mode ?) through its **TCI audio stream**: on Windows 10, capturing a program's audio only gave silence. **HDSDR** is now decoded on **Windows 11** only, for the same reason.
- **1.39**
  - **Mode?** button: several signals in the passband are each read by their own CW, PSK and RTTY decoders; the **FT8 / FT4 slot rhythm** is recognised and gives the WebSDR's sound delay to the decoder.
- **1.38**
  - **Digital modes**: separate window, movable to a **second screen**, and **full screen**; choosing a mode **tunes to its nearest usual frequency**; **Mode?** button that recognises the mode being heard (33 s at most) and starts its decoding.
  - **Receive bandwidth** (BW list) kept for each mode, on every WebSDR and after a restart.
  - **Auto notch**: box inside the button; window with off in digital modes and in FreeDV, **level 1 to 10**.
  - **Steps** of 10, 25 and 50 Hz added; step kept for each mode (CW 10 Hz, AM/FM 1 kHz, others 500 Hz).
  - Fixed: on websdr.org, a CW memory recalled from USB landed 750 Hz off (the mode is now set before the frequency).
- **1.37**
  - **Auto Reset WebSDR**: right-click Reset WebSDR for an **Auto** tick box and a time without sound (10 to 60 s); the WebSDR is restarted on its own when its sound is lost (checked every 10 s, 3 attempts in a row at most), never when the sound is cut on purpose (Mute WebSDR, volume at 0, page volume or mute). The button becomes "Auto Reset WebSDR", same width, two adjustable colours. The full reset moves into this menu.
  - **REC** and **Mute TRX** have the same size as **Mute WebSDR** (REC's narrow / wide choice is gone).
- **1.36**
  - **KiwiSDR: waterfall zoom kept** when SDRLink changes the frequency or the mode (sync, keypad, memories, scan); before, the KiwiSDR went back to the whole-band view. Also checked on websdr.org, OpenWebRX+, UberSDR and PhantomSDR, which already kept their zoom.
- **1.35**
  - **Control panel** button: the panel (from the Interface row to the Mute row) moves from the top of the window to below the WebSDR page, and back; the status bar stays at the bottom, the position is kept.
- **1.34**
  - **Rig link checked**: the button shows "Connecting..." (orange) as long as the rig has not answered, "Disconnect" only when it answers; check 15 s after connecting then every minute, frozen link detected.
  - **OmniRig help** if the rig does not answer (OmniRig version 1, OmniRig and SDRLink run as administrator).
- **1.33**
  - **Look ▾** button: 7 button styles to choose from (Classic, Win3.11, AI Neon, Modern, Glass, Terminal, Metal), without changing the size of the buttons.
- **1.32**
  - **Sync Off**: the kHz box (QSY), memories and the Mem list, the scan and the mode buttons now only tune the **WebSDR**, without touching the transmitter's frequency or mode.
  - **TX safety timeout** (right-click PTT): up to **55 min** (30, 35, 40, 45, 50 and 55 min added).
- **1.31**
  - **Reset WebSDR** button after REC, to restart a stopped WebSDR (idle timeout…): **click** = restart keeping its settings (frequency, mode, filter, zoom, volume); **right-click** = full reset of the current WebSDR (site cookies and settings cleared, as on a first visit).
- **1.30**
  - **Automatic update**: the old version is **deleted from the disk** as soon as the new one has started (no more `SDRLink.previous.exe`); the new one keeps the name `SDRLink.exe`, so desktop shortcuts still work.
  - **Find WebSDRs**: distances start from **your position** instead of the centre of France: the computer's position (Windows location), or a typed locator or coordinates (remembered). "Max distance from the current position". Centre of France only when no position is known.
- **1.29**
  - Background colour **palette**: **64 shades** in dark mode and 64 in light mode, 32 on each side of the button (neutral and cool on the left, warm on the right).
  - **Your own colour** below the palette: **Red**, **Green**, **Blue** values (0 to 255) with a text preview, **Apply**, or **Other colour…** (Windows colour picker).
- **1.28**
  - **Memories**: **Digital modes** list, as in PhoneSDRLink: the usual frequencies of the mode in use (1.8 to 440 MHz) according to the IARU region, opened directly when a decoder is running; **Copy…** to your lists.
  - **SSTV**: if the transmission goes on past the bottom of the picture, the picture scrolls up line by line instead of stopping.
  - **All receivers muted**: digital modes and FreeDV keep decoding (rig or WebSDR).
  - **Changing WebSDR or ◀ Back without the rig** (disconnected or not synchronised): the new WebSDR takes the frequency and mode of the previous one.
- **1.27**
  - **Automatic update**: in the "update available" window, link **➜ Update to Vx.y automatically now**. SDRLink downloads the new version, checks its SHA-256 fingerprint, puts it in place of the exe (the old one is kept as `SDRLink.previous.exe`) and restarts. The links to the download page stay, for antivirus programs that block it. The "⚠ Update available" link in the status bar opens this window again.
  - **"Check for updates" button** (after "Text size…"): the box is inside the button. Box: automatic check at startup; click elsewhere on the button: check now and open the update window, with a matching text when there is no new version.
- **1.26**
  - **Left-click on the RIG or WEBSDR frequency**: frequency keypad as in PhoneSDRLink. Keys in rounded boxes, then **Mem ▾**, **Store**, **Auto N min**, then **Cancel** and **OK**; the PC keyboard works too.
  - **Mem** list: the last 20 frequencies with the mode, the running digital mode, the time and the date. It opens to the right of the keypad (on the left if there is no room), with a scroll bar if needed. Click: go back to it, digital mode included; right-click or long press: copy to "Memories" or delete.
  - **Store** and automatic storing (**Auto**, 0 to 30 min) when the frequency does not change during that time. List and setting kept after a restart.
- **1.25**
  - **Digital modes** button (after "FreeDV auto"): all the PhoneSDRLink decoders — FT8, FT4, FT2, WSPR, JT9, JS8, CW, RTTY, PSK31 / PSK63, Olivia, Contestia, Hell, SSTV (26 modes) — plus **WEFAX** (weather fax), on the same receiver as FreeDV (rig, otherwise WebSDR, otherwise ExpertSDR, otherwise HDSDR). Click: on / off; right-click: choose the mode (left-click) or choose it and open its settings (right-click), with the same settings as PhoneSDRLink and highlighting. The text or picture is shown in a window placed over the page, at the bottom left, movable with a long press then drag, resizable by its edges and corners like a Windows window (fixed proportions in SSTV and Hell: the picture is enlarged accordingly; position and size remembered for each mode; **Reset the <mode> window** and **Reset the windows** in the menu); SSTV and WEFAX pictures are saved as PNG in Pictures\SDRLink. All the mode settings are remembered after a restart. When off, nothing runs.
  - SDRLink is now **free software under the GNU GPL v3 licence** (LICENSE file in the repository), like PhoneSDRLink: the Olivia / Contestia decoders (Pawel Jalocha's library, taken from fldigi) and the JS8 dictionary (JS8Call) are GPL.
- **1.24**
  - **FreeDV auto** button (after "Find WebSDRs…"): automatic decoding of FreeDV RADE V1 (or V2 with a right-click) on the received audio (rig, otherwise WebSDR, otherwise ExpertSDR, otherwise HDSDR), on USB or LSB according to the chosen mode; as soon as a FreeDV signal is received, the decoded voice replaces the raw audio. When off, nothing runs. The exe grows to 17 MB (FreeDV decoder).
- **1.23**
  - **Also hear the rig on the PC** (right-click Mute TRX, unticked at the start): the audio of the rig sound card (REC's) is played in the PC speakers as long as Mute TRX is off. Without a chosen card, the card selection window opens (no error message).
- **1.22**
  - **Reset the program** (right-click Import/Export): full reset, as a first installation, or partial reset of your choice (memories, scan, colours, WebSDR, configuration, built-in browser data). Previous settings kept in settings.avant-reinitialisation.ini. Useful if the WebSDR pages stay empty. Updates reset nothing.
  - **Click in the page during a scan**: the scan stops on the scanned frequency; if the click moved the waterfall, the frequency is put back at once (the rig does not move). The next click tunes normally.
- **1.21**
  - **Always on top** box in PTT view, below "PTT view": the small window can be put on top without going back to the large one; its size does not change.
  - **Resume the scan**, at the top of the ▶ Scan button's list: the scan restarts from the current frequency (or from the memory on that frequency); out of range, it restarts from the first frequency. The ▶ Scan button now always opens the list, even without profiles.
- **1.20**
  - **Audio without a click** when arriving on a page: UberSDR's "Click to start" and PhantomSDR's "Tap to enable audio" veil are passed automatically.
  - **Pseudo/Call** button (1st row, after Import/Export): name or callsign given automatically to KiwiSDRs and websdr.org receivers that ask for one before the audio, "SDRLink" by default, never empty; window opened with a click.
  - **Full KiwiSDR**: automatic entry into the waiting queue ("Enter queue").
  - **Squelch** opened on WebSDRs that have one, except in FM from 30 MHz up.
  - **websdr.org showing a single band** (Bordeaux): band switched with the rig frequency (waterfall and cursor on the right band), rig mode kept; a click on a band button of the page makes the rig follow.
  - **Switching WebSDR**: the audio heard matches the frequency displayed (UberSDR, PhantomSDR).
  - **PhantomSDR (French Alps)**: the rig follows a click in the spectrum; audio that stayed silent after a frequency change comes back by itself.
  - **Faster sync**: UberSDR reports its changes in 15 to 45 ms instead of 0.3 s; other pages are read every 125 ms.
  - **Clicking in the page right after arriving**: a click, a key or the mouse wheel of the user is followed at once by the rig, without waiting for the 8-second settling time; a jump made by the page alone is still put back on the rig.
- **1.19**
  - **Muting while transmitting**: "Mute WebSDR while transmitting" and "restore after (ms)" now also act on the **rig** (AF gain), **ExpertSDR** and **HDSDR**, not only on the WebSDR. **Right-click** the box to choose the receivers concerned (all by default). A receiver already muted by hand stays muted.
  - **WebSDR bar**: while typing, **suggestions** are shown just below: the WebSDRs of the chosen list whose name or address contains one of the words typed; a click opens the WebSDR. The arrow of the drop-down list always shows all the WebSDRs of the list.
- **1.18**
  - **Updates**: when a newer version is published, a **window opens** at startup ("Check for updates" ticked) with the version in use, the latest published version, the direct link to that version's page and the link to the list of all versions; "Open the update page" button. Before, only a link appeared in the status bar, easy to miss. Ticking the box by hand opens the window in every case (up to date, new version or GitHub unreachable).
- **1.17**
  - **Scan setup, skipped ranges**: both limits of a range are now **scanned**, only the frequencies between them are skipped (range from 96 to 103, step 1 → the scan stops on 96 then resumes at 103; before, it went from 95 to 104).
- **1.16**
  - **Scan setup, skipped ranges**: up to 10 "from … to … kHz" ranges skipped by the frequency scan (e.g. 7040 to 7200 without 7097 to 7103), shown only when they are defined;
  - **scan profiles**: up to 10 named scan settings (Save, Rename, Delete in Scan setup); with profiles, **▶ Scan** offers the current setting or one of the profiles;
  - **Import**: a window asks what to import (Configuration, WebSDR, Frequency memories, Scan tick boxes), and whether the favorites, memories and scan profiles of the file are **added** to the current ones (no duplicates) or **replace** them;
  - the export also contains the skipped ranges and the scan profiles.
- **1.15**
  - **HDSDR**: when HDSDR is running on the PC, **Mute HDSDR** (after the other Mute buttons) and **HDSDR volume** (slider and %) appear on the audio row, and disappear when it is closed. The audio is muted and set through the Windows volume mixer, with no extra COM port; HDSDR can stay connected to HRD. ExpertSDR works as before and can run at the same time;
  - **⇄** also switches with HDSDR; right-click ⇄: up to **two** mutes left aside (check boxes), to switch only between the remaining receivers;
  - Mute HDSDR: colours when muted / sound on via right-click, like the other Mute buttons;
  - REC: the rig sound card is used if Mute HDSDR is also on while HDSDR is playing.
- **1.14**
  - **new rigs in direct CAT**, after comparing with the Hamlib, OmniRig and Ham Radio Deluxe lists:
    - Yaesu: FT-100/100D, FT-600, FT-650, FT-736R, FT-747GX, FT-757GX, FT-757GXII, FT-767GX, FT-840, FT-847, FT-890, FT-900, FT-920, FTdx9000, FTX-1;
    - Icom: IC-78, IC-271, IC-275, IC-375, IC-471, IC-475, IC-575, IC-703, IC-707, IC-725, IC-726, IC-728, IC-729, IC-735, IC-736, IC-737, IC-738, IC-746, IC-751/751A, IC-756, IC-756PRO, IC-756PROII, IC-761, IC-765, IC-775, IC-781, IC-820H, IC-821H, IC-905, IC-910H, IC-970, IC-1275, IC-7300MK2, IC-7400, IC-7850, IC-9100;
    - Kenwood: TS-50S, TS-60S, TS-140S, TS-440S, TS-450S, TS-680S, TS-690S, TS-711, TS-790, TS-811, TS-930S, TS-940S, TS-950S, TS-950SDX, TS-B2000;
    - Xiegu: X108G, X5105;
  - model list **sorted by number** for each brand;
  - Xiegu G90: suggested CI-V address corrected to 88 (factory value according to Hamlib);
  - older Kenwoods: mode read from the `IF;` answer when the rig does not know `MD;`.
- **1.13**
  - **background colour of your choice by right-click** on almost every button (Connect, Open log, Text size, SDRLINK cable, Scan setup, Scan, PTT, RIG, WEBSDR, mode buttons, QSY, Save, Memories, Go, Back, Reload, favorites, Find WebSDRs, the three Mutes), one colour per state for buttons that have two; existing right-click menus are kept;
  - **Import/Export** button: exports all settings (interface, favorites, memories, colours…) to a file, and imports them on another computer (SDRLink restarts, previous settings kept in settings.avant-import.ini).
- **1.12**
  - **REC** button moved to the audio row, right after the last volume shown (no empty space when ExpertSDR or the rig volume are not shown), with the same look and height as the Mute buttons;
  - right-click REC: **button colour** when idle (navy blue by default) and **width** (narrow or wide);
  - **SDR / LINK** icon in the taskbar, the title bar and File Explorer.
- **1.11**
  - **REC** button: records the audio heard in the speakers, then saves it as MP3, WAV or FLAC (name, folder and format of your choice); right-click: rig sound card, recorded when only the rig is being listened to (Mute WebSDR and Mute ExpertSDR on);
  - **PTT view** box: a very small window with only the PTT button, returning to the previous view exactly as it was;
  - manual: if OmniRig does not work, use OmniRig version 1 run as administrator.
- **1.10**
  - unticking "Reduced view" or "Mini view" always returns to normal view;
  - audio row reorganised: ⇄, Mute WebSDR, Mute TRX, Mute ExpertSDR, then WebSDR volume, TRX volume, ExpertSDR volume (each label before its slider; the order no longer gets mixed up when the rig or ExpertSDR appear); only the available audio sources are shown, with no empty space, and ⇄ only if there are at least two sources;
  - new Yaesu rigs: FT-990, FT-1000, FT-1000D, FT-1000MP, FT-1000MP Mark-V and Mark-V Field (direct CAT, Hamlib, and HRD / OmniRig through their own rig selection).
- **1.9**
  - at startup, the rig no longer changes frequency or mode: only the WebSDR tunes to it (if the sync mode calls for it);
  - frequency or memory **scan**: "Scan setup" and "▶ Scan" buttons;
  - "Reduced view" renamed **Mini view**; new **Reduced view** starting from the Sync row, page included; each view gets back its size.
  - fix: with enlarged text (more than 100%) and the window maximised, the window reopened cut off in height.
- **1.8**
  - **frequency memories**: name (nickname), frequency, mode, up to 10 lists; instant tuning with one click; ▾ button with the last 20 used;
  - **Text size** window (70 to 200%);
  - Mute buttons green when the audio is passing, red when muted (white text); ⇄ button truly square;
  - up to **10 favorite lists**, "New list" and "Delete list…" buttons; export and import (Firefox HTML, CSV) with all lists, lists created on import if needed;
  - right-click the status bar: last 20 messages, message types can be hidden;
  - the "no virtual audio cable found" message no longer stays displayed when the SDRLINK cable is off.
- **1.7**
  - favorites: export and import compatible with **Firefox**, by list (SDRLink folder with one sub-folder per list); import puts each favorite back in its own list instead of putting everything into a single one.
  - an unexpected error is recorded in detail in the log ("Erreur inattendue" line) and reported at the bottom of the window, without a dialog box.
- **1.6**
  - ⇄ button: the audio switches from one receiver to the next (WebSDR, TRX, ExpertSDR); right-click to leave one mute aside;
  - "Check for updates" box and link to the new version in the status bar (update window since 1.18).
- **1.5**
  - first start: WebSDR search run once, if the Internet answers;
  - the list to save to is asked for each time a favorite is added, and a favorite already in the list is not added;
  - "Check favorites" removes duplicates;
  - the search no longer offers WebSDRs already in favorites;
  - "Listen to selection" in the favorite manager;
  - ⇄ button that swaps Mute WebSDR and Mute TRX;
  - Mute ExpertSDR button and ExpertSDR volume slider when ExpertSDR is running (Windows mixer or TCI), TCI port via right-click;
  - TRX volume and Mute TRX hidden when the rig volume is not remotely controlled;
  - HRD: rig volume tracked when you change rig in HRD; Hamlib: the volume is no longer greyed out after a single missed reading.
- **1.4.1**: Yaesu FT-857, FT-857D, FT-897 and FT-897D.
- **1.4**
  - **Hamlib (rigctld)** interface, with automatic start of rigctld;
  - 23 European languages;
  - "Add to favorites" and "Remove from favorites" only apply to the list shown.
- **1.3**
  - "POSTE" becomes "RADIO" (banner and Sync menu) — shown as "RIG" in the English interface;
  - empty favorite lists are no longer offered in the WebSDR bar;
  - SDRLINK cable active in all modes, "SDRLINK cable" button and renaming of the input to SDRLINK;
  - CW button; DIGI and CW toggle between upper and lower sideband;
  - automatic notch (DNF).

- **1.2**
  - DIGI mode with the WebSDR audio copied to a virtual sound card (WSJT-X);
  - mouse wheel according to the sync direction; in "WebSDR → Rig", the rig tunes to the WebSDR;
  - rig volume via HRD (AF gain slider);
  - reduced view from "Sync" to "Volume";
  - TX timeouts of 15, 20 and 25 min; "Check all" in favorites;
  - fix for DATA mode on Kenwoods.
- **1.1**
  - favorite lists (4 renamable lists, moving between lists);
  - TX safety timeout via right-click on PTT;
  - WebSDR re-tuned when the sync mode is chosen, and offset monitoring;
  - automatic profile switching on multi-band OpenWebRX receivers.
- **1.0** — first version.
