using System.Diagnostics;
using Android.Views;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Java.Lang;
using Microsoft.Maui.Layouts;

namespace SurfaceViewRemovalRepro;

public class ReproPage : ContentPage
{
	const int elementCount = 12;
	const int columnCount = 3;
	const int delayStepCount = 16;

	readonly AbsoluteLayout videoLayout = new() { HeightRequest = 460 };
	readonly Label statusLabel = new() { Text = "Pick a view type. The app adds, moves and removes MediaElements until you close it." };
	readonly VerticalStackLayout buttonLayout;

	string runName = "manual";

	public ReproPage()
	{
		buttonLayout = [CreateStartButton(AndroidViewType.SurfaceView), CreateStartButton(AndroidViewType.TextureView)];
		Content = new VerticalStackLayout { Padding = new Thickness(16, 48, 16, 16), Spacing = 8, Children = { statusLabel, buttonLayout, videoLayout } };
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();

		// CI starts the app with: adb shell am start ... -e view SurfaceView -e seconds 60 -e run 1
		var intent = Platform.CurrentActivity?.Intent;
		if (System.Enum.TryParse<AndroidViewType>(intent?.GetStringExtra("view"), out var viewType))
		{
			var seconds = double.Parse(intent?.GetStringExtra("seconds") ?? "60", System.Globalization.CultureInfo.InvariantCulture);
			runName = intent?.GetStringExtra("run") ?? runName;
			await RemoveMovingMediaElementsAsync(viewType, TimeSpan.FromSeconds(seconds));
		}
	}

	Button CreateStartButton(AndroidViewType viewType)
	{
		var button = new Button { Text = $"Start with {viewType}" };
		button.Clicked += async (_, _) => await RemoveMovingMediaElementsAsync(viewType, TimeSpan.MaxValue);
		return button;
	}

	async Task RemoveMovingMediaElementsAsync(AndroidViewType viewType, TimeSpan duration)
	{
		buttonLayout.IsEnabled = false;
		var mediaElements = Enumerable.Range(0, elementCount).Select(index => CreateMediaElement(viewType, index)).ToArray();
		var stopwatch = Stopwatch.StartNew();
		var removalCount = 0;

		for (var round = 0; stopwatch.Elapsed < duration; round++)
		{
			foreach (var mediaElement in mediaElements)
			{
				videoLayout.Children.Add(mediaElement);
			}

			// The surfaces are created and shown in these frames
			for (var frame = 0; frame < 4; frame++)
			{
				await WaitForNextFrameAsync();
			}

			// Any animation or scroll does this: the views move, so a render thread updates the positions of their surfaces
			foreach (var mediaElement in mediaElements)
			{
				mediaElement.TranslationY = round % 2 is 0 ? 24 : 0;
			}

			await WaitUntilTheFrameIsDrawnAsync();
			BusyWait(TimeSpan.FromMicroseconds(100 * (round % delayStepCount)));

			// The render thread's helper updates the views one after another, so the last one still waits for its update
			foreach (var mediaElement in mediaElements.Reverse())
			{
				videoLayout.Children.Remove(mediaElement);
				removalCount++;
			}

			if (round % 25 is 0)
			{
				Report($"{viewType}: {removalCount} removals in {stopwatch.Elapsed.TotalSeconds:F0} s");
			}
		}

		Report($"{viewType}: DONE without a crash, {removalCount} removals in {stopwatch.Elapsed.TotalSeconds:F0} s");
	}

	void Report(string message)
	{
		statusLabel.Text = message;
		Android.Util.Log.Info("SurfaceViewRepro", $"[{runName}] {message}");
	}

	static MediaElement CreateMediaElement(AndroidViewType viewType, int index)
	{
		var mediaElement = new MediaElement { AndroidViewType = viewType };
		AbsoluteLayout.SetLayoutBounds(mediaElement, new Rect(index % columnCount * 110, index / columnCount * 80, 100, 60));
		return mediaElement;
	}

	static Task WaitForNextFrameAsync()
	{
		var frameSource = new TaskCompletionSource();
		var choreographer = Choreographer.Instance ?? throw new InvalidOperationException("The UI thread has no Choreographer.");
		choreographer.PostFrameCallback(new FrameCallback(frameSource));
		return frameSource.Task;
	}

	// Called in a frame callback, so the runnable runs right after the frame went to the render thread
	Task WaitUntilTheFrameIsDrawnAsync()
	{
		var drawnSource = new TaskCompletionSource();
		var platformView = videoLayout.Handler?.PlatformView as Android.Views.View ?? throw new InvalidOperationException("The layout has no platform view.");
		platformView.Post(new Runnable(drawnSource.SetResult));
		return drawnSource.Task;
	}

	// The wait changes from round to round, so the removal meets the render thread at different moments
	static void BusyWait(TimeSpan time)
	{
		var start = Stopwatch.GetTimestamp();
		while (Stopwatch.GetElapsedTime(start) < time)
		{
		}
	}

	sealed class FrameCallback(TaskCompletionSource frameSource) : Java.Lang.Object, Choreographer.IFrameCallback
	{
		public void DoFrame(long frameTimeNanos) => frameSource.SetResult();
	}
}
