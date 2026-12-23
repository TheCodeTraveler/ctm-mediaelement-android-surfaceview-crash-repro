# [Android] Removing a moving `MediaElement` can crash the app on Android 8.1 through 10

`MediaElement` draws its video through a `SurfaceView` by default. On Android 8.1 through 10 (API 27 through 29), removing a `SurfaceView` while a render thread updates its position can end the app with a native `SIGSEGV`. Android fixed that race in Android 11 (API 30): [`005c63e8c6e6`](https://android.googlesource.com/platform/frameworks/base/+/005c63e8c6e6e5b312dc9c4631c57fb12224df30).

The app adds twelve `MediaElement`s, moves them, and removes them right after the next frame, again and again, to hit a rare race quickly. No media is needed.

Reported as [CommunityToolkit/Maui#3591](https://github.com/CommunityToolkit/Maui/issues/3591).

## Run it

1. Start an Android 9 (API 28) or Android 10 (API 29) emulator.
2. `dotnet build SurfaceViewRemovalRepro.csproj -c Release -t:Run`
3. Tap **Start with SurfaceView** and wait. The app ends, usually within seconds.
4. Start it again and tap **Start with TextureView**: it keeps running.

## Expected and observed

| | SurfaceView (the default) | TextureView |
| --- | --- | --- |
| API 27, 28 and 29 | **crashes** (`SIGSEGV` on a `hwuiTask` thread) | keeps running |
| API 30 and 31 | keeps running | keeps running |
| API 32 and 36 | keeps running | not run |

[CI](https://github.com/TheCodeTraveler/ctm-mediaelement-android-surfaceview-crash-repro/actions) runs this table on emulators, and is green only when every cell is as shown. Each cell gets up to three runs of 60 seconds. The job summaries show the counts and the backtrace.

## Versions

CommunityToolkit.Maui.MediaElement 13.0.0, .NET MAUI 11.0.10, .NET SDK 11.0.100 or a later patch
