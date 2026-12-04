# DeskPet

[Русская версия](README.ru.md)

**A tiny pixel cat that keeps you company on your Windows desktop.** It sits over your windows without taking keyboard focus, reacts as you click and type, and sometimes asks for food or water. There’s no score to beat: it’s a small desk companion you can play with for a minute or leave snoozing while you work.

![DeskPet sitting](src/DeskPet.Content/sprites/idle/frame-00.png)
![DeskPet playing with yarn](src/DeskPet.Content/sprites/play-toy/frame-01.png)
![DeskPet asleep](src/DeskPet.Content/sprites/sleep/frame-01.png)

- **Look after your cat.** Pet it, feed it, give it water, take it for a walk, or play with yarn.
- **Make it yours.** Change its coat, dress it up with accessories from **Corner**, and discover little surprises in **Album**.
- **Keep it out of the way.** Move or hide the cat, mute sounds, reduce motion, or switch on **Do not disturb** from the tray.

## Run it on Windows

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). On Windows 10/11, open PowerShell in this repository and run:

```powershell
dotnet run -c Release --project src/DeskPet.App
```

You can also run `run.bat`. To make a standalone folder of app files, run `publish.bat`; it writes to `dist/DeskPet/`. That Windows x64 package needs the .NET 10 Desktop Runtime on the computer that runs it.

## First minute with your cat

| Do this | How |
| --- | --- |
| Pet the cat | Left-click it |
| Feed it or give it water | Right-click it when it asks |
| Move it | Hold **Ctrl** and drag with the left mouse button |
| Hide it or show it again | **Ctrl+Shift+P** by default, or **Hide** / **Show** in the DeskPet tray menu |
| Change its settings or quit | Right-click the DeskPet icon near the clock and choose **Settings** or **Exit** |

## What it reads and stores

DeskPet uses Windows input hooks to count clicks and key presses, even outside its own window. The optional secret-matching feature keeps a short sequence of key codes in memory only; it doesn’t save typed text or that sequence. You can turn it off in **Settings → Privacy**. Progress, settings, and technical logs stay in `%AppData%/DeskPet/`. See [Privacy](docs/PRIVACY.md) for details.

## Contribute

This is a C#/.NET 10 project with a WPF interface. To add an animation, start with [the animation guide](docs/ANIMATIONS.md); for code, see [Contributing](CONTRIBUTING.md) and [Architecture](docs/ARCHITECTURE.md). The animation and architecture guides are currently in Russian. AI-assisted contributions are welcome; review and test your work before sharing it. Before opening a pull request, run:

```powershell
dotnet test DeskPet.slnx -c Release
```

## License

[MIT](LICENSE).
