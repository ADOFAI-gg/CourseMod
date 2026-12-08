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
			GameplayPatches.SetupGameSceneParameters.LoadLevel(
				this,
				() => {
					OnLevelLoaded();
					CanStartPlaying.Value = true;
				});
		}

		private void OnLevelLoaded() {
			var levelMaker = scrLevelMaker.instance;
			if (!levelMaker) {
				LogTools.Warning("No level maker after loading the level; X-accuracy counts every tile as a player floor");
				return;
			}

			var playerHitFloors = levelMaker.PlayerHitFloors.Count;
			Stats.PlayerHitFloorCount.Value = playerHitFloors;
			_coursePlayer.Course.CompleteRecordMigration(Index, playerHitFloors);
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
				// a cleared level has no floors left to count as unhit, whatever the last hit's timing
				XAccuracy = failed ? Stats.AbsoluteXAccuracy.CurrentValue : Stats.HitMarginsCount.CurrentValue.EvaluateXAccuracy(),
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
			Stats?.Dispose();
			CanStartPlaying?.Dispose();
			PlayFinished?.Dispose();
		}
	}
}
