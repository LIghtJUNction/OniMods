[img]https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/.agents/skills/oni-workshop-description/assets/ai-generated-congratulations.png[/img]
[h1]CONGRATULATIONS![/h1]
[b]THIS MOD IS ENTIRELY AI-GENERATED[/b]
Third-party libraries and original game assets retain their authorship and licenses.

[h1]High-risk experiment · Disposable saves only[/h1]
[b]Back up your original save first. Keep your main colony out of this test.[/b] CycleTrim 0.4.28 changes the simulation. Crashes, lost mass, unusual flow, broken saves and mod conflicts are possible.
[img]https://images.steamusercontent.com/ugc/16577396228254920349/E0581ED77C159C8ABA71A6CA55B3B08007A9A918/[/img]
Start a test world or work on a separate copy. Mixed saves require an OniSim reader that supports the custom format. Older versions may reject them. Uninstalling or downgrading may leave the save unreadable. Return to your previous setup and load the backup to resume your original colony.

[h2]Can two gases share a cell?[/h2]
[img]https://images.steamusercontent.com/ugc/14905546925537533009/9D7C0407DD68B8F21B448B3A56740705B52036DC/[/img]
Look at the boundary between gases. Teal represents oxygen and orange represents carbon dioxide. CycleTrim tracks their masses separately to study flow and mixing. The dots illustrate the idea. See the in-game images below.

CycleTrim skips sorting ordered pickup lists and reuses memory for resource highlights and liquid animations. Pipe materials refresh immediately when you switch flow filters. Linux U60-766861 still uses the original simulator. Our large colony still stuttered and showed no overall speedup. We recommend Jlib 0.3.12.

[h2]Installation[/h2]
[img]https://images.steamusercontent.com/ugc/13371466658379578415/412929BE8740937097C604FDF5417B8D074FC3E9/[/img]
[url=https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839]Subscribe to Jlib[/url] (0.3.10 or a compatible newer version) and this item. In Mods, move Jlib above CycleTrim, enable both and restart the game.
Check mod options for settings. If something goes wrong, stop overwriting the save. Include your game build, platform, reproduction steps and a log with private details removed.

[h2]What has been observed?[/h2]
In a Linux x64 U60 (763796) development test, six oxygen and carbon dioxide cells retained mass and temperature across a save and reload. Windows and macOS native support remains limited to 744825 and awaits live testing. Pipes, buildings and long runs need more checks. The GPU experiments have yet to demonstrate a game-wide FPS improvement.

[url=https://github.com/LIghtJUNction/OniMods/blob/main/docs/cycletrim-u60-multicomponent-live-20261120.json]Test record[/url] · [url=https://github.com/LIghtJUNction/OniMods/blob/main/mods/CycleTrim/OniSim/docs/save-format.md]Mixed saves and the ONIMIX extension[/url]

These sketches and screenshots show earlier experiments. Zero partial pressure in the old tooltip was a placeholder. Pressure and partial pressure are currently unavailable.

[url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/handdrawn-gpu-explainer-en.gif]GPU sketch[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-gas-mix.png]Gas[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-liquid-mix.png]Liquid[/url] · [url=https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/mods/CycleTrim/docs/images/experimental-species-card.png]Earlier tooltip[/url]

[url=https://github.com/LIghtJUNction/OniMods/blob/main/mods/CycleTrim/README.md]Full guide[/url] · [url=https://github.com/LIghtJUNction/OniMods/issues]Report an issue[/url]
