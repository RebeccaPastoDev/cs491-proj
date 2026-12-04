# Development Setup

## 1. Overview

This section provides the software requirements, installation instructions, configuration details, and development environment information needed to work on the ARPS-DT Lunar Rover project.

The purpose of this guide is to help future developers set up the required development environment, access the existing project files, and continue development using compatible software versions.

## 2. Required Software

The following software and tools are required for the project.

| Software | Required Version | Lab Status |
|---|---|---|
| GitHub Desktop | Latest | To be confirmed |
| Unity Hub | Latest | To be confirmed |
| Unity 6 | 6000.4.0f1 | To be confirmed |
| Qt OSS / Qt Creator | Latest | Installed |
| Qt Framework | 5.15.2 | Installed |
| MinGW | 8.1.0 (64-bit) | Installed |
| CMake | Included with Qt | Installed |
| OpenCV | 4.10.0 | Installed |
| Visual Studio | 2022 | To be confirmed |
| Meta Horizon Link | Latest | To be confirmed |
| ROS 2 | Humble | Refer to separate ROS 2 documentation |

## 3. Software Installation and Configuration

### 3.1 GitHub Desktop

GitHub Desktop is used to access and manage the shared project repository.

Download:
https://github.com/apps/desktop

Install the latest available version and sign in with the GitHub account that has access to the project repository.

### 3.2 Unity Hub and Unity 6

Unity Hub is used to manage Unity installations and projects.

The project requires Unity 6 version **6000.4.0f1** to maintain compatibility with the existing Unity project.

Download Unity Hub from the official Unity website and use it to install the required Unity Editor version.

The Unity application has already been downloaded on the lab computer, but the specific required version still needs to be confirmed and installed.

### 3.3 Qt OSS / Qt Creator

Qt is used to develop and run the rover's graphical user interface.

Download:
https://www.qt.io/development/download-qt-installer-oss

The required Qt Framework version is **5.15.2**.

The installer may initially require approximately 50 GB of storage. To avoid unnecessary downloads, select only the required components:

- Expand Qt version 5.15.2 and select MinGW 8.1.0 (64-bit).
- Select MinGW 8.1.0 under Build Tools.
- Ensure CMake is selected.
- Keep the additional required component already selected under the latest Qt version.

Qt OSS / Qt Creator has been installed and configured on the lab computer.

### 3.4 MinGW

MinGW is the compiler used to build the Qt application.

Required version:

- MinGW 8.1.0 (64-bit)

Make sure the compiler version matches the Qt configuration. Using a compatible compiler is necessary for successfully building the project.

MinGW has been installed and configured on the lab computer.

### 3.5 CMake

CMake is used as part of the project's build configuration.

CMake is included with the Qt installation. Ensure that the CMake component is selected during the Qt installation process.

CMake has been installed and configured on the lab computer.

### 3.6 OpenCV

OpenCV is used for computer vision functionality within the development environment.

Download:
https://opencv.org/releases/

Required version:

- OpenCV 4.10.0

Download version 4.10.0 and configure it with the compatible MinGW compiler.

OpenCV has been installed and configured on the lab computer.

### 3.7 Visual Studio

Visual Studio is required for Unity development.

Download:
https://visualstudio.microsoft.com/vs/unity-tools/

Install **Visual Studio 2022** (the purple Visual Studio application), not Visual Studio Code.

During installation, select the following workload:

- Game Development with Unity

The Visual Studio installation on the lab computer still needs to be confirmed.

### 3.8 Meta Horizon Link

Meta Horizon Link is required to connect the Meta Quest 3S headset to Unity for VR development and testing.

Download:
https://www.meta.com/quest/setup/

Install the latest available version and use it to connect the Meta Quest 3S headset to the development computer.

The installation on the lab computer still needs to be confirmed.

### 3.9 ROS 2

The project uses ROS 2 Humble for communication between the software components and the physical rover.

Required version:

- ROS 2 Humble

For ROS 2 installation, configuration, and physical rover communication instructions, refer to the separate ROS 2 documentation.

## 4. Current Lab Setup Status

The following components have been completed on the lab computer:

- Qt installation and configuration.
- MinGW installation and configuration.
- CMake installation and configuration.
- OpenCV installation and configuration.
- Successful compilation and launch of the Qt interface.

The following tasks remain:

- Confirm the remaining software installations.
- Transfer and test the Unity project on the lab computer.
- Test the VR environment.
- Consolidate project files for the final handoff.

## 5. Project Handoff Plan

The project files should be organized in a centralized folder on the lab computer to make them accessible to the next development team.

The folder should contain the project files, source code, and related resources developed throughout the project. This will allow the next team to access and continue working on the project without needing to download and organize each component individually.

If a flash drive is available, a duplicate copy of the project files can also be stored on it as an additional backup.

Some applications and dependencies may still require separate installation or configuration when setting up the project on a new computer.

## 6. GitHub Repository

The shared GitHub repository contains the project's source code, documentation, and development updates.

Repository:
https://github.com/RebeccaPastoDev/cs491-proj

Developers should use the shared repository to access the latest project files and documentation.

Before making changes, ensure that the latest version of the repository has been downloaded or pulled. Follow the team's Git workflow when committing and pushing updates.