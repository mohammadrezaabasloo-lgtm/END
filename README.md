# Wallcrete PM – Source v1.5

Windows desktop application: C# / WPF / .NET 10 / SQLite.

## Changes in v1.5
- Added a Persian (Jalali) date picker with month navigation and direct year/month selection.
- Date entry remains editable manually; Jalali dates entered as `YYYY/MM/DD` are converted to ISO `YYYY-MM-DD` for database storage.
- Added date picker to PM plan dates, work-order due date, equipment installation date, and report date filters.
- Expanded Calendar & Alerts to show both open work orders and active PM plans, including overdue PM items.

## Build
Open `WallcretePM.csproj` in Visual Studio with .NET 10 SDK and build for Windows. GitHub Actions workflow is included.

The executable is built by the user through GitHub Actions. This source archive has not been compiled in this environment; run the workflow and report any compiler errors before deployment.
