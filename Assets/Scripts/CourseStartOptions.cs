using JetBrains.Annotations;

namespace CourseMod {
	/// <summary>
	/// How <see cref="CourseModApi.BeginCourse(DataModel.Course, CourseStartOptions)"/> plays a course. New options
	/// may be added in minor versions; leave the ones you don't need at their defaults.
	/// </summary>
	[PublicAPI]
	public sealed class CourseStartOptions {
		/// <summary>
		/// The scene to go back to when the player leaves the course; level select if null.
		/// </summary>
		[CanBeNull]
		public string ReturnSceneName { get; set; }

		/// <summary>
		/// The scene that presents the course between its levels; CourseMod's own if null. It must be loadable by
		/// name (e.g. from a loaded asset bundle) and hold a component that derives from
		/// <see cref="Components.Scenes.CourseTransitionSceneBase"/>.
		/// </summary>
		[CanBeNull]
		public string TransitionSceneName { get; set; }
	}
}
