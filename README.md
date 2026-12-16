# HololensParkingAssistSensor

A lightweight UWP prototype for Microsoft HoloLens 1 that demonstrates a **parking sensor** concept using the device's depth sensing capabilities.

## Overview

The app observes the HoloLens 1 spatial surface mesh using **SpatialSurfaceObserver**, applies each mesh's `VertexPositionScale` before transforming its vertices, and measures the closest mapped triangle point inside a narrow forward-facing cone. The displayed distance is the median of the latest three valid measurements to reduce mesh-update jitter. A live, sampled point-cloud overlay remains available across the wider forward view. It reports the measured distance in metres and warns when a mapped surface is within **0.5 m**. The dots are projected mapped-surface vertices, not the actual infrared projector pattern or raw depth-camera output.

## Architecture

```mermaid
flowchart TD
    A[HoloLens 1] -->|SpatialSurfaceObserver| B[SensorService]
    B -->|Nearest mapped surface distance| C[MainPage]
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
│  ├─ ParkingSensorApp.csproj    # UWP project file targeting HoloLens 1
│  ├─ App.xaml.cs                # App entry point
│  ├─ MainPage.xaml              # Distance status and mapped-point visualization
│  ├─ MainPage.xaml.cs           # Starts SensorService
│  ├─ SensorService.cs           # Core logic using SpatialSurfaceObserver
│  └─ SensorServiceTests.cs      # Unit tests for SensorService
└─ README.md                   # This file
```

## Building & Deploying

1. Open the solution in Visual Studio 2022 (or later) with the **HoloLens 1** UWP workload installed.
2. Set the target device to **Remote Machine** and connect to your HoloLens 1.
3. Build and deploy – the app will launch automatically and start reporting distance updates.

## Diagnostics

The app writes UTF-8 diagnostic logs to `ApplicationData.Current.LocalCacheFolder\Logs` in its package-local app data. On the emulator, find the `ParkingSensorApp-YYYY-MM-DD.log` file under the app's package folder in the user profile's `AppData\Local\Packages` directory. The log records startup and suspension, spatial-mapping progress and errors, and unhandled managed exceptions.

## Unit Tests

The project includes unit tests for the SensorService class. To run tests:

1. Open the solution in Visual Studio.
2. Select the **Test** menu and choose **Run All Tests**.
3. Alternatively, use the Test Explorer window to run individual tests.

## Future Work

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