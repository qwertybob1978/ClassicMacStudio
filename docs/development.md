# Development and validation



```powershell
dotnet test tests\ClassicMacIde.Core.Tests\ClassicMacIde.Core.Tests.csproj
dotnet build src\ClassicMacIde.App\ClassicMacIde.App.csproj
```

To run the repository's broader validation suite, install Deno and run:

```powershell
deno task test:all
```

Unit tests and successful cross-compilation do not establish guest behavior.
Run the app in the configured emulator (or target hardware) to validate guest
rendering and hardware I/O. See the [compatibility matrix](compatibility-matrix.md)
for verified and unverified target behavior.
