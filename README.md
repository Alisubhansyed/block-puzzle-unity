# Block Puzzle (Unity)

An 8×8 block puzzle for Android. Drag pieces onto the board; filling a row or a column clears it, and clearing several lines at once scores a combo bonus. The game ends when no piece in the tray fits.

The whole game is built from code (`Assets/Scripts`), so there are no scenes or prefabs to set up by hand.

## Project layout
| Path | What it is |
|---|---|
| `Assets/Scripts/BlockPuzzleGame.cs` | Game logic, input, rendering |
| `Assets/Scripts/GameBootstrap.cs` | Starts the game automatically when the app launches |
| `Assets/Editor/BuildScript.cs` | Command-line Android build (also in the editor menu: **Build → Android APK**) |
| `.github/workflows/android-build.yml` | Builds the APK on every push to `main` and sends it to Slack |
| `ci/slack_upload.sh` | Uploads a file to Slack with Slack's current upload API |

Unity version: **6000.0.86f1** (Unity 6 LTS).

## One-time setup for automatic builds

Add these under **GitHub repo → Settings → Secrets and variables → Actions → New repository secret**:

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | The whole contents of your `Unity_lic.ulf` file (see below) |
| `UNITY_EMAIL` | Your Unity account email |
| `UNITY_PASSWORD` | Your Unity account password |
| `SLACK_BOT_TOKEN` | Slack bot token, starting with `xoxb-` |
| `SLACK_CHANNEL_ID` | The channel ID, starting with `C` |

### Getting the Unity license file
1. Install **Unity Hub** on your computer and sign in.
2. Activate a free **Personal** license (Hub → Preferences → Licenses → Add).
3. Open the license file and copy all of its text into the `UNITY_LICENSE` secret:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

### Creating the Slack bot
1. Go to https://api.slack.com/apps → **Create New App** → *From scratch*.
2. **OAuth & Permissions** → Bot Token Scopes: add `files:write` and `chat:write`.
3. **Install to Workspace**, then copy the **Bot User OAuth Token** (`xoxb-…`).
4. In Slack, open the channel and type `/invite @YourAppName`.
5. Channel ID: open the channel name → the ID is at the bottom of the *About* tab.

## Running a build
- Push to `main`, or go to **Actions → Android build → Run workflow**.
- The first build takes about 20–30 minutes; later builds are faster thanks to caching.
- The APK is posted to Slack and also saved as a downloadable artifact on the run page for 14 days.

To install it on your phone, open the APK from Slack and allow "Install unknown apps" when asked.

## Before publishing on Google Play
- Change `AppId` in `Assets/Editor/BuildScript.cs` to your own reverse-domain ID (for example `com.yourstudio.blockpuzzle`). It can never change after the first release.
- Google Play needs a signed **AAB**, not an APK. That needs a signing keystore, stored as more secrets.
