ErgoGlide++ - setup
===================

Unity
-----
1. Install Unity 6000.3.4f1 from Unity Hub (Windows Build Support is enough).
2. Unzip this folder, then Unity Hub > Add > Add project from disk > select the folder.
3. The first open takes a while, Unity downloads the packages and builds the Library folder.
4. Open the scene Assets/ErgoGlide/Scenes/Room and press Play.

Ring
----
- USB: plug in the ring and look up its port in Device Manager > Ports (COM & LPT).
- Bluetooth: pair the RN42 in Windows, use the outgoing COM port it creates.
- Select the Manager object in the scene and set Ring > Port (e.g. COM4).
  The panel in the top left shows "Ring connected" when data arrives.

Controls
--------
Space            new cube and target
Left click       grab / release        (ring: button)
Tab              Table / Lift mode     (ring: tap)
W A S D          move                  (ring: tilt the hand)
Arrows, right drag   rotate            (ring: ball)
1 2 3            lock X / Y / Z rotation
G, R             guide on/off, guide rotation

The Keyboard And Mouse setting on the Manager turns the keyboard and mouse controls off.

Firmware
--------
Only needed for a new or reset board.
Open Firmware/ErgoGlideRing/ErgoGlideRing.ino in the Arduino IDE, select board "Arduino Micro"
and the ring's port, then Upload. No extra libraries are needed.

Notes
-----
- The lighting is baked. Tools > ErgoGlide > Build Room rebuilds the scene from code and
  overwrites it, only use it when the room itself has to change (then bake again).
- Windows only, the serial port code uses the Win32 API.