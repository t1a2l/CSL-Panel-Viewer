# CSL Panel Viewer

Shows the panels of Cities: Skylines 1 and of your own mods without starting the game.
Save a code file and the panel is built and opened again a few seconds later. The next panel opens almost at once, because it is prepared in advance.

The panels are the game's and your mod's real ones, with their own code. The city around them is made up, so use it for
layout, texts, colors and values. How a mod behaves in a running city still has to be tested in the game.

## Download

Get the zip from the [latest release](https://github.com/t1a2l/CSL-Panel-Viewer/releases/latest). Take `CSL-Panel-Viewer-....zip` there, not "Source code", which has no viewer in it.

## What you need

- Windows and your own copy of the game
- The .NET SDK, version 8 or newer: https://dotnet.microsoft.com/download

Unity is not needed.

## Start

This is about the packaged program. To run it from this repository, see [Build it yourself](#build-it-yourself).

Unpack the whole zip and start **CSL Panel Viewer.exe**. The first time it finds the game through Steam, or asks for its folder,
and reads the panels, sprites and settings from it. That takes about a minute. The first build also downloads the .NET 3.5
reference files from NuGet if you do not have them yet. After a game update it reads the game again by itself.

Windows or a virus scanner may ask about the program the first time, because it is not signed.

## The window

- **Top**: the mod. *No mod* shows only the game's panels.
- **List**: the panels of that mod first, then the game's 104 panels in three groups. Type in the search box to find one.
  A **plus** in front of a panel opens its kinds: a private car or a bicycle, a fire truck or a post van, a metro or a ferry, a resident or
  a tourist. Clicking the panel itself opens the first one.
- **Fields** under the list: values for the panel. A change is shown right away.
- **Right**: the panel. Its buttons, tabs and sliders work. Panels larger than the window are made smaller.
- On the sample junction, for tools that work on roads, the mouse wheel zooms and the middle button drags the ground.
- **Below**: errors of the last build. When a panel opens but its code reports errors, a **Show errors** button appears at the right.
- **Show the mod's changes on game panels** (on from the start): the chosen mod runs as in the game, so its patches show on every game panel
  that it changes. Switch it off, or choose "No mod", to see the normal panels.
- **Load more mods...**: loads other mods of the list together with the chosen one, as in the game, so their patches show on the game panels side by side. Only the chosen mod's own panels are listed.

Try *Example mod* first: open `Scenarios/ExampleMod/StoragePanel.cs`, change something and save.

## Add your own mod

Press **Add a mod** and choose its `.csproj`. The list then shows every class that derives from `UIPanel`, and follows your code when you
add one. Panels that need nothing from the city open right away. Small parts of panels, such as list rows, are in the list too.

For a panel that needs a certain building or vehicle, press **Files** and let it make a `Scenario.cs`. The mod's folder in `Scenarios` has:

| File | What it is for |
| --- | --- |
| `panels.json` | names for panels, and the fields in the window |
| `Scenario.cs` | code that makes the data and opens the panel, only when needed |

The sample city for the game's panels is in `Scenarios/Shared/Samples.cs`. Change a name or number there and save to see it.

### panels.json

```json
{
    "title": "My mod",
    "modProject": "C:/Code/MyMod/MyMod.csproj",
    "modDll": "MyMod.dll",
    "extraDlls": [ "C:/Code/OtherMod/bin/Debug/*.dll" ],
    "panels": [
        {
            "title": "Storage panel",
            "fixedArgs": "panel=storage",
            "fields": [
                { "key": "fill", "label": "Stock %", "example": "65", "hint": "0 to 100" }
            ]
        }
    ]
}
```

- `extraDlls`: DLLs of other mods that yours needs. Leave it empty otherwise.
- `fixedArgs`: always sent to the scenario, usually to say which panel to open.
- `fields`: what can be changed in the window. `Scenario.cs` gets everything as one text, here `panel=storage;fill=65`.

The program sees a change in this file by itself.

### Scenario.cs

`Run` prepares the data, opens the panel and returns it with `yield return`. `Scenarios/Example/Scenario.cs` is the example to
copy from: it makes a fake warehouse and opens a panel on it. These helpers are in `Scenarios/Shared/Fake.cs`:

| Helper | What it does |
| --- | --- |
| `Args(text)` | splits the text from the window into names and values |
| `City()` | makes the game's managers, empty |
| `PatchGame()` | gives a simple answer where the game would ask Steam |
| `UseGameAtlas(view, load)` | makes the game's sprites available |
| `AddBuilding<T>(id, name, service, out ai)` | puts a building with that AI in the city |
| `Dormant<T>()` | makes a game component without starting it |
| `OpenClass(view, name)` | opens a panel by its class name |
| `Field(type, name)` | finds a private field |

`load("...")` gives a copy of one of the game's own panels, for mods that change or copy those: `FactoryPanel`,
`InputResourceTemplate`, `VariationPanel`, `ServicePanel`, `WarehousePanel`, `IndustryPanel`. For another one, find its name with
`dotnet run --project Tools\PanelReader -- "<Cities_Data folder>" --list <part of the name>`, add it to `gameUi` at the top of
`Tools/PanelReader/Program.cs` and press **Setup**.

## Build it yourself

`CSL Panel Viewer.sln` opens in Visual Studio 2022 with the .NET desktop workload and the .NET SDK 8 or newer. It needs your own copy of
the game. When that is not in Steam's default folder, start the program once and select it; the projects then find it too.

| Project | What it is |
| --- | --- |
| `Tools/Launcher` | the window of the program. Set it as the startup project. "Build Solution" builds only this one, and the program builds the others when it needs them |
| `Tools/PanelReader` | reads the panels, sprites, settings and the sample road from the game |
| `Tools/ViewerCode` | the code of the viewer, to edit and check it. Unity makes the viewer itself |
| `Scenarios/Game` | the sample city and the game's panels |
| `Scenarios/Example`, `Scenarios/ExampleMod` | an example mod and its scenario |

The program also needs the built viewer in a folder `Viewer` next to the solution. Either copy that folder from the packaged program, or build it
with Unity 5.6.7f1, the version of the game:

1. Copy `ColossalManaged.dll` and `ICities.dll` from the game's `Cities_Data/Managed` to `Assets/Plugins/CSL`.
   For the game's font, also copy the two files of `GameUI/fonts` to `Assets/Resources/Fonts`. You find them in a folder where the packaged program has run.
2. Run `Unity.exe -batchmode -quit -projectPath <this folder> -executeMethod CSLHarness.HarnessBuild.Run -cslBuild <this folder>/Viewer`

`Tools/make-package.ps1 -Version 1.0.0` makes the zip for a release, without any files of the game.

Files of the game (`GameUI`, `Scenarios/live`, `Viewer`, the DLLs above) are in `.gitignore`. Never commit them.

## Good to know

- A mod is only compiled. Steps that run after a build, such as copying it to the game's mod folder, are skipped. The program takes the mod's
  translations and pictures from its installed copy in the game's `Addons/Mods` folder, or from the project when it is not installed.
- When a mod uses another mod that is installed on your PC, that one is in the list of mods too, but it is not started.
- The city stands still. What a mod only works out while the city runs may be empty or at its first value.
- Mods keep their settings in `Viewer/GameUI/UserData`, so your real game settings stay as they are.
- The kinds of a panel are in `Scenarios/Shared/Variants.cs`, one line each. Copy a line, change it and save to get another one.
- Buttons that would move a building or the camera do nothing here. Policies and switches do work.
- Each panel takes a few seconds to open, because a new view is started for it. A view kept ready in the background is faster, but it could stop
  clicks from arriving, so it is off. To try it, add `"keepSpare": true` to `Scenarios/live/viewer.json`.
- A panel stays open here: its close button does nothing, and neither do buttons that go to another window. Pick that window in the list.
- The city is made up. Pictures of buildings are empty, and buttons that start something big (a new game, saving, loading, the policies and economy
  windows) only write a line in the errors list.
- **Before you pass the program on**, use the original zip. After the first start the folder holds files of the game: `GameUI`, `Scenarios/live`,
  and the library DLLs and fonts in `Viewer/Viewer_Data`.

Harmony is by Andreas Pardeike, in the version of the CitiesHarmony mod by boformer, MIT license. The font is Open Sans by Steve Matteson, Apache License 2.0. The views are drawn with Unity.
