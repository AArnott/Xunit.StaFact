# Overview

Run your xunit-based tests on an STA thread with the WPF Dispatcher, a WinForms or WinUI SynchronizationContext, or a cross-platform UI thread emulation.

Install it from NuGet:

[![NuGet package](https://img.shields.io/nuget/v/xunit.stafact.svg)](https://www.nuget.org/packages/Xunit.StaFact)

```console
dotnet add package Xunit.StaFact
```

## Highlights

- `[UIFact]` and `[UITheory]` for a cross-platform main-thread SynchronizationContext
- `[WpfFact]` and `[WpfTheory]` for the WPF dispatcher
- `[WinFormsFact]` and `[WinFormsTheory]` for Windows Forms
- `[WinUIFact]` and `[WinUITheory]` for the WinUI dispatcher queue
- `[StaFact]` and `[StaTheory]` for an STA thread without a synchronization context
- `[CocoaFact]` and `[CocoaTheory]` for AppKit on macOS

See [Features](docs/features.md) for the full list.

## Getting started

[Get started](docs/getting-started.md) with installation and a first example.
