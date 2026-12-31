# EmyChess

![Preview picture](preview.png?raw=true)

A chess prefab for VRChat SDK3 worlds, powered by Udon, written in C# using UdonSharp

Can also be found on [Booth](https://emymin.booth.pm/items/3126194)

Featuring:
- Fully synced board
- Standard mode with legal move checking and game over states
- Support for castling, pawn promotion and en passant
- Synced clock with time presets, increment and bars that show the time left
- Name plates, draw offers, resign, rematch, replay and PGN import/export around the board
- Evaluation bar, captured pieces and an optional 2D board
- Free placement mode without move checking, where pieces can be added and removed

## Setup
### Requirements
This board was made with Unity 2022.3.22f1 and VRChat Worlds SDK 3.10.4, which includes UdonSharp. Create the project with the [VRChat Creator Companion](https://vcc.docs.vrchat.com/) or [ALCOM](https://vrc-get.anatawa12.com/alcom/).

### Installation
1. Copy `Packages/com.emymin.emychess` into the `Packages` folder of your project
2. Let the scripts compile
3. Drag `EmyChess+table-v2.5.3` from Packages/EmyChess/Runtime into the scene
4. Position and scale as desired

### Known issue
The table models are not in this repository yet, so only the flat table top shows up. If your own table covers it or sticks through it, move or hide `TableUI/TableTop`.

## Contributing
This prefab is currently in beta, pull requests are appreciated! Refer to the task list for planned features, as well as known issues

## License
All code in this repository is licensed under the GNU Public License v3.0, as stated in the [license file](LICENSE)

All other assets are licensed under Creative Commons Attribution-ShareAlike 4.0 as stated in the [other license file](LICENSE-CC-BY-SA), with the exception of:
- [Wood Texture](Materials/wood.png) licensed under [CC0](https://opengameart.org/node/10010)
- [Move sound](Audio/move.ogg) and [capture sound](Audio/capture.ogg) licensed under CC0 [here](https://freesound.org/people/simone_ds/sounds/366065/) and [here](https://freesound.org/people/deleted_user_2104797/sounds/144947/)
- [2D pieces](Packages/com.emymin.emychess/Runtime/Art/Chessnut2D/NOTICE.md) by Alexis Luengas, licensed under Apache License 2.0
- [Anta font](Packages/com.emymin.emychess/Runtime/Art/Anta-Regular-OFL.txt) by The Anta Project Authors, licensed under the SIL Open Font License 1.1
- The other sounds, the 3D piece models and the dark and light wood photos, whose sources and licenses are not recorded here
