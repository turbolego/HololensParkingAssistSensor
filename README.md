# HololensParkingAssistSensor

A lightweight UWP prototype for Microsoft HoloLens 1 that demonstrates a **parking sensor** concept using the device's depth sensing capabilities.

## Overview

The app continuously observes the spatial surface mesh provided by the HoloLens 1 **SpatialSurfaceObserver**. For each updated mesh it computes a rough distance from the device to the mesh centroid. When an obstacle is detected within **0.5 m**, the UI updates with a warning message – a simple analogue to a car's parking sensor beep.

## Architecture

```mermaid
flowchart TD
    A[HoloLens 1] -->|SpatialSurfaceObserver| B[SensorService]
    B -->|Distance Estimate| C[MainPage]
    C -->|UI Update| D[User]
```

## Project Structure

```
HololensParkingAssistSensor/
├─ .github/
│  ├─ workflows/
│  │  ├─ build-msix.yml          # Build and package workflow
│  │  └─ unit-tests.yml         # Unit tests workflow
├─ ParkingSensorApp/
│  ├─ ParkingSensorApp.csproj    # UWP project file targeting 10.0.17763 (HoloLens 1)
│  ├─ App.xaml.cs                # App entry point
│  ├─ MainPage.xaml              # Simple UI with a TextBlock
│  ├─ MainPage.xaml.cs           # Starts SensorService
│  ├─ SensorService.cs           # Core logic using SpatialSurfaceObserver
│  └─ SensorServiceTests.cs      # Unit tests for SensorService
└─ README.md                   # This file
```

## Building & Deploying

1. Open the solution in Visual Studio 2022 (or later) with the **HoloLens 1** UWP workload installed.
2. Set the target device to **Remote Machine** and connect to your HoloLens 1.
3. Build and deploy – the app will launch automatically and start reporting distance updates.

## Unit Tests

The project includes unit tests for the SensorService class. To run tests:

1. Open the solution in Visual Studio.
2. Select the **Test** menu and choose **Run All Tests**.
3. Alternatively, use the Test Explorer window to run individual tests.

## Future Work

- Replace the centroid-based distance estimate with a **ray-cast** against the mesh for more accurate proximity.
- Add audio feedback (e.g., a beep that varies with distance).
- Integrate **Research Mode** C++ APIs for raw depth frames if higher fidelity is required.

## GitHub Actions Workflows

### Build and Package

- Triggered on tags starting with 'v'
- Builds and packages the app as an MSIX
- Uploads the package as an artifact
- Creates a GitHub release with the package

### Unit Tests

- Triggered on pull requests and merges to main branch
- Runs unit tests using the Visual Studio Test task
- Reports test results

---
*Created by Kveita (GitHub: kveita) – © 2026*