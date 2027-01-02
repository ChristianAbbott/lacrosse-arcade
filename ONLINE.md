# Online games

A first version, to find out whether playing together works.

## Playing
1. Everybody needs the same build of the game: **Lacrosse -> Build For Friends (Windows)** makes it in `Builds/LacrosseArcade`. Zip that folder and send it.
2. The host chooses PLAY, the ONLINE tab, HOST A GAME.
3. Friends choose PLAY, the ONLINE tab, JOIN A FRIEND, paste the host's address and press JOIN.
4. Everybody picks a side in the room. The host starts.

### The address
- **Same home network:** the address shown in the host's room. Windows may ask the host to let the game through the firewall.
- **Anywhere else:** the host's computer has to be reachable. The free way is a playit.gg tunnel: install it on the host's computer, make a **UDP** tunnel to local port **7777**, and give friends the address it shows. Friends install nothing. Opening UDP port 7777 on the router works too.

Anyone with the address can join while the room is open. Close the room when you are done.

## How it works
- The host's computer plays the whole game, as in an ordinary match. `Athlete.Update` runs with the controls of the person who has that player (`Controls.Use(seat.input)`); null means a bot or an offline game.
- Guests send their controls 60 times a second. A press is sent as a running count, so a lost packet loses nothing.
- The host sends 30 pictures a second: the pose of every visible part, only where it differs from the starting layout (`PoseStream`), and the clock, score and so on (`LacrosseMatch.WriteState`). Messages, sounds and hits are sent as events.
- A guest's match is a `Puppet`: it decides nothing and draws the host's pictures about 50 ms late, more when the connection is uneven. **A guest's own player therefore answers late by the ping plus that.** The host has no delay.
- The face-off marker is judged by what was on the guest's own screen, so a high ping is no handicap there.
- Guests see the host's team: typed names, mixed colours and all. Their own look is not sent.
- Different builds can't play together: raise `NetGame.Version` whenever what is sent changes.
- Replays: every computer remembers what it showed, and the host says when to play one and what stretch of it (`Replay.Write`). The host's clock stops meanwhile; network times are unscaled so they keep running.

## Rules for new code
- A new button goes through `Controls` **and** `PlayerInput`, or guests can't press it.
- Stick to world: `athlete.ToWorld`, not `match.cam.ToWorld`. Text for one player: `match.Tell(athlete, ...)`. Camera shake: `match.Shake`.
- Anything a guest has to know that isn't a pose, a sound or a message goes in `WriteState` and `ReadState`.

## Not in this version
- Prediction (a guest's own player answering at once), voice or text chat, a list of open games, season.
- The host leaving ends the game.
