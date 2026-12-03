using System;
using System.Collections.Generic;
using CourseMod.DataModel;
using CourseMod.Utils;
using R3;

namespace CourseMod.Player {
	public class ConstraintChecker : IDisposable {
		public ConstraintChecker(CoursePlayer coursePlayer) {
			_coursePlayer = coursePlayer;

			var settings = coursePlayer.Course.Settings;
			_accuracyConstraint = settings.AccuracyConstraint;
			_hasDeathConstraint = settings.DeathConstraint != null;
			_hasLifeConstraint = settings.LifeConstraint != null;

			var triggers = new List<Observable<Unit>>();

			if (_accuracyConstraint != null)
				triggers.Add(ObserveStat(stats => stats.MaxPossibleXAccuracy).AsUnitObservable());

			// hits on a level with the constraint disabled don't spend the budget
			if (settings.DeathConstraint is { } deathConstraint) {
				_deathConstraint.Value = _deathConstraintInitialValue = deathConstraint;

				triggers.Add(ObserveStat(stats => stats.LatestHitMargin)
					.Where(h => (h?.IsFail() ?? false) && CurrentLevel() is { DisableDeathConstraint: false })
					.Do(_ => _deathConstraint.Value--)
					.AsUnitObservable());
			}

			if (settings.LifeConstraint is { } lifeConstraint) {
				_lifeConstraint.Value = _lifeConstraintInitialValue = lifeConstraint;

				triggers.Add(ObserveStat(stats => stats.LatestHitMargin)
					.Where(h => (!h?.IsPerfect() ?? false) && CurrentLevel() is { DisableLifeConstraint: false })
					.Do(_ => _lifeConstraint.Value--)
					.AsUnitObservable());
			}

			if (triggers.Count == 0) return;

			// evaluated from the current counters on every trigger, so nothing from a previous attempt is kept
			_disposable = Observable.Merge(triggers).Subscribe(_ => CheckConstraints());
		}

		private readonly CoursePlayer _coursePlayer;
		private readonly float? _accuracyConstraint;
		private readonly bool _hasDeathConstraint;
		private readonly bool _hasLifeConstraint;

		private readonly int _deathConstraintInitialValue;
		private readonly int _lifeConstraintInitialValue;

		private readonly ReactiveProperty<int> _deathConstraint = new();
		private readonly ReactiveProperty<int> _lifeConstraint = new();

		private readonly IDisposable _disposable;

		public ReadOnlyReactiveProperty<int> DeathConstraint => _deathConstraint;
		public ReadOnlyReactiveProperty<int> LifeConstraint => _lifeConstraint;

		private CourseLevel? CurrentLevel() => _coursePlayer.CurrentLevelPlayer.CurrentValue?.Level;

		private Observable<T> ObserveStat<T>(Func<LevelPlayerStats, Observable<T>> select) =>
			_coursePlayer.CurrentLevelPlayer
				.Select(x => x == null
					             ? Observable.Empty<T>()
					             : select(x.Stats))
				.Switch();

		private void CheckConstraints() {
			// a fail is already being processed (the course is ending)
			if (_coursePlayer.Failed)
				return;

			var levelPlayer = _coursePlayer.CurrentLevelPlayer.CurrentValue;
			if (levelPlayer == null)
				return;

			var level = levelPlayer.Level;
			var violated = new List<ConstraintType>();

			if (_accuracyConstraint is { } accuracy && !level.DisableAccuracyConstraint &&
			    levelPlayer.Stats.MaxPossibleXAccuracy.CurrentValue < accuracy)
				violated.Add(ConstraintType.Accuracy);

			if (_hasDeathConstraint && !level.DisableDeathConstraint && _deathConstraint.Value <= 0)
				violated.Add(ConstraintType.Death);

			if (_hasLifeConstraint && !level.DisableLifeConstraint && _lifeConstraint.Value <= 0)
				violated.Add(ConstraintType.Life);

			if (violated.Count > 0)
				_coursePlayer.FailFromConstraints(violated);
		}

		public void Reset() {
			_deathConstraint.Value = _deathConstraintInitialValue;
			_lifeConstraint.Value = _lifeConstraintInitialValue;
		}

		public void Dispose() {
			_disposable?.Dispose();
			_deathConstraint.Dispose();
			_lifeConstraint.Dispose();
		}
	}
}
