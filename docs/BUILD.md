# Building the rack

What to buy, what to print and in which order, and what to build after each batch of prints.

![The finished rack from the front](front.png)

**Three things to know first**

- **The top goes on last.** The switch and both shelves are wider than the front opening, so they can only be lowered in from above. Leave the top connectors, handles, side plates and fan until Stage 7.
- **Buy 7 mm inserts, and print the KWS legs to match.** Our parts take M5 heat-set inserts 7 mm outside diameter x 8 mm long. KWS's original legs are made for 7.5 mm ones; print its "6U Magnetic Frame - M5 Insert Version (7mm OD)" profile instead. If your leg file has 6.8 mm holes it is probably the original: test one insert before printing four legs.
- **U1 is at the top and U6 at the bottom.** Left and right are as you face the front.

## 1. Buy

### Screws, nuts and inserts

| Item | Needed | Where |
| --- | --- | --- |
| M5 heat-set insert, brass, 7 mm OD x 8 mm | 80 (buy 100) | 72 in the KWS legs, 8 in the laptop dock |
| M6 x 8 socket head | 16 | KWS frame, front and back connectors |
| M6 x 10 socket head | 24 | KWS frame, side connectors |
| M6 nyloc nut | 40 | KWS frame |
| M5 x 10 socket head | 14 (buy 50) | Panels. KWS allows about 48 for a 6U rack filled front and back |
| M5 x 16 socket head | 10 | 4 in the laptop dock, 6 where a lead clip sits under a panel screw |
| M5 x 30 socket head | 4 | Foot clamps |
| M5 x 40 socket head | 8 | Rear of the switch and firewall shelves |
| M2.5 x 6 | 16 | Four Raspberry Pis (confirm on the Pi cluster's page) |
| Magnets, 10 x 5 mm, round | 63, optional | KWS legs: they only hold tools and screws |

Use socket head (Allen) screws. An external hex head doesn't fit the recesses in the laptop dock.

### Radio leads

| Item | Needed | Where |
| --- | --- | --- |
| SMA bulkhead jumper, about 250 mm: threaded jack with nut and washer, to an SMA plug | 8 | PlutoSky TX and RX to the front panel |
| The same, about 200 mm | 1 | RTL-SDR to `RX` |
| SMA bulkhead adapter, female both ends, with nut and washer | 5 | The `EXT` holes |
| SMA lead, male both ends, 100 to 150 mm | 5 | `EXT` to TX or RX, at the front: four for the PlutoSkys, one for the RTL-SDR |
| USB-A extension lead | 1 | RTL-SDR |
| SMA attenuators and outside antenna coax | as you need | TX to RX tests, outside antennas |

Check your SMA threads are 1/4-36 (6.35 mm): the holes are 6.6 mm.

### Network, power and the rest

| Item | Needed | Where |
| --- | --- | --- |
| Network lead, 0.5 m | 1 | Firewall port 1 (LAN) to switch port 1 |
| Network leads, short | 6 | Two PlutoSkys and four Pis to switch ports 2 to 7 |
| Network lead for the WAN | 1 | Wall to firewall port 2. Long enough to come round the right of the rack and up the front |
| USB-C supplies and leads | 2 | PlutoSkys |
| Power for the Pis | 1 set | The Pi cluster has a Mean Well shelf: its MakerWorld page says which model |
| 120 mm fan, slow, with screws and a way to power it | 1 | Top |
| 40 x 10 mm fan | 2 | PlutoSky case lids, if yours don't have them |
| Hook-and-loop strap, 20 mm wide, under 2.5 mm thick | 5 lengths | 3 for the SDRs, 2 for the firewall's power supply |
| PETG | about 5 kg | Our parts are 1.9 litres and the KWS frame 1.6 litres: 4.5 kg if printed solid, less with infill. The Pi cluster and fan plate are extra |

### Tools

Soldering iron with an M5 insert tip, 4 mm and 5 mm hex keys (short ones help inside the rack), a thin-walled 8 mm socket for the SMA nuts, and a small screwdriver for the Pis.

## 2. Measure before you print

These sizes are estimates or scaled from drawings. Changing one means re-running RackBuilder before printing that part.

| Measure | The model assumes | Affects | Option |
| --- | --- | --- | --- |
| Firewall power supply | 120 x 55 x 35 mm | `XGS_PSU_TRAY`: up to 61 mm deep, 170 mm long | `--PsuW`, `--PsuD`, `--PsuH` |
| Firewall antenna sockets | 67 mm each side of centre, 35 mm up | `XGS_SHELF_2U` | `--XgsAntennaX`, `--XgsAntennaY` |
| RTL-SDR body | 25.5 x 13 x 70 mm | `SDR_SLED_1U` | `--RtlW`, `--RtlH`, `--RtlL` |
| Laptops, closed | 230 x 18 mm and 232 x 23 mm | `DOCK_SIDE`, `DOCK_FLOOR`, `DOCK_BEAM` | `--XpsH`, `--XpsT`, `--SbH`, `--SbT` |

## 3. Print order

Our parts come ready to print in `out/RackParts.3mf`, a Bambu Studio project: see [Printing on a Bambu P1S](#printing-on-a-bambu-p1s) below. The STLs are in `out/` too. The KWS parts come from their MakerWorld pages. Each stage's prints are all you need for the matching build stage, so you can build while the next batch prints.

Print everything in PETG. Only the two shelves need supports, and the project sets them up. Keep KWS's own settings for its parts, including supports.

| Stage | Print | Quantity | How |
| --- | --- | --- | --- |
| **1** | `LEAD_CLIP` | 6 | On its side. A good first test of your PETG settings |
| | `FOOT_CLAMP` | 4 | Strap down |
| | `DOCK_BEAM` | 2 | Top face down, diagonal on the bed |
| | `DOCK_SIDE` | 2 | Outer face down, diagonal |
| | `DOCK_FLOOR` | 4 | Top face down |
| **2** | KWS `6U-Leg` | 4 | 7 mm insert version |
| | KWS `base-leg` | 2 | |
| | KWS `connector-bottom-side` | 2 | |
| **3** | `SWITCH_SHELF_1U` | 1 | Standing on its front face, diagonal, with a brim and supports under the rear tabs and stop |
| | `REAR_SPACER` | 2 | On end, holes vertical |
| **4** | `XGS_SHELF_2U` | 1 | Standing on its front face, diagonal, with a brim and supports under the rear tabs and stop |
| | `XGS_PSU_TRAY` | 1 | Floor down |
| **5** | `SDR_SLED_1U` | 1 | Face down, tray standing up. The faceplate reaches below the tray floor, so floor down would need supports under the whole floor |
| | PlutoSky case | 2 sets | Only if you don't have them |
| **6** | Pi cluster `front-panel-expandable`, `back-panel`, `shelf-meanwell-pdu` | 1 each | |
| | Pi cluster `mount-rpi-5`, `handle`, `mount-grill-placeholder` | 4 each | |
| **7** | `SIDE_HONEY_3U` | 4 | Flat |
| | KWS `connector-top-front` | 2 | |
| | KWS `connector-top-handle` | 2 | |
| | 120 mm top fan plate | 1 | |

**Don't print** these KWS parts: the heavy-duty base and bottom shelf stoppers (`SWITCH_SHELF_1U` replaces them), `connector-top-flat` (the handles take its place), and any 3U extension parts.

Only Stages 3, 4 and 7 have a fixed order, because the top closes the rack. The SDR shelf and Pi cluster go in from the front, so Stages 5 and 6 can wait until after Stage 7.

### Printing on a Bambu P1S

**Get the project.** A full SOLIDWORKS run writes `out/RackParts.3mf` beside the STLs. Without SOLIDWORKS, export each part's STL from `out/scad` with OpenSCAD and run the preview with `--bambu` to write it from those. Open it in Bambu Studio (2.0 or newer): it has one plate per batch, named by stage, with every part turned to its print face and placed, brims and supports set on the parts that need them, and the prime tower kept clear. It uses Bambu's own system presets, so only the settings below differ from them. KWS and Pi cluster parts are not in it: print those from their MakerWorld pages with their own settings, with the filament switched to PETG.

**Load the AMS.** Slot 1 PETG HF (or Bambu PETG Basic: pick it in the filament list). Slot 2 PLA: it is only the support interface, the layers that touch the part, on the two shelf plates. PLA doesn't bond to PETG, so the supports peel off clean with no gap, which gives a good surface under the tabs. Bambu's Support for PLA/PETG works in slot 2 too. Each shelf takes about 30 g of PLA and about 100 filament changes, which adds 3 to 4 hours.

**Settings in the project, and why:**

| Setting | Value | Why |
| --- | --- | --- |
| Process | 0.20mm Strength (from Bambu's X1C profile, which the P1S uses) | Thicker walls and infill than Standard |
| Walls | 6 | Most of the strength is in the walls: screws and inserts sit in them |
| Top and bottom layers | 5 | Solid faces, no infill showing through |
| Infill | 30 % gyroid | Strong in every direction, quiet to print, no crossing |
| Nozzle | 255 °C, 240 °C first layer | Hotter PETG bonds its layers better; cooler first layer sticks without stringing |
| Part fan | 10 to 30 % | Little cooling gives stronger layer bonds; PETG doesn't need more |
| Max flow | 16 mm³/s | Slower than the HF preset's limit, for layer bonding in thick walls |
| Supports | Tree (auto), PETG body, PLA interface, 0 mm top and bottom gap, 3 interface layers | Only the shelves have them; PETG trunks stand firm, PLA lets go of the part |
| Brim | 4 mm, outer only, on the shelves | They stand 230 mm tall on a narrow face. Wider doesn't fit diagonally on the bed |
| Plate | Textured PEI, 70 °C | PETG sticks well and lets go when it cools. Never print PETG on smooth PEI without glue |

**Before you print.** Dry PETG at 65 °C for 8 hours (or the AMS heater, longer), since damp PETG strings and is weaker. Keep the door closed and the top on for the tall shelves, so draughts don't lift the corners. Slice each plate and look at its preview before you print it. Plate names match the stages above, so print in that order. About 2.2 kg of PETG and 86 hours in all for our default parts.

**After a geometry change,** run RackBuilder again: the checks reject a part that won't fit the bed on its print face, and the run says which parts have overhangs without supports. A part's print face, brim, supports and stage are in `src/Parts.cs` (`PrintFace`, `PrintBrim`, `PrintSupport`, `PrintStage`), and the settings in the table are options (`--PrintWalls`, `--PrintInfill`, `--PetgTemp`, `--BrimW` and the rest in `src/Cfg.cs`).

## 4. Build

**Fitting inserts:** set the iron to about 240 °C and practise on a scrap block first. Push each insert in slowly and straight, stop when it is level with the surface, and let it cool before you put a screw in. Tighten M5 screws by hand with a short key until snug: the plastic gives before the screw does.

### Stage 1: the laptop dock

![The laptop dock](build-dock.png)

1. Fit 4 inserts in the tops of the two `DOCK_SIDE`s, level with the top face.
2. Turn the `DOCK_BEAM`s upside down. Fit 4 inserts from **underneath**, in the wider holes nearer the middle, until each one stops against the shoulder inside.
3. Stand the walls up with their ledges facing each other. Lay a beam across the front and one across the back, recessed holes upward and at the ends. The smaller holes go toward the middle of the dock.
4. Join them with 4 **M5 x 16**. The heads must sit below the surface, because the rack's feet stand on them.
5. Slide two `DOCK_FLOOR`s into each slot, flat face up (the thicker middle hangs below the lips), and drop their lips onto the ledges between the end stops.
6. Check each laptop slides in and out. Then leave them out until the end.

### Stage 2: the bottom of the KWS frame

1. Fit the M5 inserts in the legs. Push them in from the **inside** of the rack, the side with the wider chamfer, as KWS says.

   **Do these 8 differently.** In each of the two **rear** legs, fit holes **1, 3, 13 and 15**, counted from the bottom, from the **back** (outside) face. Their screws come from inside the rack and would pull an insert out if it went in from that side. Mark them before you start.
2. Press the M6 nuts into their pockets on the inner side of the frame parts, with the nylon facing away from the screw. Do the nuts for the top of the legs now too.
3. Join the 4 legs to the 2 `base-leg`s with 8 **M6 x 8**, then to the 2 `connector-bottom-side`s with 12 **M6 x 10**. Leave them loose, square the frame on a flat table, then tighten.
4. Stand the frame on the dock, feet flat on the beams.
5. Hook a `FOOT_CLAMP` over each foot from the inside and fix it with an **M5 x 30**. Do this now: once the switch shelf is in, you can't reach them.

### Stage 3: the switch (U6)

![The frame, dock and switch, before the top goes on](build-bottom.png)

1. Lower `SWITCH_SHELF_1U` in from above, front panel outside the front legs, all the way down to U6.
2. Start 4 **M5 x 10** in the front panel. Don't use longer screws here: they would reach the switch.
3. Put a `REAR_SPACER` behind each rear tab. Push 2 **M5 x 40** through each tab and spacer into the rear leg. Work through the open sides.
4. Tighten the front, then the rear.
5. Lower the switch in from above, ports forward, until it sits flat in front of its stop.
6. Plug in its power lead and run it out of the back. It's hard to reach later.

### Stage 4: the firewall (U1 and U2)

1. Lower `XGS_SHELF_2U` in from above, front panel outside the legs. Start 8 **M5 x 10** in the front.
2. Lower `XGS_PSU_TRAY` in behind it, so its end blocks sit between the shelf's rear tabs and the rear legs, with the floors level.
3. Push 4 **M5 x 40** through the shelf's tabs and the tray's blocks into the rear legs. Tighten the front, then the rear.
4. Leave the power supply loose behind the rack for now. Pass its 12 V plug forward over the tray and **out through the window**. The gap above the firewall only takes the cable, so the plug has to go through first.
5. Take the firewall's antennas off. Lower the firewall in, ports forward, with its back edge resting on the stop. Slide it forward until the antenna sockets come through the window, then let the back drop down in front of the stop.
6. Lead the 12 V cable over the firewall and out through the **left** antenna opening. Plug it in.
7. Set the power supply down on the tray and hold it with 2 straps through the slots. Run its mains lead out of the back.
8. Screw the antennas on and fold them up.

### Stage 5: the SDR shelf (U3)

Do all of this on the bench.

1. Beside each PlutoSky window, fit the SMA connectors from behind, with the nuts at the front. `TX1`, `RX1`, `TX2` and `RX2` take 250 mm jumpers. `EXT1` and `EXT2` take adapters.
2. At the RTL-SDR, `RX` takes the 200 mm jumper and `EXT` takes an adapter.
3. Put each PlutoSky in its pocket with Ethernet and USB-C at the front. Connect its 4 jumpers to the matching SMAs at the back. **Check the labels:** a TX and RX swap is easy to make and can damage the radio.
4. Put the RTL-SDR in its pocket with the USB plug at the front, and connect its jumper at the back.
5. Strap all three down.
6. If you have outside antennas, connect their coax to the backs of the `EXT` adapters now and let the tails hang out of the back.
7. Slide the shelf into U3 from the front. In its **top** two holes, put a `LEAD_CLIP` under each **M5 x 16**. The bottom two take **M5 x 10**. The right-hand clip goes on upside down, so its channel is outside the panel.

### Stage 6: the Pi cluster (U4 and U5)

1. Follow the Pi cluster's MakerWorld page for the front panel, back panel and power supply shelf. The back panel goes on the rear of the rack.
2. Screw each Pi to a `mount-rpi-5` with 4 **M2.5 x 6** and add a handle.
3. Fix the front panel with 4 **M5 x 16**, a `LEAD_CLIP` under each one: top left, top right, bottom left and bottom right. The right-hand ones go upside down.
4. Snap the 4 grill blanks into bays 1 to 4 and the Pis into bays 5 to 8, counting from the left.

### Stage 7: the sides and the top

Before you close it, check that every power lead comes out of the back and that nothing is loose inside.

1. Slide two `SIDE_HONEY_3U` plates down the slots on each side, one on top of the other.
2. KWS suggests gluing the nuts into the handles with epoxy, because you can't reach them once the sides are on.
3. Fit the 2 `connector-top-front`s with 8 **M6 x 8** and the 2 handles with 12 **M6 x 10**. Tighten them once everything lines up.
4. Screw the 120 mm fan to its plate, blowing **up** and out. Drop the plate into the top and connect the fan.

### Stage 8: front leads

1. **LAN:** firewall port 1, left to the leg, down through the 3 left clips, to switch port 1.
2. **WAN:** round the right side of the rack, up through the 3 right clips, to firewall port 2.
3. **PlutoSkys and Pis:** short network leads to switch ports 2 to 7. USB-C power to the PlutoSkys.
4. **RTL-SDR:** USB extension to the computer that uses it.
5. **Outside antennas:** a short SMA lead from `EXT1` or `EXT2` to the TX or RX you want. For a TX to RX test, fit an **attenuator** between them: a direct connection can damage the receiver.
6. Put the laptops in.

## 5. First power-up

1. Turn on the firewall alone, then the switch. Check the lights on both ends of the LAN lead.
2. Turn on the Pis, then the SDRs.
3. Check the fan pulls air up through the rack. After an hour, feel for hot spots near the firewall's power supply.

**Moving the rack:** take the laptops out first, because nothing stops them sliding. Lift by both handles.

**Taking things out later:** the SDR shelf and the Pis come out of the front. The firewall, its shelf and the switch need the top off.

## Where this comes from

The screw sizes and drop-in paths for our parts were checked against the SOLIDWORKS model with the real KWS frame. Nothing has been printed yet, so treat each stage as a test fit. KWS's quantities are from the hardware table on its [MakerWorld page](https://makerworld.com/en/models/2139130-kws-rack-v-2-heavy-duty-10-inch-homelab-rack), which also has its own assembly notes. The [Pi cluster's page](https://makerworld.com/en/models/2314737-rack-snap-in-system-8-bay-raspberry-pi-cluster) is the authority on its hardware.
