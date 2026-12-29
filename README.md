# sirhroflstomp-WeaponTweaks

Attachment compatibility tweaks, Saiga-12 and MP-133 barrels, and compact weapons in the pistol slot, for SPT 5.0.x.

- Velociraptor .300: AKM and AK-74 dust covers
- Glock 18C: Glock 17 and 19X attachments, and foregrips on its rail, FD917 suppressor or UM3 mount (a foregrip or a tactical device, not both). The AFG, SE-5 and SI Cobra only fit on the FD917
- AA-12: 12 gauge muzzle devices (some only through their adapter), and a suppressed firing sound
- Mossberg 590A1: Salvo 12 choke adapter, Remington Tactical Choke and ME Cylinder adapter
- M870: every barrel takes the ME Cylinder adapter, Remington Tactical Choke and Salvo 12 choke adapter
- M870 with the Salvo 12 or Hexagon 12K suppressor: 4-shell magazine only on the 325mm and 355mm barrels, up to 7 shells on the 508mm, any on the 660mm
- RSh-12: mounts for magnified scopes on the top rail, the ASh-12 muzzle brake and suppressor, and foregrips except the Hera Arms CQR on the bottom rail (a foregrip or a tactical device, not both)
- Desert Eagle: scopes only on the LaRue LT101 QD riser, which needs the front sight removed. The usual red dots still go straight on the rail
- Saiga-12K (all three): AKM and AK-74 dust covers. The Bastion and Dog Leg need the rear sight removed, and covers with a rail do not fit with the MTU002 L handguard.
- Saiga-12K (all three): a barrel slot with the 430mm barrel, or a 315mm one. Muzzle devices go on the barrel, and the UTG barrel mount only on the 430mm. The 315mm takes no suppressor under the Type-340 or Hedon S handguard. Mechanic sells both.
  The gun is 2 squares long without barrel and stock, the 430mm barrel adds two and the 315mm one. It cannot be used without a barrel. Saigas you already own get a 430mm barrel the first time the server starts with the mod, and their muzzle device moves onto it
- VPO-101: general purpose 7.62x51 muzzle devices and suppressors
- G36 6-vent handguard: takes the bottom handguard rail, but not together with the G36 bipod
- MP-133/153/155: shared barrels and stocks
- MP-133/153/155: two 355mm barrels, plain and ribbed, sold by Jaeger. They take no suppressor with anything but the 4-shell magazine
- MP-153/155: shared forestocks; Ultima parts and the MP-155 6-round magazine on the MP-153
- MP5 and MP5K: shared stocks; tri-rail mount and barrel extensions on the MP5K receiver
- UZI PRO SMG: the 114mm and threaded 114mm barrels. The SMG rail adapter cannot be combined with a suppressor or the Gemtech ONE mount
- Pistol slot: takes the MP5K, UZI PRO Pistol and SMG, MP9, MP9-N, MP7A1, MP7A2, Klin, Kedr, Kedr-B, SR-2M Veresk and TOZ-106, and the MAC-10 from Vini's MAC-10 if installed.
  Also the M870 while it is no more than 3 squares long, not counting muzzle attachments: a 325mm or 355mm barrel, a pistol grip and the 4-shell magazine.
  Also the KS-23M with the 510mm barrel and pistol grip, with or without the wire stock.
  Also the MP-133, MP-153 and MP-155 with a 355mm barrel, the 4-shell magazine and a pistol grip without a stock on it.
- Kobra EKP-1S-03 (dovetail): takes the Kobra sight shade.
- PB: takes PM grips.
- 9A-91 and VSK-94: shared grip and stocks; the VSK-94 stock cannot be combined with the 9A-91 stock or grip
- 9A-91 suppressor: 6P29M and B-3 mount combo in its own slot; 6P29M turned to sit correctly
- On the 9A-91 the VSK-94 stock goes in the grip slot; on the VSK-94 the 9A-91 stock uses the normal stock slot
- 9A-91 and VSK-94: general purpose 9x19 muzzle devices and suppressors, and the Yankee Hill Annihilator
- TTS handguard: a second 2.5 inch rail on the opposite side
- VSK-94: the 9A-91 stock folds using the 9A-91 animation, but not with the VSK-94 barrel. It also needs a pistol grip before the gun can be equipped
- 9A-91 and VSK-94: one foregrip only, on the 6P29M or the TTS handguard. A tactical device with a foregrip is fine
- The Ultima top rail cannot be combined with the MP-153 polymer forestock

## Options

Attachment sets: `SPT_Runtime\user\mods\sirhroflstomp-WeaponTweaks\config.json`. Restart the server after editing.
Each pistol slot weapon has its own line at the bottom of that file, and you can add others by item ID.
Some sets overlap: shared stocks and forestocks include the Ultima stock and forestock.

AA-12 sound and model fixes: `BepInEx\config\com.sirhroflstomp.weapontweaks.cfg`. Restart the game after changing. They are not in the F12 menu.

## Install

1. Close the game and the SPT server.
2. If you have VelociGlock or AA12Sound, delete them. This mod includes both.
3. Extract the release zip into your SPT folder, the one with `EscapeFromTarkov.exe` in it. It adds
   `BepInEx\plugins\sirhroflstomp-WeaponTweaks` and `SPT_Runtime\user\mods\sirhroflstomp-WeaponTweaks`. Both are needed.
4. Start the server, then the game.

It needs no other mods.

## Uninstall

First, in the game, take the compact weapons out of the pistol slot, and take the barrels off your Saigas and the 355mm barrels off your MP shotguns, and sell them. Also do the latter before switching `SaigaBarrels` or `MpShortBarrels` off.
Take off any part that only fits because of the mod.
Then close the game and server and delete the two folders above.

## Build

Needs the .NET 10 SDK and SPT 5.0 run at least once. Close the server and game, then:

    powershell -ExecutionPolicy Bypass -File .\build.ps1

The script expects this folder in `ModSource` inside your SPT folder. If it is somewhere else, add `-SptRoot "X:\path"`.
