# Cross-platform GUI
Requires .NET 10 SDK. From the repository root, prepare appsettings.json using the existing console setup or appsettings.example.json. Run:
```sh
dotnet run --project Gui/ZabbixMonitor.Gui.csproj
```
The working directory must contain appsettings.json. The GUI starts monitoring immediately; SMS may be sent according to the existing settings. Do not run the console monitor simultaneously. SMS preferences are stored in alarm-preferences.json in the working directory, keyed by trigger ID, so a recurring trigger remains muted. Warning alarms are displayed but do not send SMS. A change applies to subsequent monitoring cycles; an in-flight send cannot be recalled. The GUI must remain open for monitoring. Build and test on each target OS before deployment.
