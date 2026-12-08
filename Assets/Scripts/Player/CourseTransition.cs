using System;
using System.Collections.Generic;
using System.Linq;
using CourseMod.Components.Scenes;
using CourseMod.DataModel;
using CourseMod.Patches;
using CourseMod.Utils;
using DG.Tweening;
using JetBrains.Annotations;
using R3;
using UnityEngine.SceneManagement;

namespace CourseMod.Player {
	/// <summary>
	/// The flow of a running course between its levels: the start, the countdown before each next level, the end of
	/// an attempt, retry and quit. It also saves personal bests. A transition scene
	/// (<see cref="CourseTransitionSceneBase"/>) presents it: it reacts to <see cref="Phase"/> and calls
	/// <see cref="Proceed"/>, <see cref="SkipCountdown"/>, <see cref="Retry"/> or <see cref="Quit"/> once its UI is ready.
	/// </summary>
	/// <remarks>Owned by the course session; get it from <see cref="CourseModApi.CurrentTransition"/>.</remarks>
	public sealed class CourseTransition : IDisposable {
		internal CourseTransition(CoursePlayer player, [CanBeNull] string returnSceneName) {
			Player = player;
			ReturnSceneName = returnSceneName;
			Countdown = new CountdownPlayer(player);

			_disposables.Add(_phase);
			_disposables.Add(_summary);
			_disposables.Add(Countdown);
			_disposables.Add(player.CourseEnded.Subscribe(OnCourseEnded));
			_disposables.Add(Countdown.CountdownEnded.Subscribe(_ => _canSkipCountdown.Value = false));

			// skipping needs the next level loaded; the level player changes with every level
			_disposables.Add(player.CurrentLevelPlayer
				.Select(level => level == null ? Observable.Return(false) : level.CanStartPlaying.AsObservable())
				.Switch()
				.Subscribe(_ => _canSkipCountdown.Value = Countdown.CanSkip));
			_disposables.Add(_canSkipCountdown);
		}

		public readonly CoursePlayer Player;

		/// <summary>
		/// The countdown before each next level. It runs during <see cref="CourseTransitionPhase.NextLevel"/>.
		/// </summary>
		public readonly CountdownPlayer Countdown;

		/// <summary>
		/// The scene to go back to on <see cref="Quit"/>; level select if null.
		/// </summary>
		[CanBeNull]
		public readonly string ReturnSceneName;

		public Course Course => Player.Course;

		/// <summary>
		/// The index of the level being loaded or played; -1 before the first one and after an attempt ended.
		/// </summary>
		public int LevelIndex => Player.Index.Value;

		public int LevelCount => Player.LevelPlayers.Length;

		public ReadOnlyReactiveProperty<CourseTransitionPhase> Phase => _phase;
		private readonly ReactiveProperty<CourseTransitionPhase> _phase = new(CourseTransitionPhase.None);

		/// <summary>
		/// The outcome of the last attempt, set when it ends (before <see cref="CourseModApi.CourseEnded"/>); null
		/// while an attempt runs.
		/// </summary>
		public ReadOnlyReactiveProperty<CourseEndSummary> Summary => _summary;
		private readonly ReactiveProperty<CourseEndSummary> _summary = new();

		/// <summary>
		/// The countdown runs and the next level has loaded, so <see cref="SkipCountdown"/> would work.
		/// </summary>
		public ReadOnlyReactiveProperty<bool> CanSkipCountdown => _canSkipCountdown;
		private readonly ReactiveProperty<bool> _canSkipCountdown = new();

		/// <summary>
		/// The levels finished so far in this attempt, with their totals. Empty after the attempt ended; use
		/// <see cref="Summary"/> then.
		/// </summary>
		public CoursePlayRecord Progress => new CourseResult {
			Records = Player.PlayRecords.Where(r => r.HasValue).Select(r => r.Value).ToArray(),
		}.ToStoredValue();

		private readonly List<IDisposable> _disposables = new();

		[CanBeNull] private IDisposable _pendingLoad;
		private bool _levelPrepared;
		private bool _proceedWhenLoaded;
		private bool _quitting;

		//
		// Called by the scene and the patches
		//

		/// <summary>
		/// Shows the course start. The transition scene calls this when it starts.
		/// </summary>
		internal void EnterBegin() {
			if (_phase.Value != CourseTransitionPhase.None)
				return;

			GameplayPatches.RequestLevelPause();
			_levelPrepared = false;
			SetPhase(CourseTransitionPhase.Begin);
		}

		/// <summary>
		/// The current level was completed and the course goes on to the next one.
		/// </summary>
		internal void EnterNextLevel() {
			GameplayPatches.RequestLevelPause();
			_levelPrepared = false;
			SetPhase(CourseTransitionPhase.NextLevel);
		}

		/// <summary>
		/// Loads the level to play next behind the transition UI, and starts the countdown in
		/// <see cref="CourseTransitionPhase.NextLevel"/>. Call it once your UI covers the game: loading resets the game
		/// scene and kills running tweens, so start it after your show animation. The default
		/// <see cref="CourseTransitionSceneBase"/> hooks call it at once, and <see cref="Proceed"/> calls it if nobody did.
		/// Only the first call per phase does something.
		/// </summary>
		public void PrepareLevel() {
			var phase = _phase.Value;
			if (_levelPrepared || (phase != CourseTransitionPhase.Begin && phase != CourseTransitionPhase.NextLevel))
				return;

			_levelPrepared = true;

			if (phase == CourseTransitionPhase.NextLevel) {
				Player.NextLevel();
				Countdown.Reset();
				Countdown.Start();
				_canSkipCountdown.Value = Countdown.CanSkip;
				return;
			}

			// the game scene loads together with the transition scene; the level can only load once it's there
			_pendingLoad = Observable.EveryUpdate(UnityFrameProvider.Update)
				.Where(_ => scnGame.instance)
				.Take(1)
				.Subscribe(_ => {
					_pendingLoad = null;
					Player.NextLevel();

					if (_proceedWhenLoaded)
						Proceed();
				});
		}

		/// <summary>
		/// The attempt ended (cleared, failed, or given up); show its result.
		/// </summary>
		internal void EnterEnd() {
			Countdown.Stop();
			_canSkipCountdown.Value = false;
			SetPhase(CourseTransitionPhase.End);
		}

		/// <summary>
		/// The player restarted the current level from the game (not the first level, which restarts vanilla).
		/// </summary>
		internal void RestartLevel() {
			// as before the transition refactor: the restart drops every running tween
			try {
				DOTween.KillAll();
			} catch {
				// ignored
			}

			StartCurrentLevel();
		}

		//
		// Called by presenters
		//

		/// <summary>
		/// Starts the level that <see cref="CourseTransitionPhase.Begin"/> or <see cref="CourseTransitionPhase.NextLevel"/>
		/// loaded. Call it when the transition UI is out of the way (e.g. when the countdown ended). Does nothing in
		/// other phases, so calling it twice is safe.
		/// </summary>
		public void Proceed() {
			var phase = _phase.Value;
			if (phase != CourseTransitionPhase.Begin && phase != CourseTransitionPhase.NextLevel)
				return;

			PrepareLevel();

			if (_pendingLoad != null) {
				// the first level hasn't started loading yet; start it as soon as it does
				_proceedWhenLoaded = true;
				return;
			}

			_proceedWhenLoaded = false;
			Countdown.Stop();
			_canSkipCountdown.Value = false;

			StartCurrentLevel();
			SetPhase(CourseTransitionPhase.Playing);
		}

		/// <summary>
		/// Ends the countdown early if <see cref="CanSkipCountdown"/>. The countdown's
		/// <see cref="CountdownPlayer.CountdownEnded"/> fires with true; proceed from there.
		/// </summary>
		public bool SkipCountdown() => _phase.Value == CourseTransitionPhase.NextLevel && Countdown.Skip();

		/// <summary>
		/// Plays the course again from its first level, without the start screen or a countdown. Only in
		/// <see cref="CourseTransitionPhase.End"/>.
		/// </summary>
		public void Retry() {
			if (_phase.Value != CourseTransitionPhase.End || _quitting)
				return;

			_summary.Value = null;
			Player.NextLevel();
			StartCurrentLevel();
			SetPhase(CourseTransitionPhase.Playing);
		}

		/// <summary>
		/// Leaves the course for <see cref="ReturnSceneName"/>, behind the game's wipe. The session ends once the
		/// screen is black.
		/// </summary>
		public void Quit() {
			if (_quitting)
				return;

			_quitting = true;
			var targetScene = ReturnSceneName ?? GCNS.sceneLevelSelect;

			SceneTools.LoadSceneAnimated(() => {
				// end the course session only now, so vanilla logic doesn't kick in under the wipe
				CourseSession.End();
				SceneManager.LoadScene(targetScene);
			}, null);
		}

		//
		// ---
		//

		private void SetPhase(CourseTransitionPhase phase) {
			LogTools.Log($"Course transition: {_phase.Value} -> {phase}");
			_phase.Value = phase;
		}

		private void StartCurrentLevel() {
			var levelIndex = Player.Index.Value;
			if (levelIndex < 0 || levelIndex >= Course.Levels.Count) {
				LogTools.Warning($"No level to start at index {levelIndex}");
				return;
			}

			LogTools.Log($"Proceed to level index {levelIndex}");

			var level = Course.Levels[levelIndex];

			if (level.CutsceneFile != null && CourseTools.CutscenesSupported)
				CourseCutsceneScene.BeginCutscene(level.CutsceneFile, GameplayPatches.RequestLevelStart);
			else {
				if (level.CutsceneFile != null)
					LogTools.Warning($"Skipping the cutscene of level {levelIndex}: cutscenes aren't supported yet");
				GameplayPatches.RequestLevelStart();
			}
		}

		private void OnCourseEnded(CourseResult result) {
			var previousBest = Course.GetPlayRecord();
			var summary = new CourseEndSummary(result, previousBest);

			if (summary.IsPersonalBest)
				Course.SaveRecord(summary.Record);

			_summary.Value = summary;
		}

		public void Dispose() {
			_pendingLoad?.Dispose();

			foreach (var disposable in _disposables)
				disposable.Dispose();
		}
	}
}
