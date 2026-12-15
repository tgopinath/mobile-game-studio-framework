# Studio Framework package docs

Module-level docs live next to each module (`Runtime/<Module>/README.md`). Studio-wide architecture is in the repository's top-level `Documentation/` folder.

## Quick start (Core)

```csharp
using Studio.Core;

var check = FrameworkInfo.EnsureCompatible("0.1.0");
if (!check.IsSuccess) { /* show an "update required" screen */ }

var services = new ServiceRegistry();
services.Register<ISaveService>(new LocalSaveService());
services.Register<IProfileService>(new ProfileService(), typeof(ISaveService));
var started = await services.StartAsync();
if (!started.IsSuccess) StudioLog.Error("Boot", started.Error.ToString());
```

`ISaveService` and `IProfileService` above are illustrative; they arrive in later phases.
