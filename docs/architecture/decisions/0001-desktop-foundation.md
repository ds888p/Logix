# ADR 0001: Desktop application foundation

- Status: Accepted
- Date: 2026-12-31

## Context

Logix needs a Windows engineering application with a custom block editor, offline simulation, project management, and later controller communication.

The editor may contain many blocks and wires. The rendering layer must therefore avoid creating a full WPF control for every visual item.

## Decision

- Use C# and .NET 11.
- Use WPF for the first Windows desktop implementation.
- Keep the domain model in `Logix.Core`, independent of WPF.
- Put the visual surface in `Logix.BlockEditor`.
- Render the scene through a custom `FrameworkElement` and `DrawingContext`.
- Keep simulation and controller protocol code outside the UI project.
- Store editable projects as versioned JSON. Define a separate binary format for controller deployment later.

## Consequences

This gives the project a simple Windows-first foundation and allows the editor rendering strategy to be benchmarked independently. WPF remains an implementation choice, not a dependency of the domain or future runtime.

.NET 11 is an STS release. The project must keep its SDK and runtime on supported servicing updates and reassess the framework before the end of its support window.
