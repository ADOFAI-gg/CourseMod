using System;
using CourseMod.DataModel;
using CourseMod.Patches;
using CourseMod.Utils;
using JetBrains.Annotations;
using Newtonsoft.Json;
using R3;

namespace CourseMod.Player {
	public class LevelPlayer : IDisposable {
		public LevelPlayer(CoursePlayer coursePlayer, int index, CourseLevel level) {
			_coursePlayer = coursePlayer;
			_tiles = level.LevelMeta.Tiles;

			Index = index;
			Level = level;

			Stats = new(_tiles);
		}

		public readonly int Index;
		public readonly CourseLevel Level;
		public readonly LevelPlayerStats Stats;

		public readonly ReactiveProperty<bool> CanStartPlaying = new(false);
		public readonly Subject<CourseLevelPlayRecord> PlayFinished = new();

		private readonly CoursePlayer _coursePlayer;
		private readonly int _tiles;

		public void Initialize() {
			GameplayPatches.SetupGameSceneParameters.LoadLevel(this, () => CanStartPlaying.Value = true);

			// The game only settles its player floors when the level starts, so an old record finishes migrating on
			// the first real hit, not on load.
			_migrationOnFirstHit?.Dispose();
			_migrationOnFirstHit = Stats.ScoreUpdated
				.Where(score => score.CurrentHitMargin != null)
				.Take(1)
				.Subscribe(_ => CompleteRecordMigration());
		}

		[CanBeNull] private IDisposable _migrationOnFirstHit;

		private void CompleteRecordMigration() {
			var levelMaker = scrLevelMaker.instance;
			if (!levelMaker) {
				LogTools.Warning("No level maker; can't finish migrating this level's play record");
				return;
			}

			_coursePlayer.Course.CompleteRecordMigration(Index, levelMaker.PlayerHitFloors.Count);
		}

		public void Fail(bool performDeath, [CanBeNull] string deathReason = null) {
			if (performDeath) {
				GameplayPatches.KillPlayer(deathReason);
			}

			End(true);
		}

		public void Complete() => End(false);

		private void End(bool failed) {
			CourseLevelPlayRecord record = new() {
				CourseChecksum = ChecksumTools.ComputeCourseChecksum(_coursePlayer.Course).Hash,
				GameplayChecksum = Level.LevelMeta?.GameplayChecksum ?? Level.GameplayChecksum,
				HitMargins = SerializableHitMargins.FromHitMarginsCount(Stats.HitMarginsCount.CurrentValue),
				LevelNumber = Index,
				// a failed level counts the floors it never reached as 0; for a cleared one the two are equal
				XAccuracy = failed ? Stats.ProgressiveXAccuracy.CurrentValue : Stats.XAccuracy.CurrentValue,
				TotalFloors = _tiles,
				Failed = failed
			};

			Stats.Reset();

			PlayFinished.OnNext(record);
			LogTools.Log($"LevelPlayer {Index} ended with score {JsonConvert.SerializeObject(record)}");
		}

		public void Reset() {
			Stats.Reset();
		}

		public void Dispose() {
			_migrationOnFirstHit?.Dispose();
			Stats?.Dispose();
			CanStartPlaying?.Dispose();
			PlayFinished?.Dispose();
		}
	}
}
