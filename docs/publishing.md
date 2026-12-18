# Building & Publishing

## Automated GitHub Releases

The GitHub Actions workflow at [`.github/workflows/release.yml`](../.github/workflows/release.yml) runs on `windows-latest` whenever:
- A commit is pushed to `main`
- A tag matching `v*` is pushed
- The workflow is triggered manually via **Actions → Build and Release → Run workflow**

### What the Pipeline Does
1. Sets up `.NET 11.0.x` and restores `SoundcoreControl.csproj`.
2. Builds `Release` with an automatically incremented version (`1.0.<run_number>` on `main` pushes, or the tag version on `v*` pushes).
3. Runs `SoundcoreControl.exe --self-test` to validate packet framing, presets, P/Invoke marshaling, and WPF window startup.
4. Publishes a self-contained single-file `win-x64` executable (`SoundcoreControl-v<version>-win-x64.exe`).
5. Builds a Windows Installer package (`SoundcoreControl-v<version>-win-x64.msi`) using [WiX Toolset](../installer/SoundcoreControl.wxs) that installs into `Program Files\Soundcore Control` and creates a Start Menu shortcut.
6. Creates a GitHub Release (`softprops/action-gh-release@v2`) with auto-generated release notes and attaches both the `.exe` and `.msi` files.

---

## Publishing to Microsoft Store from VS Code (`.msix`)

The repository includes the Store manifest at [`installer/msix/Package.appxmanifest`](../installer/msix/Package.appxmanifest), Store PNG logo tiles in [`installer/msix/Assets/`](../installer/msix/Assets/), and [`build-msix.ps1`](../build-msix.ps1).

1. Open the VS Code terminal at the repository root and run:
   ```powershell
   .\build-msix.ps1
   ```
   *(Pass `-Version "1.0.1.0"` when bumping the Store package version; Microsoft Store requires the 4th segment to be `0`.)*
2. This publishes a self-contained `win-x64` build and packs `dist\SoundcoreControl_<version>_x64.msix` using `makeappx.exe` from the Windows SDK.
3. In **Microsoft Partner Center**, open your submission's **Packages** page and drag-and-drop `dist\SoundcoreControl_<version>_x64.msix` (or click **browse your files**). Microsoft Store signs the package automatically during certification.

---

## Publishing Manually in Visual Studio

### Standalone / Sideload `.exe`
1. Right-click **SoundcoreControl** in Solution Explorer → **Publish...**.
2. Choose **Folder** → **Next** → **Finish**.
3. Click **Show all settings**, set **Deployment Mode** to **Self-contained** (or *Framework-dependent*) and **Target Runtime** to **`win-x64`**.
4. Click **Save** → **Publish**.

### Microsoft Store (`.msixupload`)
1. Ensure the **Windows application development** workload is installed in Visual Studio Installer.
2. Add a **Windows Application Packaging Project** (`.wapproj`) to `soundcore.slnx` and reference `SoundcoreControl` under **Applications**.
3. Open `Package.appxmanifest` and enable the **Bluetooth** capability (`bluetooth`) along with Store visual assets.
4. Right-click the packaging project → **Publish → Associate App with the Store...** to link your reserved Partner Center app.
5. Right-click the packaging project → **Publish → Create App Packages... → Microsoft Store** → select **Release** (`x64`) → **Create** to generate the `.msixupload` package.
6. In **Microsoft Partner Center**, upload the `.msixupload` (use **Visibility → Private audience** or **Package flights** for alpha tester groups).
