# Logix

Logix is an experimental, block-based PLC engineering environment.

The product direction is:

- A Windows desktop engineering application.
- A visual function-block editor.
- An offline simulator that shares execution semantics with the controller runtime.
- An STM32-based controller running a compact, validated binary program format.
- Online monitoring and controller communication.

## Technology baseline

| Area | Initial choice |
|---|---|
| Desktop language | C# |
| Desktop UI | WPF on .NET 11 |
| Architecture | MVVM-oriented, modular solution |
| Editor rendering | Custom WPF drawing surface |
| Project format | Versioned JSON |
| Controller family | STM32F4 (prototype target) |
| Controller firmware | C/C++ |
| Controller program format | Versioned binary format |

.NET 11 is an STS release. Keep the SDK and runtime on supported servicing updates.

## Repository layout

Current projects:

```text
src/
  Logix.App/          WPF desktop application
  Logix.Core/         Domain models and project file service
  Logix.BlockEditor/  Custom visual block editing surface
docs/
  architecture/
```

Planned modules, to be introduced when their first implementation is ready:

- `Logix.Simulator`: offline simulation engine.
- `Logix.Protocol`: controller communication and binary program format.
- Test projects for core, editor behavior, and simulation.

## First milestone

The first milestone is a usable desktop shell with a basic block workspace:

- Add basic logic blocks from a palette.
- Move blocks on a zoomable and pannable canvas.
- Select and delete blocks.
- Save and reopen a project.
- Keep the domain model independent of WPF.
- Establish the project file version from the beginning.

Interactive wiring, simulation, controller communication, and firmware upload are deliberately staged after the editor foundation.

## Build

Requirements:

- Windows
- .NET 11 SDK (11.0.101 or a later 11.0 servicing SDK)
- Visual Studio 2026 with the .NET desktop development workload, or the .NET CLI

Build and run:

```powershell
dotnet restore Logix.sln
dotnet build Logix.sln
dotnet run --project src/Logix.App/Logix.App.csproj
```

A Windows GitHub Actions workflow builds the solution on pushes and pull requests.

## Status

Early development. The project file format and runtime semantics are not yet stable.
