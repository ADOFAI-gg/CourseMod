namespace CourseMod.Player {
	/// <summary>
	/// Where a running course is between its levels. See <see cref="CourseTransition.Phase"/>.
	/// </summary>
	public enum CourseTransitionPhase {
		/// <summary>The course hasn't been presented yet (the transition scene is still loading).</summary>
		None,

		/// <summary>Before the first level: the course is introduced and the first level loads.</summary>
		Begin,

		/// <summary>Between two levels: the next level loads while the countdown runs.</summary>
		NextLevel,

		/// <summary>A level is being played.</summary>
		Playing,

		/// <summary>The course attempt ended (cleared or failed); the result is in <see cref="CourseTransition.Summary"/>.</summary>
		End,
	}
}
