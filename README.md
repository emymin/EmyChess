# EmyChess

![Preview picture](preview.png?raw=true)

A chess prefab for VRChat SDK3 worlds, powered by Udon, written in C# using UdonSharp

Can also be found on [Booth](https://emymin.booth.pm/items/3126194)

Featuring:
- Fully synced board
- Standard mode with legal move checking and game over states
- Chess 960 mode, which draws a new starting position each time it is chosen
- Support for castling, pawn promotion and en passant
- Synced clock with time and increment buttons, a separate time for each player if wanted, and bars that show the time left
- Name plates, draw offers, resign, rematch, replay and PGN import/export around the board
- Evaluation bar, captured pieces and an optional 2D board
- Free placement mode without move checking, where pieces can be added and removed

## How to play
- Sit down with `Play White` or `Play Black`, then pick a mode on the strip across the board. It disappears when the game starts
- `-` and `+` set the time for both players, `<` and `>` set the increment. Press `Split` once to change only White's time, again for only Black's, and a third time to give both the same time
- `Menu`, then `Replay / PGN` loads a PGN. This works only while no game is being played; export always works
- Hold `Resign`, `Offer draw` or `Reset` for two seconds until the button is full. `Reset` is the red arrow at the end of the table, behind the clock. It empties the whole table: both seats, the game, the mode and the clock. It is also how you leave. After a game, `Rematch` plays again with the same players and time
- In Chess 960, castle by moving the king onto your own rook. Choose the mode again for another starting position

## Setup
### Requirements
This board was made with Unity 2022.3.22f1 and VRChat Worlds SDK 3.10.4, which includes UdonSharp. Create the project with the [VRChat Creator Companion](https://vcc.docs.vrchat.com/) or [ALCOM](https://vrc-get.anatawa12.com/alcom/).

### Installation
1. Copy `Packages/com.emymin.emychess` into the `Packages` folder of your project
2. Let the scripts compile
3. Drag `EmyChess+table-v2.5.3` from Packages/EmyChess/Runtime into the scene
4. Position and scale as desired

### Known issue
The legs of the table are not in this repository, so the table top floats until you put your own table under it. If your table sticks through it, move or hide `TableUI/TableTop`.

## Contributing
This prefab is currently in beta, pull requests are appreciated! Refer to the task list for planned features, as well as known issues

## License
All code in this repository is licensed under the GNU Public License v3.0, as stated in the [license file](LICENSE)

All other assets are licensed under Creative Commons Attribution-ShareAlike 4.0 as stated in the [other license file](LICENSE-CC-BY-SA), with the exception of:
- [Move sound](Audio/move.ogg) and [capture sound](Audio/capture.ogg) licensed under CC0 [here](https://freesound.org/people/simone_ds/sounds/366065/) and [here](https://freesound.org/people/deleted_user_2104797/sounds/144947/)
- [2D pieces](Packages/com.emymin.emychess/Runtime/Art/Chessnut2D/NOTICE.md) by Alexis Luengas, licensed under Apache License 2.0
- [Anta font](Packages/com.emymin.emychess/Runtime/Art/Anta-Regular-OFL.txt) by The Anta Project Authors, licensed under the SIL Open Font License 1.1
- The other sounds, whose sources and licenses are not recorded here
