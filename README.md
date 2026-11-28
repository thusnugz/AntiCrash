# AntiCrash

BepInEx plugin for Gorilla Tag that drops known crash packets before they take your client down. Bad network spawns, oversized RPCs, and broken voice streams are ignored instead of being applied.

## What it does

While the plugin is enabled it guards four paths:

- **Remote spawns.** A networked instantiate is blocked when the prefab name is empty, the position is NaN or infinity, the view ID list is missing or longer than 32, any view ID is not positive, or a view ID is already in use.
- **Oversized RPCs.** `PhotonNetwork.ExecuteRpc` is skipped when the call carries more than 128 parameters.
- **Handler exceptions.** Exceptions thrown inside `PhotonNetwork.ExecuteRpc` and `PhotonNetwork.OnEvent` are swallowed so one bad packet does not crash the game.
- **Broken voice.** A remote voice stream is ignored when its sample rate is outside 8 kHz–96 kHz, it has fewer than 1 or more than 2 channels, or its frame or playback buffer is larger than the limits in `VoiceCrashGuard`. An `ArgumentException` while creating the audio clip is swallowed.

Blocked events are written to `BepInEx/LogOutput.log` with the prefixes `[AntiCrash]` and `[VoiceCrashGuard]`. The plugin does not kick or ban the other player. It only stops your client from applying that packet. It also does not cover every way the game can crash.

## How to use

You need Gorilla Tag and a BepInEx install whose `BepInEx/core` folder contains `BepInEx.dll` and `0Harmony.dll`. This project is built against that API (`BaseUnityPlugin`).

1. Edit `Directory.Build.props` if Gorilla Tag is not installed at `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag`. `GamePath` is the only path you should need to change.
2. From this folder, build the Release configuration:

   ```
   dotnet build -c Release
   ```

   The build copies `AntiCrash.dll` into `Gorilla Tag\BepInEx\plugins`.
3. Start Gorilla Tag.
4. Press **F6** to show or hide the AntiCrash window. While the window is open, the mouse cursor is unlocked.
5. Use **Anti-Crash Enabled** to turn the guards on or off. That checkbox is saved to `BepInEx/config/com.anticrash.anticrash.cfg` under `[General] Enabled`.

Leave it enabled. Turn it off only when you want to compare behavior without the guards.

## Build requirements

- .NET SDK (the project targets `netstandard2.1`)
- Gorilla Tag, so the compile can reference the game's `Managed` assemblies
- BepInEx core assemblies next to the game (`0Harmony.dll` and `BepInEx.dll`)

Game and BepInEx DLLs are referenced locally and are not part of this repository.

## License

[MIT](LICENSE)
