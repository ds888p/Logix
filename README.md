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
| Simulator | Independent .NET class library |
| Controller family | STM32F4 (prototype target) |
| Controller firmware | C/C++ |
| Controller program format | Versioned binary format |

.NET 11 is an STS release. Keep the SDK and runtime on supported servicing updates.

## Repository layout

```text
src/
  Logix.App/          WPF desktop application
  Logix.Core/         Domain models, block definitions, validation and project files
  Logix.BlockEditor/  Custom visual block editing surface
  Logix.Simulator/    Offline Boolean simulation engine
tests/
  Logix.Tests/        Automated domain and simulator tests
```

Planned modules, to be introduced when their first implementation is ready:

- `Logix.Protocol`: controller communication and binary program format.
- Additional test coverage for editor behavior and hardware protocol.

## Current capabilities

- Add basic logic blocks from a palette.
- Move blocks on a zoomable and pannable canvas.
- Select and delete blocks.
- Save and reopen a project.
- Connect output ports to input ports.
- Share a central block/port definition catalog between the editor and domain layer.
- Validate block references, port directions, data types, duplicate connections and single-driver inputs.
- Assign PLC-style logical tag names to digital, Real and Integer I/O blocks; validate identifier syntax and case-insensitive uniqueness.
- Manage a project-wide tag table in the desktop UI: add, delete and select tags; edit the symbol name, Boolean/Integer/Real data type, typed initial value and description. Tags are saved and restored with the project. Validation rejects invalid names, duplicate IDs/names and non-finite Real initial values.
- Simulate Boolean logic, typed Integer and Real constants, outputs, arithmetic and comparison blocks without hardware.
- Execute TON timers and CTU counters during periodic scan-cycle simulation.
- Start and stop live simulation from the desktop workspace.
- Toggle digital inputs and edit Real/Integer inputs while simulation is running; the next scan uses a stable snapshot of all input values.
- Display HIGH/LOW states on blocks and highlight energized connections.
- Detect invalid connections and combinational cycles before executing a simulation.

The simulator runs deterministic PLC-style scan cycles, and the desktop UI executes a scan every 50 ms while simulation is active. TON timers accumulate elapsed scan time and reset when their input goes low. CTU counters increment on each rising edge of CU, reset while R is high, and activate Q when the configured preset count is reached. TON and CTU presets are stored in the project; accumulated timer time and counter state remain runtime-only. Real-number blocks use IEEE 754 double precision: Real Input provides a live runtime value, Real Constant provides a configured value, ADD/SUB/MUL/DIV perform arithmetic, and Real Output exposes the resulting value. Numeric ports are type-checked by the shared block catalog; division by zero and non-finite results are reported as simulation errors. Greater-than, greater-or-equal, less-than, less-or-equal, equal and not-equal blocks compare Real values and produce Boolean signals that can feed ordinary logic, timers and counters. Integer values use signed 64-bit semantics with checked overflow and division-by-zero errors; Integer Input provides a live runtime value, while Integer Constant is fixed project configuration; integer arithmetic and comparison results can feed Boolean logic. The live editor displays signal states, counter values and numeric results.

The central tag table is available in the desktop properties panel and persists with the project. The domain model now defines Boolean, Integer and Real Tag Read/Tag Write block kinds with typed ports, project-tag references and validation for missing tags, type mismatches and multiple writers. Runtime read/write execution and desktop palette/property editing are still pending; these block kinds are not yet usable in the live editor. Existing I/O block tag names remain block metadata for backward compatibility.

## Build

Requirements:

- Windows
- .NET 11 SDK (11.0.101 or a later 11.0 servicing SDK)
- Visual Studio 2026 with the .NET desktop development workload, or the .NET CLI

Build and run:

```powershell
dotnet restore Logix.sln
dotnet build Logix.sln
dotnet test Logix.sln
dotnet run --project src/Logix.App/Logix.App.csproj
```

A Windows GitHub Actions workflow builds the solution on pushes and pull requests.

## Status

Early development. The project file format and runtime semantics are not yet stable. The simulator supports combinational Boolean logic and TON timers during scan-cycle execution.
