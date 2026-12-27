# Your first DSPCore mod

[简体中文](README.md)

1. Install the .NET 8 SDK or later, BepInEx and DSPCore in a test profile. Copy the entire `Templates/Starter` folder to a separate workspace. Building inside `plugins` can cause BepInEx to load build outputs.
2. Create `DefaultPath.props` beside `Starter.csproj` and adjust the example below. `ProfileDir` contains `BepInEx` and `DSPGameDir` contains `DSPGAME.exe`. If your mod manager adds a package directory, set `DSPCoreDir` to the actual folder containing `DSPCore.dll` and `DSPCore.xml`. Keep these local paths private.

```xml
<Project>
  <PropertyGroup>
    <ProfileDir>D:\DSP-Test</ProfileDir>
    <DSPGameDir>D:\Steam\steamapps\common\Dyson Sphere Program</DSPGameDir>
    <DSPCoreDir>$(ProfileDir)\BepInEx\plugins\DSPCore</DSPCoreDir>
  </PropertyGroup>
</Project>
```

3. Set your unique GUID, name and version in `BepInPlugin` in `Plugin.cs`. Keep `BepInDependency`. The plugin calls `DspCore.Bind(this)` once in `Awake`. Use `mod` to register features. If you want named game IDs, pick one language under `Templates/Vanilla` in the developer files and copy its `Vanilla.cs` into the project. Combining languages defines `DSPCore.Vanilla` multiple times.
4. Run `dotnet build Starter.csproj -c Release` in the project folder. The template uses C# 12 and .NET Framework 4.7.2. Copy only `bin/Release/Starter.dll` into the profile's `BepInEx/plugins/Starter/`, restart the game and look for your GUID and `loaded with DSPCore` in `BepInEx/LogOutput.log`.

The first run only logs the binding. See `DSPCore/Authoring/AI.md` and the module `Examples` folders in the developer files for more features. Reference additional Unity modules from the game's `DSPGAME_Data/Managed` folder with `Private="false"`.

## Optional resource assembly

Copy `Templates/Resource` next to the Starter folder. Run `dotnet build Resource.csproj -c Release` from Resource. Copy `bin/Release/Starter.Resource.dll` next to the plugin DLL. Add these lines after binding in `Awake` to load both language tables.

```csharp
var resources = mod.Resources.FromAssembly("Starter.Resource.dll");
mod.Localization.Load(resources, "Locale");
```
