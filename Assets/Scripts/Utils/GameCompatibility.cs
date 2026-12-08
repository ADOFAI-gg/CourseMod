using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CourseMod.Utils {
	/// <summary>
	/// Checks on load that the game has the members CourseMod reads directly. A game older than these would otherwise
	/// throw MissingMethodException mid-course. UMM can't check ADOFAI's version itself (its game config has no
	/// version point), so this is the minimum-version check.
	/// </summary>
	internal static class GameCompatibility {
		private const BindingFlags Instance = BindingFlags.Public | BindingFlags.Instance;

		// Add a member here when CourseMod starts depending on something a game update introduced.
		private static readonly (string Name, bool Exists)[] RequiredMembers = {
			("scrMarginTracker.progressiveXAcc", typeof(scrMarginTracker).GetProperty("progressiveXAcc", Instance) != null),
			("scrMarginTracker.maxPossibleXAcc", typeof(scrMarginTracker).GetProperty("maxPossibleXAcc", Instance) != null),
		};

		public static IReadOnlyList<string> MissingMembers =>
			RequiredMembers.Where(member => !member.Exists).Select(member => member.Name).ToArray();
	}
}
