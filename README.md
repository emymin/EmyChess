# EmyChess

A complete chess table for VRChat worlds, written in C# with UdonSharp.

**What it does.** Two players sit down, pick a mode and play. Everybody else in the instance can watch. The table knows the rules, runs the clock, records the game and lets you replay it.

**How it works.** The table shares one line of text, the position, with every player. Each player's game rebuilds the pieces from that line. The moving pieces themselves are never sent.

**What to keep an eye on**
- Add the package to your own world project. This repository is not meant to be opened as a Unity project.
- Use a current VRChat Worlds SDK. Board size and high scores need its saved player data.
- Scale the prefab by the same number on all three axes, or the pieces look distorted in the hand.
- The table has no legs. Put your own table or stand under it.
- The prefab follows VRChat's rules for standalone headsets, but nobody has tested it on one yet.
- The match list lives as long as the instance. Only board size and high scores are saved for the next visit.

**Contents:** [Features](#features) · [Structure](#structure) · [Architecture](#architecture) · [The math behind it](#the-math-behind-it) · [Compatibility](#compatibility) · [Configuration](#configuration) · [Installation](#installation) · [How to play](#how-to-play) · [Troubleshooting](#troubleshooting) · [Contributing](#contributing) · [License](#license)

## Features

![The chess table during a game](Docs/Images/overview.jpg)

<table>
<tr>
<td width="33%" valign="top"><img src="Docs/Images/game-modes.jpg" alt="Mode buttons above the board"><br><b>Four modes:</b> Standard, Chess 960, Free Placement and Puzzles in three difficulties</td>
<td width="33%" valign="top"><img src="Docs/Images/legal-moves.jpg" alt="Dots on the squares a queen can reach"><br><b>Legal moves:</b> dots show where a piece can go, yellow squares show the last move</td>
<td width="33%" valign="top"><img src="Docs/Images/promotion.jpg" alt="Four pieces above a pawn on the last rank"><br><b>Promotion:</b> choose the real piece above the pawn</td>
</tr>
<tr>
<td width="33%" valign="top"><img src="Docs/Images/clock.jpg" alt="Chess clock with a different time for each player"><br><b>Clock:</b> time, increment and a separate time for each player</td>
<td width="33%" valign="top"><img src="Docs/Images/puzzle.jpg" alt="A puzzle seen from the black side"><br><b>Puzzles:</b> solve as many as you can before the time runs out</td>
<td width="33%" valign="top"><img src="Docs/Images/free-placement.jpg" alt="Spare pieces beside the board"><br><b>Free Placement:</b> no rules, with spare pieces at the side</td>
</tr>
<tr>
<td width="33%" valign="top"><img src="Docs/Images/replay.jpg" alt="Replay bar above the board"><br><b>Replay:</b> step through a game and try out other moves</td>
<td width="33%" valign="top"><img src="Docs/Images/2d-view.jpg" alt="A flat board floating beside the table"><br><b>2D view:</b> move it, resize it or wear it on the wrist</td>
<td width="33%" valign="top"><img src="Docs/Images/away-sign.jpg" alt="A sign that says who is away"><br><b>Away players:</b> a stuck table can be freed by anyone</td>
</tr>
</table>

<img src="Docs/Images/wall-boards.jpg" alt="Match history and puzzle score boards" width="520">

**Wall boards:** match history with PGN export, and puzzle scores.

The pictures are rendered from the prefab outside of Unity. Light and colours depend on your world.

## Structure

```text
Packages/com.emymin.emychess/
├── Runtime/
│   ├── EmyChess+table.prefab     the table (the file name also has a version)
│   ├── MatchHistory.prefab       wall board: finished games of all tables
│   ├── PuzzleScores.prefab       wall board: high scores of the players present
│   ├── ExampleScene.unity        one table with both wall boards
│   ├── Scripts/
│   │   ├── ChessManager.cs       seats, modes, turns, record and syncing
│   │   ├── Board.cs, Piece.cs    the pieces and the marks on the squares
│   │   ├── Notation.cs           reads and writes FEN and PGN
│   │   ├── Timer.cs              the clock
│   │   ├── Gamerules/            legal moves, check, Chess 960
│   │   ├── Interactions/         square clicks, promotion, spare pieces
│   │   └── Misc/                 puzzles, 2D view, VR buttons, stools, wall boards
│   ├── Prefabs/                  one prefab per type of piece
│   └── Art, Audio, Materials, Models
└── Editor/                       board inspector and benchmark
```

## Architecture

`ChessManager` is the centre. Input goes in, it asks `Board` and `DefaultRules` whether a move is legal, and sends the result to everybody.

```mermaid
flowchart LR
    subgraph Input
        Hand[TouchButtons<br/>VR hands]
        Square[LegalMoveTarget<br/>square clicks]
        Grab[Piece<br/>grab or click]
    end
    subgraph Table
        Manager[ChessManager]
        Board[Board]
        Rules[DefaultRules]
        Notation[Notation]
        Clock[Timer]
        Puzzle[PuzzleRush]
    end
    subgraph Display
        View[BoardView2D]
        History[MatchHistory]
        Scores[PuzzleScores]
    end
    Saved[(Saved player data)]
    Hand --> Manager
    Square --> Board
    Grab --> Board
    Board <--> Manager
    Board --> Rules
    Manager --> Notation
    Manager <--> Clock
    Manager <--> Puzzle
    Manager --> View
    Manager --> History
    Manager --> Saved
    Puzzle --> Saved
    Saved --> Scores
```

**One move, from hand to everybody**

```mermaid
sequenceDiagram
    actor Player
    participant Board
    participant Rules as DefaultRules
    participant Manager as ChessManager
    participant Others as Other players
    Player->>Board: drops a piece or clicks a square
    Board->>Rules: is this move legal?
    Rules-->>Board: yes
    Board->>Manager: move made
    Manager->>Manager: record it, switch the clock, look for the end of the game
    Manager->>Others: position as FEN
    Others->>Others: rebuild the pieces from it
```

**What is shared, and how**

| Data | Owner | Sent |
|---|---|---|
| Position, seats, mode, record of the game | whoever acted last | once per change |
| Clock | one player's game | continuously, smoothed on the way |
| Match history | one player's game | when a game ends |
| Board size, high scores | each player | saved by VRChat for this world |
| 2D view, stools | nobody | never, they exist only for you |

**Life of a game**

```mermaid
stateDiagram-v2
    [*] --> Setup
    Setup --> Playing: Start
    Playing --> Paused: a player disconnects
    Paused --> Playing: they sit down again
    Playing --> Over: mate, draw, resignation or time
    Over --> Replay: step through the game
    Replay --> Over: back to the last move
    Over --> Playing: Rematch
    Playing --> Setup: Reset
    Paused --> Setup: Reset
    Over --> Setup: Reset
```

## The math behind it

### Squares

With file $`x`$ and rank $`y`$ counted from 0, every square is one number. A step of $`(\Delta x, \Delta y)`$ is then a single addition.

```math
i = 8x + y \qquad\qquad i' = i + 8\,\Delta x + \Delta y
```

A square is light when $`x + y`$ is odd.

![Square numbers, and the lines along which an attack on the king is searched](Docs/Images/squares-and-attacks.svg)

### Check and legal moves

To see whether a square is attacked, the rules look outwards from it. Only the first piece on each of the eight lines and the eight knight squares can matter.

With $`M(p)`$ for everything a piece can do by its way of moving, $`B_m`$ for the board after move $`m`$ and $`k_m`$ for the square of the own king on it, the legal moves are

```math
L(p) = \{\, m \in M(p) \;:\; k_m \text{ is not attacked on } B_m \,\}
```

Castling has one more condition: no square the king starts on, crosses or lands on may be attacked.

Checkmate is check with $`L(p)`$ empty for every own piece. Stalemate is the same without check.

### Draws

With $`h`$ half moves since the last capture or pawn move, a game is drawn without a claim when one of these holds:

```math
h \ge 100 \qquad \text{or} \qquad \#\{\text{same position}\} \ge 3
```

Two positions are the same if pieces, side to move, castling rights and en passant square match. Stalemate and positions in which neither side can ever give mate are draws too. A player who runs out of time draws if the opponent could never give mate.

### Chess 960

There are 4 squares for each bishop, 6 for the queen and 10 pairs for the knights. The king goes between the rooks.

```math
4 \cdot 4 \cdot 6 \cdot \binom{5}{2} = 960
```

A random number $`N`$ from 0 to 959 is taken apart again by division with remainder:

```math
\begin{aligned}
\text{light bishop} &= 2\,(N \bmod 4) + 1, & N_1 &= \lfloor N / 4 \rfloor \\
\text{dark bishop} &= 2\,(N_1 \bmod 4), & N_2 &= \lfloor N_1 / 4 \rfloor \\
\text{queen} &= N_2 \bmod 6, & N_3 &= \lfloor N_2 / 6 \rfloor
\end{aligned}
```

The bishops get a file, the queen the free file with that number. $`N_3`$ picks one of the 10 pairs of free files for the knights.

![Placing the pieces for position number 518, which is the normal one](Docs/Images/chess960.svg)

### Evaluation bar

The bar compares material. It is no engine and does not look ahead. With $`W_p`$ and $`B_p`$ pieces of each type and the usual values $`v_p`$ (1, 3, 3, 5, 9), White's lead $`D`$ and share $`w`$ of the bar are

```math
D = \sum_{p} v_p\,(W_p - B_p) \qquad\qquad w = \min\left(1,\ \max\left(0,\ \frac{1}{2} + \frac{D}{2M}\right)\right)
```

where $`M`$ is the setting `Eval Bar Max Range`. The bar moves there along $`s(t) = 3t^2 - 2t^3`$.

![White's share against material lead, and the movement of the bar](Docs/Images/evaluation-bar.svg)

### Clock

In every step $`\Delta t`$ only the side to move loses time. After its move it gains the increment $`I`$. The coloured bar shows the time left as a part of the starting time $`T_0`$.

```math
T \leftarrow \max(0,\ T - \Delta t) \qquad\quad T \leftarrow T + I \qquad\quad \text{bar} = \min\left(1,\ \frac{\lceil T \rceil}{T_0}\right)
```

### Puzzles

The list has $`n`$ puzzles sorted by rating. Difficulty $`d \in \{0, 1, 2\}`$ owns one third of it:

```math
\left[\ \left\lfloor \frac{n\,d}{3} \right\rfloor,\ \left\lfloor \frac{n\,(d+1)}{3} \right\rfloor\ \right)
```

Puzzles are drawn like cards: a random one of those left swaps places with the next one in line. None comes back before you have seen all of that difficulty. The score board sorts by the sum of the three high scores, and the player who joined first wins a tie.

### Hands and buttons in VR

The hand counts as a point half a hand length in front of the knuckles. With $`b_x, b_y`$ for how far that point is beside the button and $`z`$ for how far in front of it,

```math
d = \sqrt{(2 b_x)^2 + (2 b_y)^2 + z^2}
```

The button with the smallest $`d`$ reacts if $`d \le`$ `Reach`. The factor 2 makes the button straight ahead win over its neighbour.

![Side view of the space in which a hand reacts to a button](Docs/Images/hand-reach.svg)

## Compatibility

### Platforms

| System | Play | Build a world with it |
|---|---|---|
| Windows | Yes, desktop and VR | Yes, the platform VRChat supports |
| Linux | With Proton in Steam | With ALCOM and Unity for Linux. VRChat does not officially support its SDK there |
| macOS | No VRChat client | With ALCOM and Unity for macOS. VRChat does not officially support its SDK there |
| Android and standalone headsets | Should work, not tested yet | Add the Android module to Unity on one of the systems above |
| iOS | Not tested | Add the iOS module to Unity |

VRChat lists what its client needs under [System Requirements](https://help.vrchat.com/hc/en-us/articles/1500002378722).

Players on different platforms share the same game. Upload the world once for each platform, with the same blueprint ID.

### Input

Three kinds of input lead to the same actions, so a desktop player and a VR player can share a table.

| | Pieces | Buttons and sliders | Text fields, `Stool` sliders, match history |
|---|---|---|---|
| Desktop | click the piece, then a square | mouse | mouse |
| VR | grab and drop | hand near the button, then trigger | laser pointer |

### Game files

| Format | Reads | Writes |
|---|---|---|
| PGN | games from Lichess, Chess.com, ChessBase, FICS and similar programs. Comments and variations are skipped | names, result, date, time control, and the clock times at the table |
| FEN | the starting position of a Chess 960 game | the starting position of a Chess 960 game |

Not accepted: custom starting positions, other variants and null moves. Of several games in one text, the first is loaded.

## Configuration

Select the object in the prefab and change the field in the Inspector. Nothing has to be set for a normal table.

| Object | Field | Changes |
|---|---|---|
| `ChessManager` | `Hold Duration` | how long `Resign`, `Offer draw` and `Reset` are held |
| | `Minimum Board Scale`, `Maximum Board Scale` | limits of the board size slider |
| | `Eval Bar Max Range` | material lead that fills the evaluation bar |
| `AfkWarning` | `After Seconds` | time until an away or disconnected player can be removed by anyone |
| | `Table Radius` | how near the table a player's clicks count |
| `PuzzleRush` | `Duration` | time for one puzzle |
| | `Pause` | wait before the opponent answers |
| `BoardView2D` | `Minimum Size`, `Maximum Size`, `Size Step` | size of the 2D view |
| | `Grab Distance`, `Wrist Distance` | how near a VR hand has to be to grab or wear it |
| `TouchButtons` | `Reach`, `Hold Reach`, `Maximum Depth` | distances for VR hands |
| `WhiteStool`, `BlackStool` | `Floor Layers` | layers that count as floor |
| | `Speed` | how fast a stool rises |
| `StoolSlider` | `Max Value` | highest stool, in centimetres |
| `MatchHistory` | `Tables` | the `ChessManager` of every table to list |
| `ClickSound` | `AudioClip`, `Volume` | the click of buttons, sliders and lifted pieces. Only the player who causes it hears it |
| `Board`, `ChessManager`, `Timer` | the sound fields | the sounds of the game, which everybody hears |
| `Board` | numbers beside the pieces, then `Generate pieces` | how many pieces of each type exist, for promotion and Free Placement. Open the prefab first |

**Your own puzzles.** They are the text `puzzles` of `PuzzleRush`, one puzzle per line, with the first four columns of the [Lichess puzzle database](https://database.lichess.org/#puzzles): id, position, moves, rating. Keep them sorted by rating. The Inspector hides the text because of its length, so set it with an editor script. Nothing is downloaded while playing.

**Your own buttons.** The sides of a button are a child called `Sides`. Scale it after you resize the button. `TouchButtons` lists every button that VR hands can use. To make a new button click, add `AudioSource.Play` of `ClickSound` to its `On Click`.

## Installation

### 1. Get the tools

**Windows**
1. Install the [VRChat Creator Companion](https://vcc.docs.vrchat.com/). It helps you install Unity Hub and the right Unity version.
2. Create a new World project in it.

**Linux**
1. Install Unity Hub and sign in, so that Unity has a license. Add the [Unity version VRChat uses](https://creators.vrchat.com/sdk/upgrade/current-unity-version/).
2. Install [ALCOM](https://vrc-get.anatawa12.com/alcom/), an open source replacement for the Creator Companion.
3. Create a new World project in it.
4. To play, install VRChat from Steam and let Steam run it with Proton.

**macOS**
1. Install Unity Hub and sign in, so that Unity has a license. Add the [Unity version VRChat uses](https://creators.vrchat.com/sdk/upgrade/current-unity-version/).
2. Install [ALCOM](https://vrc-get.anatawa12.com/alcom/) and create a new World project in it.
3. VRChat has no client for macOS. Test in Unity, then on a Windows PC or an Android device.

**For Android and iOS**, add the matching build module to that Unity version in Unity Hub.

### 2. Add the package

Download or clone this repository. Close Unity and copy the folder `Packages/com.emymin.emychess` into the `Packages` folder of your project.

Windows, PowerShell:
```powershell
Copy-Item -Recurse EmyChess\Packages\com.emymin.emychess C:\path\to\MyWorld\Packages\
```

Linux and macOS:
```sh
cp -R EmyChess/Packages/com.emymin.emychess /path/to/MyWorld/Packages/
```

Open the project and wait until the scripts are compiled.

To update, close Unity, delete the old folder and copy the new one. Your settings in the scene stay.

### 3. Place the table

1. Open `Packages/EmyChess/Runtime` in the Project window and drag `EmyChess+table` into the scene.
2. Move it to where you want it. To change its size, give `Scale` the same number on all three axes.
3. Leave the floor in front of both seats free, because the stools rise there. The floor needs a collider on the `Default` or `Environment` layer.
4. Put your own table or stand under it. If it pokes through the top, hide `TableUI/TableTop`.

`ExampleScene` in the same folder shows the finished setup.

### 4. Add the wall boards

Both are optional.

- **Match history:** drag `MatchHistory` into the scene. Add one entry per table to its `Tables` list and drag the `ChessManager` of that table into it.
- **Puzzle scores:** drag `PuzzleScores` into the scene. There is nothing to connect.

### 5. Test and upload

1. Press Play in Unity for a quick look. VRChat's ClientSim stands in for the game.
2. Open `VRChat SDK > Show Control Panel > Builder` and use `Build & Test` with two clients to try a game.
3. Upload the world. For Android, switch the platform there and upload again.

On Linux, `Build & Test` may not find the game. Upload the world as private and join it instead. On macOS, join the private world from another device.

For standalone headsets, bake the lights of your world and keep an eye on the number of tables. VRChat explains the limits in its [optimization guide](https://creators.vrchat.com/platforms/android/quest-content-optimization/).

## How to play

### Start
1. Press `Play White` or `Play Black`.
2. Pick a mode. It is only selected, nothing changes yet.
3. Set the clock: `-` and `+` change the time, `<` and `>` the increment. `Split` switches between White's time, Black's time and both.
4. Press `Start`.

### Move
- **Desktop:** click a piece, then a marked square.
- **VR:** grab a piece and drop it on a square.
- **Castling:** move the king two squares. In Chess 960, move it onto your own rook.
- **Promotion:** choose one of the pieces that appear above the pawn.
- **Buttons in VR:** hold an empty hand in front of a button until it gets an outline, then pull the trigger.

### Finish or leave
- Hold `Resign`, `Offer draw` or `Reset` until the button is full.
- `Reset` is the red arrow. It empties the seats, the game and the clock, and it is how you leave the table.
- `Rematch` starts again with the same players and time.
- `Menu` has `Undo move`, which either player can use during a game, and the board size.

### If somebody is gone
- **Disconnected:** the game and the clock stop. The player can rejoin the same instance and press their `Play` button to go on. The opponent can hold `Reset` at any time.
- **Away:** the clock keeps running. After a while a sign says who is missing, and anyone can hold `Reset`. One click or grab by that player takes the sign away.
- A game that is reset has no result and is not listed.

### Replay and PGN
- The bar above the board steps through the game. Move any piece to try something else. `Undo` leads back to the real game, which never changes.
- `Export / Import PGN` shows the game as text and loads another one. Loading works only while nobody is playing.
- On the match history board, `Export` shows one game and `Export all` shows every game.
- Worlds cannot use the clipboard. Click the text, press Ctrl+A, then Ctrl+C.

### Puzzles
1. Sit down, pick `Puzzles` and a difficulty, and press `Start`. One player is enough.
2. The opponent moves first, then you find the best answer.
3. A solved puzzle gives a point and the full time again. A wrong move brings the next puzzle while the clock runs on.

The board turns so that you always play from your side. Your best score for each difficulty is saved.

### Free Placement
- Take spare pieces from the side of the board. In VR, drop a piece off the board to remove it.
- `Reset board` brings back the normal position.

### 2D view and stool
- `2D View` opens a flat board for you alone. `-` and `+` resize it and `Flip` turns it.
- In VR, hold it to your other wrist and let go to wear it.
- The `Stool` slider raises an invisible step in front of your seat.

## Troubleshooting

| Problem | Try this |
|---|---|
| Buttons do nothing, scripts look empty | Look for red errors in the Unity Console and update the Worlds SDK. Then select a UdonSharp `.asset` file in `Runtime/Scripts` and press `Compile All UdonSharp Programs` |
| Pieces look bent when you turn them | Give `Scale` the same number on all three axes, also on the parents of the table |
| A stool does not rise or stands at the wrong height | Give the floor a collider and add its layer to `Floor Layers` |
| The match history stays empty | Fill its `Tables` list. Free Placement, puzzles, loaded games and games that were reset are not listed |
| A player is missing on the score board | Only players who are in the instance and have a score are listed |
| A button ignores your hand in VR | Use an empty hand and come closer until the outline appears |
| A PGN is refused | End the game first, and check the limits under [Game files](#game-files) |

## Contributing

Pull requests are welcome.

- Open the package in a world project as described above, not this repository.
- UdonSharp rewrites `.asset` files when it compiles. Commit them from one computer only, or they change back and forth.
- After changing a script, press Play and choose `EmyChess > Benchmark`. It times the main actions and compares them with your last run.
- To release, raise `version` in `package.json` and run the `Build Release` workflow on GitHub.

## License

The code is licensed under the [GNU General Public License v3.0](LICENSE). Everything else is licensed under [Creative Commons Attribution-ShareAlike 4.0](LICENSE-CC-BY-SA), except:

| Part | License |
|---|---|
| [Sounds](Packages/com.emymin.emychess/Runtime/Audio/NOTICE.md) by Enigmahack, from Lichess | GNU Affero General Public License v3.0 or later |
| Puzzles from the [Lichess puzzle database](https://database.lichess.org/#puzzles) | CC0 |
| [2D pieces](Packages/com.emymin.emychess/Runtime/Art/Chessnut2D/NOTICE.md) by Alexis Luengas | Apache License 2.0 |
| [Anta font](Packages/com.emymin.emychess/Runtime/Art/Anta-Regular-OFL.txt) by The Anta Project Authors | SIL Open Font License 1.1 |

The original EmyChess by emymin is also on [Booth](https://emymin.booth.pm/items/3126194).
