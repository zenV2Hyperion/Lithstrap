# Contributing to Lithstrap

Thanks for wanting to help. Lithstrap is a bootstrapper, so most of the work is either
UI plumbing or a thin layer over Roblox's deployment API — small, testable changes land
fastest.

## Before you start

- Check the [issues](https://github.com/zenV2Hyperion/Lithstrap/issues) first. If what you
  want to do isn't listed, open one and describe it before writing code.
- Bug fixes and small improvements can go straight to a pull request.
- Anything larger — a new page, a new integration, a change to how updates work — open an
  issue and wait for a reply. It saves you writing something that gets turned down.

## Setting up

You need:

- Windows 10 or newer, x64
- .NET 6 SDK
- Visual Studio 2022 or 2026 with the .NET desktop workload, or just the SDK and a terminal

Clone with the UI library included:

```powershell
git clone --recurse-submodules https://github.com/zenV2Hyperion/Lithstrap.git
cd Lithstrap
```

If you cloned without it:

```powershell
git submodule update --init --recursive
```

Build:

```powershell
.\build.ps1
```

Output lands in `..\Build\Lithstrap`. `.\build.ps1 -Version 1.2.3` stamps the version;
without it the build reads `version.txt`, and failing that uses `1.0.0`.

## Making a change

1. Fork the repo.
2. Branch off `main` — `git checkout -b fix/short-description`.
3. Keep the change focused. One pull request, one thing.
4. Build it, run it, and check the thing you changed actually works.
5. Open the pull request against `main` and describe what it fixes or adds.

Write the pull request description as if the reviewer has never seen the code: what was
wrong, what you changed, and how you verified it.

## Code expectations

- Match the surrounding style. The project is C# with WPF and MVVM — file-scoped
  namespaces, `PascalCase` for members, `_camelCase` for private fields.
- No stubs, no `TODO`s left behind, no commented-out code.
- UI strings go in `Resources/Strings.resx`, never hardcoded in XAML or C#.
- Colours come from `UI/Style/Light.xaml` and `Dark.xaml`. Both dictionaries carry the same
  key set — if you add a key, add it to both.
- Anything user-facing has to work in light and dark.
- Bump nothing about the version; releases handle that.

## Using AI tools

Using an assistant to write or review code is fine. Submitting its output without reading it
is not. You are responsible for every line in your pull request, so:

- Run it. If you cannot explain why a line is there, take it out.
- Say so in the pull request if a meaningful amount of the change was machine-written.
- Do not paste generated boilerplate to pad out a change. Reviewers notice, and it wastes
  everyone's time.

## Reporting bugs

Open an issue with the template. Include:

- Lithstrap version, from **Settings → About**
- What you expected, what happened, and the steps to reproduce
- The log, from `%LOCALAPPDATA%\Lithstrap\Logs\Lithstrap.log`

## Licence

By contributing you agree that your work is licensed under the MIT licence in `LICENSE`.
