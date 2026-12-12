# CSV Unit Converter 2.0

Modern (.NET 8) rebuild of the 2016 CSVUnitConverter.exe. Same features:

* **FPS to Metric** - field 5 and every 2nd field after the first text column are multiplied by 25.4
* **Metric to FPS** - divided by 25.4; "Apply Precision" rounds to the nearest (1/2)^n inch
* **Replace Text** - replace text on every line, or only lines containing a search string
* Output header lines `UNIT,INCH` / `PROFILE,DEFAULT_PROFILE`, third line copied as-is

## Get the .exe (no installs needed)
1. Create a free GitHub repo, upload this folder's contents (keep `.github/workflows`).
2. Open the **Actions** tab -> *Build Windows exe* -> open the run -> download `CSVUnitConverter-win-x64`.

## Or build locally
Install the .NET 8 SDK, then: `dotnet publish -c Release -o out`
