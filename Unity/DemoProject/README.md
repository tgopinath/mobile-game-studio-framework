# DemoProject

Unity project that consumes `com.baniantreee.studio.framework` from disk (`file:../../StudioFramework`) and runs its tests.
It is the framework's integration harness, not a game.

```bash
"/Applications/Unity/Hub/Editor/6000.6.12f1/Unity.app/Contents/MacOS/Unity" -batchmode -nographics \
  -projectPath Unity/DemoProject -runTests -testPlatform EditMode -testResults /tmp/editmode.xml -logFile -
```
