# Chaos Log

A score board for your Chaos Sanctuary runs in Diablo II: Lord of Destruction 1.13c, made for Slashdiablo.
Leave it open while you play: games come in by themselves.

**[Download Chaos Log v1.0-20261226](https://github.com/whshea9792/chaos-log/releases/download/v1.0-20261226/ChaosLog-v1.0-20261226.zip)** (Windows)

![Chaos Log](images/home.png)

## It shows

- **Loot**: how many of the monsters you met did drop.
- **XP**: how fast you level, and the games to the next level.
- **Time**: how long a game takes, and games per hour.
- **Sessions**: compare nights or ways of playing.

For Chaos runs only: numbers from other areas may be wrong.

## Set it up

1. Unzip. Put the `ChaosLog` folder in your Diablo II folder.
2. Start `ChaosLog.exe`.
3. No games in the list? Click **Change folder** and choose the one with `Game.exe` and `BH.dll`.

## Count loot

- Counts loot, XP and time with any BH.
- Tick it before you join a game.
- Windows asks for permission. Its firewall is open for Chaos Log while it counts.
- Several boxes: your main one is found by itself, or choose it.

Without it, kills, XP and time come from BH's run details. Without BH: only time.

## Safe

- Sends nothing over the internet.
- Changes no file of the game or of BH.
- Never saves your account or login.

## Four styles

![LoD, D2R, Day and Night](images/styles.png)

## Sessions

![Session data](images/sessions.png)

The full guide, release notes and change log are in the app under **?**, and in `README.txt` in the zip.

SHA-256 of `ChaosLog-v1.0-20261226.zip`: `00c47996ca2ef6bde13345c1b461e7ab26ffb8aabfbe178d08c4bd9b8ce188bd`

## Build it yourself

- The source is in `src`. Run `src\build.cmd`: it makes `ChaosLog.exe` and tests it.
- Needs only Windows with .NET Framework 4. Nothing to install.
- `Wire.cs` is all of Count loot: it only listens.

MIT licence: see `LICENSE`.

A fan-made tool, not made or endorsed by Blizzard Entertainment.
