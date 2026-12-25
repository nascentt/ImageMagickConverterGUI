# ImageMagick Converter GUI

ImageMagick Converter GUI is a lightweight Windows front end for ImageMagick. Its purpose is to make ImageMagick's powerful conversion engine easy to use for everyday batch jobs—add files or folders, choose an output format, and convert without typing command-line arguments. Images are processed on your PC; the GUI simply organizes the work and invokes `magick.exe` behind the scenes.

![ImageMagick Converter GUI showing batch conversion controls](docs/images/app-screenshot.png)

The GUI does not replace ImageMagick: it provides a friendlier workflow around it. Published Windows release ZIPs include the x64 GUI and ImageMagick runtime/configuration in an adjacent `ImageMagick` subfolder, while the source repository includes only the GUI source and pinned ImageMagick provenance record. In **Settings**, users can select another `magick.exe` instead.

## Features

- Add multiple images, drag and drop files, or add folders (optionally recursive).
- Convert to common image formats and PDF; choose output folder and lossy quality.
- Combine queued inputs as animated GIF/WebP/AVIF, multi-page PDF/TIFF, or multi-image ICO. The output list filters to compatible formats while **Combine to one file** is on.
- Reorder the queue by dragging rows or using the right-click Move up/Move down commands. Queue order determines animation frame or document page order.
- Avoid overwriting outputs by generating numbered names; view per-file conversion failures.

## Build from source

Requires the .NET 10 SDK and Windows Desktop targeting pack:

```powershell
dotnet build -c Release
dotnet publish -c Release -p:SelfContained=false
```

A normal source build does not include ImageMagick. To test conversions from a source checkout, install ImageMagick separately and select its `magick.exe` in **Settings**. To create the bundled distributable, use the release packaging steps below.

## Release packaging

When a GitHub Release is published, `.github/workflows/release.yml` builds the x64 app, downloads the pinned ImageMagick archive, verifies its SHA-256 from `ImageMagick/UPSTREAM.txt`, stages the necessary runtime/config/license files under the publish folder's `ImageMagick/` subfolder, runs a smoke conversion, and attaches a ZIP to the GitHub Release. The source repository and GitHub-generated source archives do not contain the ImageMagick binary/dependencies.

To create the same package locally on Windows (requires PowerShell, .NET 10 SDK, and 7-Zip):

```powershell
pwsh -File .\scripts\Build-Release.ps1 -Version v1.0.0
```

The ZIP is written to `artifacts/`. It contains the GUI publish output, the `ImageMagick/` runtime subfolder, README, and MIT license. The target PC needs the .NET 10 Desktop Runtime.

## Licensing

The original application source and assets are licensed under MIT; see [LICENSE](LICENSE). ImageMagick and its included delegate components are separate third-party software and are **not relicensed under MIT**. The release ZIP includes their applicable `ImageMagick/LICENSE.txt` and `ImageMagick/NOTICE.txt`; the pinned source archive and checksum are documented in [`ImageMagick/UPSTREAM.txt`](ImageMagick/UPSTREAM.txt).
