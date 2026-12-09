using System;
using System.Collections.Generic;
using CourseMod.Player;
using CourseMod.Utils;
using JetBrains.Annotations;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CourseMod.Components.Scenes {
	/// <summary>
	/// The base of a scene that presents a running course between its levels. <see cref="CourseTransition"/> owns the
	/// flow (levels, countdown, results, personal bests); a subclass only shows it. Pass the subclass's scene as
	/// <see cref="CourseStartOptions.TransitionSceneName"/> to play a course through it.
	/// </summary>
	/// <remarks>
	/// <para>The scene stays loaded for the whole course, under the game scene. Override the <c>On…</c> hooks to show
	/// each phase, and call <see cref="Proceed"/>, <see cref="RequestSkipCountdown"/>, <see cref="RequestRetry"/> or
	/// <see cref="RequestQuit"/> once your UI is ready. The defaults act at once, so a bare subclass still plays the
	/// course: press to start, the countdown proceeds by itself, R retries and Escape quits on the end screen.</para>
	/// <para>The Unity messages here are <c>protected virtual</c>. Override them and call the base method; don't declare
	/// a <c>private</c> <c>Awake</c>/<c>Start</c>/<c>Update</c>/<c>OnDestroy</c> in a subclass, which hides these
	/// without a warning. Call <c>base.Start()</c> last: it begins the course.</para>
	/// </remarks>
	[PublicAPI]
	public abstract class CourseTransitionSceneBase : MonoBehaviour {
		/// <summary>
		/// The running course's flow, or null if the scene was loaded without a course.
		/// </summary>
		[CanBeNull]
		protected CourseTransition Transition { get; private set; }

		protected CourseTransitionPhase Phase => Transition?.Phase.CurrentValue ?? CourseTransitionPhase.None;

		/// <summary>
		/// Disposed with the scene; add subscriptions to the course here.
		/// </summary>
		protected readonly List<IDisposable> Disposables = new();

		// the session this scene was opened for; null if the scene was loaded without one
		[CanBeNull] private CourseSession _session;
		private int _phaseChangedFrame = -1;
		private float _escapeHeldTime;

		//
		// Unity messages
		//

		protected virtual void Awake() {
			_session = CourseSession.Current;
			Transition = _session?.Transition;

			if (Transition == null)
				return;

			Disposables.Add(Transition.Phase.Subscribe(OnPhaseChanged));
			Disposables.Add(Transition.Countdown.CountdownEnded.Subscribe(skipped => {
				if (Phase == CourseTransitionPhase.NextLevel)
					OnCountdownEnded(skipped);
			}));
		}

		/// <summary>
		/// Begins the course (<see cref="OnBegin"/>). Subclasses set up their UI first, then call this.
		/// </summary>
		protected virtual void Start() {
			Transition?.EnterBegin();
		}

		protected virtual void Update() {
			if (UpdateHoldEscapeToLeave())
				return;

			if (Transition == null)
				return;

#if DEBUG
			UpdateDebugShortcuts(Transition.Player);
#endif

			// the key that changed the phase (e.g. Escape opening the end screen) mustn't act on the new phase too
			if (Time.frameCount == _phaseChangedFrame)
				return;

			HandleInput();
		}

		protected virtual void OnDestroy() {
			foreach (var disposable in Disposables)
				disposable.Dispose();
			Disposables.Clear();

			// the scene went away without the player leaving the course (another scene was loaded over it)
			if (_session != null && _session == CourseSession.Current)
				CourseSession.End();
		}

		//
		// Presentation hooks
		//

		/// <summary>
		/// The course starts. Show your UI, then call <see cref="CourseTransition.PrepareLevel"/> to load the first level
		/// behind it (the default does at once), and <see cref="Proceed"/> to start it.
		/// </summary>
		protected virtual void OnBegin() => Transition?.PrepareLevel();

		/// <summary>
		/// A level was completed. Show your UI, then call <see cref="CourseTransition.PrepareLevel"/> (the default does
		/// at once): it loads the next level and starts <see cref="CourseTransition.Countdown"/>.
		/// </summary>
		protected virtual void OnNextLevel() => Transition?.PrepareLevel();

		/// <summary>
		/// The countdown ended, by itself or because it was skipped. The default proceeds to the level at once.
		/// </summary>
		protected virtual void OnCountdownEnded(bool skipped) => Proceed();

		/// <summary>
		/// A level is being played.
		/// </summary>
		protected virtual void OnPlaying() { }

		/// <summary>
		/// The attempt ended. <paramref name="summary"/> holds its result; a personal best is already saved.
		/// </summary>
		protected virtual void OnEnd([CanBeNull] CourseEndSummary summary) { }

		//
		// Actions; call them from your buttons, or override them to animate first
		//

		/// <summary>
		/// Starts the loaded level (from <see cref="CourseTransitionPhase.Begin"/> or after the countdown).
		/// </summary>
		public virtual void Proceed() => Transition?.Proceed();

		public virtual void RequestSkipCountdown() => Transition?.SkipCountdown();

		public virtual void RequestRetry() => Transition?.Retry();

		public virtual void RequestQuit() => Transition?.Quit();

		/// <summary>
		/// Whether the end screen's retry key works right now. Override it to block the key, e.g. while your end
		/// screen is busy; disable your own retry button by the same rule.
		/// </summary>
		protected virtual bool CanRetry => true;

		/// <summary>
		/// The end screen's retry key. Override it to use another key; show the same key in your UI.
		/// </summary>
		protected virtual KeyCode RetryKey => KeyCode.R;

		/// <summary>
		/// Whether the end screen's quit key (Escape) works right now. Override it to block the key, e.g. while your
		/// end screen is busy; disable your own quit button by the same rule. Holding Escape for 3 seconds still
		/// leaves the course.
		/// </summary>
		protected virtual bool CanQuit => true;

		/// <summary>
		/// Keyboard input for the current phase; runs every frame unless the phase changed in it. The default: the
		/// main key starts the course or skips the countdown; on the end screen <see cref="RetryKey"/> (R) retries and Escape quits, as far as
		/// <see cref="CanRetry"/> and <see cref="CanQuit"/> allow.
		/// </summary>
		protected virtual void HandleInput() {
			switch (Phase) {
				case CourseTransitionPhase.Begin:
					if (MainPress) Proceed();
					break;
				case CourseTransitionPhase.NextLevel:
					if (MainPress && Transition!.CanSkipCountdown.CurrentValue) RequestSkipCountdown();
					break;
				case CourseTransitionPhase.End:
					if (Input.GetKeyDown(KeyCode.Escape)) {
						if (CanQuit) RequestQuit();
					} else if (Input.GetKeyDown(RetryKey) && CanRetry) RequestRetry();
					break;
			}
		}

		protected static bool MainPress =>
#if UNITY_EDITOR
			Input.GetKeyDown(KeyCode.Return);
#else
			RDInput.mainPress;
#endif

		//
		// ---
		//

		private void OnPhaseChanged(CourseTransitionPhase phase) {
			if (phase == CourseTransitionPhase.None)
				return;

			_phaseChangedFrame = Time.frameCount;

			switch (phase) {
				case CourseTransitionPhase.Begin:
					OnBegin();
					break;
				case CourseTransitionPhase.NextLevel:
					OnNextLevel();
					break;
				case CourseTransitionPhase.Playing:
					OnPlaying();
					break;
				case CourseTransitionPhase.End:
					OnEnd(Transition!.Summary.CurrentValue);
					break;
			}
		}

		// a way out that always works: holding Escape for 3 seconds leaves the course for level select
		private bool UpdateHoldEscapeToLeave() {
			const float HoldSeconds = 3;

			if (!Input.GetKey(KeyCode.Escape)) {
				_escapeHeldTime = 0;
				return false;
			}

			_escapeHeldTime += Time.unscaledDeltaTime;
			if (_escapeHeldTime < HoldSeconds)
				return false;

			_escapeHeldTime = 0;
			CourseSession.End();
			SceneManager.LoadScene(GCNS.sceneLevelSelect);
			return true;
		}

#if DEBUG
		private static void UpdateDebugShortcuts(CoursePlayer coursePlayer) {
			if (!Application.isPlaying || !RDInput.holdingControl)
				return;

			if (Input.GetKeyDown(KeyCode.N)) {
				coursePlayer.CurrentLevelPlayer.CurrentValue?.Complete();

				if (!coursePlayer.IsOnLastLevel.CurrentValue)
					coursePlayer.NextLevel();
			}

			if (Input.GetKeyDown(KeyCode.M)) {
				var maxIndex = coursePlayer.LevelPlayers.Length - 2;
				var iterated = false;

				for (var i = coursePlayer.Index.CurrentValue; i < maxIndex; i++) {
					coursePlayer.LevelPlayers[i].Complete();
					iterated = true;
				}

				if (iterated)
					coursePlayer.NextLevel();
			}
		}
#endif
	}
}
