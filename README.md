# Stormvote
This is an overlay for Heroes of the Storm that, upon you finishing a match, displays you who exactly upvoted you on the reward screen.

It does not connect to HotS process and doesn't read anything from the game screen — no risk of triggering the anti-cheat.  
It doesn't connect to Internet or write any data on your disk except a tiny log for troubleshooting purposes.

![](Screenshot.png)

## Usage
Start the `stormvote.exe` — app icon should appear in the Windows tray.  
You can start it either before or after starting HotS, it doesn't matter.

After you finish a match and exit to the score screen, you will receive your notifications.

### Custom replays folder
By default, HotS uses `%userprofile%\Documents\Heroes of the Storm` folder to store its dynamic data like configs and replays.  
If for any unlikely reason you've set up a different custom folder (don't confuse that with the game installation folder), write its path to the `config.xml` in the app root like that:  
`<GameFolder>D:\Heroes of the Storm</GameFolder>`

## Caveats
- HotS must run in «windowed» or «windowed (fullscreen)» mode — using true «fullscreen» mode doesn't allow the overlay to be shown above the game.
- To capture your upvotes you must see them (number going up) on the reward screen — if you skip it and quickly exit to the score screen before upvotes are casted, they become unavailable.

## Troubleshooting
If you see any error message or experience any trouble, right click the app icon in taskbar, press «Open log» and copy the details into a new issue in the repository.

## Compilation
Just open the solution in VS 2026 and build it.
