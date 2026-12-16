> [!CAUTION]
> The only official place to download Lithstrap is this repository. Any other
> website offering downloads and claiming to be us is not controlled by us.

<div align="center">

<img src="Bloxstrap/Lithstrap.png" width="128" alt="Lithstrap">

</div>

Lithstrap is a custom bootstrapper for Roblox, built on [Bloxstrap][bloxstrap].
It launches the player, carries its own flags, and puts the parts of the client
that Roblox keeps behind a menu in front of you.

If you found any bugs, [open an issue here][repo-new-issue].

> [!NOTE]
> Lithstrap is an application for **Windows 10 and above.**

## Features

- Detailed server information using [RoValra][rovalra]'s API
- Support for Roblox Studio
- FastFlags editor, with presets and profile switching
- Global Basic Settings editor
  - Frame rate cap, quality levels, and the rest of the client settings file
- Channel switcher, cache cleaner, mod presets and shortcut management
- Roblox page: recording and screenshot switches, crash-handler suppression,
  launch confirmation, and Lithstrap's own Discord presence
- Custom death sound, cursor and shift lock icon
- Emote Wheel page: colour themes, live preview, and custom centre/background pictures
- Discord Rich Presence
- Custom bootstrapper dialogs and themes

## Building

Requires the .NET SDK (see `global.json`) and the `wpfui` submodule.

```powershell
git submodule update --init --recursive
.\build.ps1                 # single-file exe into ..\Build\Lithstrap
.\build.ps1 -SelfContained  # bundled runtime, runs without .NET installed
```

## Special thanks

- [Bloxstrap][bloxstrap], which this is built on
- [Valra](https://github.com/NotValra) for providing their API
- Other independent contributors

[repo-new-issue]: https://github.com/lithstrap/lithstrap/issues/new

[bloxstrap]: https://bloxstraplabs.com
[rovalra]:   https://www.rovalra.com
