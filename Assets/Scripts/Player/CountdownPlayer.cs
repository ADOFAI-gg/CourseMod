using System;
using R3;
using UnityEngine;

namespace CourseMod.Player {
	/// <summary>
	/// The countdown between two levels, in unscaled seconds. Owned by <see cref="CourseTransition"/>.
	/// </summary>
	public class CountdownPlayer : IDisposable {
		public CountdownPlayer(CoursePlayer coursePlayer) {
			_coursePlayer = coursePlayer;
			_countdownSeconds = coursePlayer.Course.Settings.CountdownSeconds;

			Reset();
		}

		/// <summary>
		/// Seconds left; infinity when the course has no countdown (it then only ends by skipping). It starts at
		/// <see cref="DataModel.CourseSettings.CountdownSeconds"/> − 1 and shows best rounded up: the countdown has always
		/// ended on reaching 1, so a 5-second countdown shows 4, 3, 2, 1.
		/// </summary>
		public readonly ReactiveProperty<float> TimeLeft = new();

		/// <summary>
		/// Raised when the countdown ends; the value is true when it was skipped.
		/// </summary>
		public readonly Subject<bool> CountdownEnded = new();

		private readonly CoursePlayer _coursePlayer;
		private readonly int? _countdownSeconds;
		private IDisposable _updateCycle;

		public bool IsRunning => _updateCycle != null;

		/// <summary>
		/// The countdown can be skipped now: it's running and the next level has loaded.
		/// </summary>
		public bool CanSkip => IsRunning && _coursePlayer.CurrentLevelPlayer.CurrentValue is { CanStartPlaying: { Value: true } };

		public void Reset() {
			Stop();

			if (_countdownSeconds is { } seconds) {
				TimeLeft.Value = Math.Max(0, seconds - 1);
			} else {
				TimeLeft.Value = float.PositiveInfinity;
			}
		}

		public void Start() {
			Stop(); // if not ran, calling this method twice creates indisposable object

			_updateCycle = Observable.EveryUpdate(UnityFrameProvider.Update).Subscribe(_ => {
				var time = TimeLeft.Value;
				TimeLeft.Value = Math.Max(0, time - Time.unscaledDeltaTime);

				if (time <= 0) {
					End();
				}
			});
		}

		public void Stop() {
			_updateCycle?.Dispose();
			_updateCycle = null;
		}

		/// <summary>
		/// Ends the countdown early, if <see cref="CanSkip"/>.
		/// </summary>
		public bool Skip() {
			if (!CanSkip)
				return false;

			EndInternal(true);
			return true;
		}

		public void End() => EndInternal(false);

		private void EndInternal(bool skipped) {
			Stop();
			TimeLeft.Value = 0;

			CountdownEnded.OnNext(skipped);
		}

		public void Dispose() {
			_updateCycle?.Dispose();
			TimeLeft?.Dispose();
			CountdownEnded?.Dispose();
		}
	}
}
