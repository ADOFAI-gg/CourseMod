using System;
using JetBrains.Annotations;
using UnityEngine;

namespace CourseMod.Utils {
	/// <summary>
	/// Additional <see cref="GUILayout"/> components.
	/// </summary>
	[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
	public static class ExtendedGUILayout {
		private const float DefaultIndentSize = 16f;

		/// <summary>
		/// Begins an indented section with a given indentation size.
		/// </summary>
		/// <param name="indentSize">The size of the indentation.</param>
		public static void BeginIndent(float indentSize = DefaultIndentSize) {
			GUILayout.BeginHorizontal();
			GUILayout.Space(indentSize);
			GUILayout.BeginVertical();
		}

		/// <summary>
		/// Ends an indented section.
		/// </summary>
		public static void EndIndent() {
			GUILayout.EndVertical();
			GUILayout.EndHorizontal();
		}

		/// <summary>
		/// Disposable helper class for managing <see cref="BeginIndent"/> / <see cref="EndIndent"/>.
		/// </summary>
		public class IndentScope : GUI.Scope {
			/// <summary>
			/// Create a new <see cref="IndentScope"/> and begin the corresponding indentation group.
			/// </summary>
			/// <param name="indentSize">The size of the indentation.</param>
			public IndentScope(float indentSize = DefaultIndentSize) => BeginIndent(indentSize);
			protected override void CloseScope() => EndIndent();
		}
	}
}
