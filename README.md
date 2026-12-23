# [Android] Removing a moving `MediaElement` can crash the app on Android 8.0 through 12

`MediaElement` draws its video through a `SurfaceView` by default. On Android 8.0 through 12 (API 26 through 31), removing a `SurfaceView` while a render thread updates its position can end the app with a native `SIGSEGV`. Android fixed the race in 12L (API 32): [`2cafd8b44d0b`](https://android.googlesource.com/platform/frameworks/base/+/2cafd8b44d0b4c13b16fdcd2557352ec5496fcc3).

The app adds four `MediaElement`s, moves them, and removes them in the next frame, again and again. No media is needed.

## Run it

1. Start an Android 8.1 (API 27) or Android 10 (API 29) emulator.
2. `dotnet build SurfaceViewRemovalRepro.csproj -c Release -t:Run`
3. Tap **Start with SurfaceView** and wait. In CI the app ends within about a minute.
4. Start it again and tap **Start with TextureView**: it keeps running.

## Expected and observed

| | SurfaceView (the default) | TextureView |
| --- | --- | --- |
| API 27 and 29 | **crashes** (`SIGSEGV` on a `hwuiTask` thread) | keeps running |
| API 36 | keeps running | keeps running |

[CI](https://github.com/TheCodeTraveler/ctm-mediaelement-android-surfaceview-crash-repro/actions) runs this table on emulators, and is green only when every cell is as shown. Each view type gets up to three runs of 60 seconds. The job summaries show the counts and the backtrace.

## Versions

CommunityToolkit.Maui.MediaElement 13.0.0, .NET MAUI 11.0.10, .NET SDK 11.0.100 or a later patch
