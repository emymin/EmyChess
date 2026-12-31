# EmyChess

![Preview picture](preview.png?raw=true)

A chess prefab for VRChat SDK3 worlds, powered by Udon, written in C# using UdonSharp

Can also be found on [Booth](https://emymin.booth.pm/items/3126194)

Featuring:
- Fully synced board
- Standard mode with legal move checking and game over states
- Support for castling, pawn promotion and en passant
- Synced timer with an automatic side switching option
- Anarchy mode to remove move checking, and allow piece spawning/deleting

## Setup
### Requirements
This board was made with Unity 2022.3.22f1 and VRChat Worlds SDK 3.10.4, which includes UdonSharp. Create the project with the [VRChat Creator Companion](https://vcc.docs.vrchat.com/) or [ALCOM](https://vrc-get.anatawa12.com/alcom/).

### Installation
1. Copy `Packages/com.emymin.emychess` into the `Packages` folder of your project
2. Let the scripts compile
3. Drag `EmyChess+table-v2.5.3 (dengan updated PGN n lichess API)` from Packages/EmyChess/Runtime into the scene
4. Position and scale as desired

### Known issue
The table and board border models are not in this repository yet, so they do not show up.

## Contributing
This prefab is currently in beta, pull requests are appreciated! Refer to the task list for planned features, as well as known issues

## License
All code in this repository is licensed under the GNU Public License v3.0, as stated in the [license file](LICENSE)

All other assets are licensed under Creative Commons Attribution-ShareAlike 4.0 as stated in the [other license file](LICENSE-CC-BY-SA), with the exception of:
- [Wood Texture](Materials/wood.png) licensed under [CC0](https://opengameart.org/node/10010)
- [Move sound](Audio/move.ogg) and [capture sound](Audio/capture.ogg) licensed under CC0 [here](https://freesound.org/people/simone_ds/sounds/366065/) and [here](https://freesound.org/people/deleted_user_2104797/sounds/144947/)
- [2D pieces](Packages/com.emymin.emychess/Runtime/Art/Chessnut2D/NOTICE.md) by Alexis Luengas, licensed under Apache License 2.0
- The other sounds, the 3D piece models and the dark and light wood photos, whose sources and licenses are not recorded here
