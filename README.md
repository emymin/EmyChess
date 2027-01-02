# EmyChess

![Preview picture](preview.png?raw=true)

A chess prefab for VRChat SDK3 worlds, powered by Udon, written in C# using UdonSharp

Can also be found on [Booth](https://emymin.booth.pm/items/3126194)

Featuring:
- Fully synced board
- Standard mode with legal move checking and game over states
- Chess 960 mode, which draws a new starting position for each game
- Puzzle mode: you have 30 seconds for a puzzle, and each solved one gives you the full time again. Easy, medium and hard have over 300 each, and every player has a saved high score for each
- Support for castling, pawn promotion and en passant
- Synced clock with time and increment buttons, a separate time for each player if wanted, and bars that show the time left
- Name plates, draw offers, resign, rematch and PGN import/export around the board
- Replay of a finished or running game, in which both players can try out other moves
- Evaluation bar and captured pieces
- 2D view of the board without a frame, which can be moved, resized and worn on the wrist
- Match history board for the wall, shared by any number of chess tables, with a PGN for each match
- Puzzle score board for the wall, with the saved high scores of everybody in the instance
- Free placement mode without move checking, where pieces can be added and removed. It starts from the normal position, and spare pieces of every type stand in the graveyards

## How to play
- In VR, grab a piece and drop it on a square. On desktop, click the piece, then click one of the marked squares. Yellow squares show the last move and the piece you picked up, dots show where it can go, and dark corners show what it can take
- In VR, hold an empty hand close to a button, up to 10 cm in front of it, and pull the trigger. You do not have to touch or aim at it: the button that will react gets an outline. Sliders follow your hand while you hold the trigger. The laser pointer works on the text fields, the `Stool` sliders and the match history board. On desktop, click with the mouse
- Sit down with `Play White` or `Play Black`, then pick a mode on the strip across the board. This only selects it: the board, the clock and the pieces are set up when one of you presses `Start`, and the strip disappears
- `-` and `+` set the time for both players, `<` and `>` set the increment. Press `Split` once to change only White's time, again for only Black's, and a third time to give both the same time
- When a pawn reaches the last rank, the four pieces it can become appear above it. Click one of them, or in VR hold your hand next to it and pull the trigger
- After a game, the replay bar appears above the middle of the board. Both players can go through the game with it, and move the pieces of either colour from any position to try out other moves. Turns and legal moves still count. `Undo` takes these moves back one by one until the game itself is on the board again, and every other button of the bar, except the PGN page, leads back to it at once. Nothing of this changes the game, its PGN or the match history
- `Menu`, then `Replay / PGN`, opens the replay and the PGN page above it, which loads a PGN. Loading works only while no game is being played; export always works. Games from Lichess, Chess.com, ChessBase, FICS and other programs can be pasted as they are, with comments and variations, which are skipped. Of several games only the first is loaded. Games that start from a custom position, other variants and null moves are refused
- Hold `Resign`, `Offer draw` or `Reset` for two seconds until the button is full. `Reset` is the red arrow at the end of the table, behind the clock. It empties the whole table: both seats, the game, the mode and the clock. It is also how you leave. After a game, `Rematch` plays again with the same players and time
- `2D View` opens a flat board next to the table, for you only. Grab it to move it, `-` and `+` change its size, `Flip` turns the board round. In VR, put your hand on it to grab it, not further than 5 cm away. Hold it against your other wrist and let go to wear it; grab it again to take it off. Closing it resets its place, size and side
- Too short to see the board? The `Stool` slider at the corner on your left raises a stool in front of your seat, up to 50 cm. It is invisible and only for you: other players have their own, and cannot stand on yours or bump into it. `Reset` lowers the stools of all players
- Free Placement starts from the normal position. One spare piece of each type stands in the graveyard of its colour. Grab one in VR, or click it and then a square on desktop. To remove a piece in VR, drop it in a graveyard or anywhere off the board. `Reset board` puts all pieces back to the normal position. The set has 20 pawns, 16 queens and 8 of every other type, shared by both colours; a spare piece disappears while none of its type is left. The clock is hidden in this mode, and captured pieces are not listed
- For puzzles, sit down, pick `Puzzles`, choose `Easy`, `Medium` or `Hard` in the middle of the table and press `Start`. You have 30 seconds for each puzzle, and one seated player is enough. The opponent makes a move, then you find the best answer, one to three moves long. The puzzles come in random order, and none comes back until you have seen all of its difficulty. A solved puzzle gives one point and the full 30 seconds again. A wrong move brings the next puzzle while the clock runs on. The run ends when the time is up. The board turns so that your pieces are always on your side, with its letters and numbers, and the 2D view turns with it. Everybody at the table can watch, and `Try again` starts a new run for the player who presses it, and you can choose another difficulty in the middle first. Each difficulty has its own high score, which is saved for your next visit to the same world. Runs are not listed on the match history board, and a run ends if the player leaves
- If a player disconnects or leaves the instance during a game, the game and the clock stop and both seats are kept. They can come back to the same instance and press `Play White` or `Play Black` to continue where they left off. A move they had not finished, such as a promotion without a chosen piece, has to be played again. Their opponent can hold `Reset` at any time, and after three minutes everybody can. A game that is reset has no result and is not listed on the match history board
- If a player is still in the instance but away, or their headset sleeps, their clock keeps running and they lose on time
- If the player to move does not click or grab anything for three minutes, a sign above the board says who is AFK, and from then on anyone can hold `Reset` to free the table. One click or grab at the table by that player takes the sign away. Before and after a game it counts for both players. Change `After Seconds` on `AfkWarning` for another time, also for players who disconnect
- In Chess 960, castle by moving the king onto your own rook. The starting position is drawn when you press `Start`, and again for each `Rematch`

## Setup
### Requirements
This board was made with Unity 2022.3.22f1 and VRChat Worlds SDK 3.10.4, which includes UdonSharp. Create the project with the [VRChat Creator Companion](https://vcc.docs.vrchat.com/) or [ALCOM](https://vrc-get.anatawa12.com/alcom/).

### Installation
1. Copy `Packages/com.emymin.emychess` into the `Packages` folder of your project
2. Let the scripts compile
3. Drag `EmyChess+table-v2.5.3` from Packages/EmyChess/Runtime into the scene
4. Position and scale as desired, but give `Scale` the same number on all three axes. Otherwise the pieces look distorted when a hand turns them. With the prefab at the height used in `ExampleScene` (Y = 0.911), the table top is 43 cm above the floor. To make the table higher or lower, change that Y value
5. Keep the floor in front of both seats free, 1.2 m from the middle of the table. The stools rise there. They find the floor by themselves if it is on the Default or Environment layer. For another layer, change `Floor Layers` on `WhiteStool` and `BlackStool`. `Max Value` of a `StoolSlider` is the highest a stool goes, in centimetres

### Match history board
1. Drag `MatchHistory` from the same folder into the scene and put it on a wall
2. In its `Tables` list, add one entry per chess table and drag the `ChessManager` of that table into it

It lists the last 15 finished games of all those tables for everybody, with the newest on top. `Export` next to a match shows its PGN, and `Export all` shows all of them as one text. Worlds cannot write to the clipboard, so click the text, then press Ctrl+A and Ctrl+C to copy it. The board works with the laser pointer. Imported games and Free Placement are not listed, and the list starts empty in every new instance. `ExampleScene` shows one table with both wall boards.

Each game carries the names, result, date, time control, and for Chess 960 the starting position. For a website that reads one game at a time, use `Export` next to that match. The `Replay / PGN` page of a table exports only its own game and adds the clock times.

### Puzzle score board
Drag `PuzzleScores` from the same folder into the scene and put it on a wall. There is nothing to connect: it reads the high scores that VRChat saves for each player, which are the same at every table of the world.

It lists the 15 best players who are in the instance right now, each with their high scores for `Easy`, `Medium` and `Hard`. The order is by the total of the three. A new high score appears after a moment, while the run is still going. Players without a score are not listed, and whoever leaves disappears until they come back. A list of everybody who ever visited would need a server outside of VRChat.

### Standalone Quest
The prefab follows VRChat's rules for Quest worlds, but has not been tested on a headset yet. When you build a world with it:
- One table has about 45,000 triangles. VRChat [recommends](https://creators.vrchat.com/platforms/android/quest-content-optimization/) about 250,000 for a whole Quest world, so plan the number of tables with that in mind
- Bake the lights of your world. `ExampleScene` has one realtime light with soft shadows, which is only meant for a quick look

### Benchmark
Press Play in the Unity editor with a chess table in the scene that nobody uses, then choose `EmyChess > Benchmark` in the menu. It plays through an import, a capture, undo, replay and export, and writes how long each takes to the Console, next to the average of the last run. The table is empty again afterwards. Compare times from the same computer only.

### For developers
The table syncs one position, as a FEN in `ChessManager.syncedFen`. Every player's game sets up its own pieces from it, so pieces, squares and the promotion tray are never synced themselves. `Notation` reads and writes FEN and PGN, `DefaultRules` knows the legal moves, and `Board` shows the pieces and handles clicks. To change the number of spare pieces, open the prefab, select `Board` and press `Generate pieces`.

The puzzles are a text in the `PuzzleRush` object of the prefab, one per line, as explained in `PuzzleRush.cs`. `PuzzleRecords` loads and saves the high scores. Nothing is downloaded while playing. They are sorted from easy to hard by their Lichess rating, and each difficulty is a third of the list: easy goes up to 1100, medium to 1600 and hard to 2100. Select the object to change the `Duration`, the seconds for one puzzle.

A button is a flat canvas image with solid sides from `Buttons.fbx`, which has one mesh per button size. After resizing a button, scale its `Sides` child to fit, which is also what gets the outline in VR. `TouchButtons` lists every button that a hand can use and has the distances, such as `Reach`.

### Known issue
The legs of the table are not in this repository, so the table top floats until you put your own table under it. If your table sticks through it, move or hide `TableUI/TableTop`.

## Contributing
This prefab is currently in beta, pull requests are appreciated! Refer to the task list for planned features, as well as known issues

## License
All code in this repository is licensed under the GNU Public License v3.0, as stated in the [license file](LICENSE)

All other assets are licensed under Creative Commons Attribution-ShareAlike 4.0 as stated in the [other license file](LICENSE-CC-BY-SA), with the exception of:
- [Move sound](Packages/com.emymin.emychess/Runtime/Audio/Move.ogg) and [capture sound](Packages/com.emymin.emychess/Runtime/Audio/Capture.ogg) licensed under CC0 [here](https://freesound.org/people/simone_ds/sounds/366065/) and [here](https://freesound.org/people/deleted_user_2104797/sounds/144947/)
- The puzzles from the [Lichess puzzle database](https://database.lichess.org/#puzzles), released under CC0
- [2D pieces](Packages/com.emymin.emychess/Runtime/Art/Chessnut2D/NOTICE.md) by Alexis Luengas, licensed under Apache License 2.0
- [Anta font](Packages/com.emymin.emychess/Runtime/Art/Anta-Regular-OFL.txt) by The Anta Project Authors, licensed under the SIL Open Font License 1.1
- The other sounds, whose sources and licenses are not recorded here
