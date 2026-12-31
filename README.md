# Logix

Logix is an experimental, block-based PLC engineering environment.

The initial product direction is:

- A Windows desktop engineering application.
- A visual function-block editor.
- An offline simulator that shares the same execution semantics as the controller runtime.
- An STM32-based controller running a compact, validated binary program format.
- Online monitoring and controller communication in later milestones.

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

```text
src/
  Logix.App/          WPF desktop application
  Logix.Core/         Domain models and project format
  Logix.BlockEditor/  Visual block editing surface
  Logix.Simulator/    Offline simulation engine
  Logix.Protocol/     Controller protocol and binary program format
tests/
  Logix.Core.Tests/
  Logix.Simulator.Tests/
docs/
  architecture/
```

## First milestone

The first milestone is a usable desktop shell with a basic block workspace:

- Add basic logic blocks from a palette.
- Move blocks on a zoomable and pannable canvas.
- Save and reopen a project.
- Keep the domain model independent of WPF.
- Establish the project file version from the beginning.

Simulation, wiring interactions, controller communication, and firmware upload are deliberately staged after the editor foundation.

## Build

Requirements:

- Windows
- .NET 11 SDK
- Visual Studio 2026 with the .NET desktop development workload, or the .NET CLI

Build the solution:

```powershell
dotnet restore
dotnet build
dotnet run --project src/Logix.App/Logix.App.csproj
```

## Status

Early development. The project file format and runtime semantics are not yet stable.
