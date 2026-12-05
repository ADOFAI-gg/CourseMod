using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using JetBrains.Annotations;
using UnityEngine;

namespace CourseMod.Utils {
	/// <summary>
	/// Shows the "Per field" table of AI-DISCLOSURE.md (shipped next to the mod) in the UMM settings,
	/// as required by 7th Beat Games' UGC rules. The file is the single source of truth.
	/// </summary>
	internal static class AiDisclosure {
		[UsedImplicitly]
		public const string FileName = "AI-DISCLOSURE.md";
		private const string TableHeading = "## Per field";

		internal readonly struct Row {
			public Row(string field, string tag) {
				Field = field;
				Tag = tag;
			}

			public readonly string Field;
			public readonly string Tag;
		}

		private static Row[] _rows = Array.Empty<Row>();
		private static string _url;

		private static bool _extended;

		public static void Load(string modPath, string repositoryUrl) {
			_url = string.IsNullOrEmpty(repositoryUrl) ? null : $"{repositoryUrl.TrimEnd('/')}/blob/main/{FileName}";

			try {
				var path = Path.Combine(modPath, FileName);
				_rows = File.Exists(path) ? Parse(File.ReadAllLines(path)) : Array.Empty<Row>();
			} catch (Exception e) {
				LogTools.Error($"Failed to read {FileName}");
				LogTools.Exception(e);
				_rows = Array.Empty<Row>();
			}
		}

		/// <summary>
		/// Reads the rows of the Markdown table under <see cref="TableHeading"/>, skipping its header.
		/// </summary>
		internal static Row[] Parse(IEnumerable<string> lines) {
			var rawLines = lines as string[] ?? lines.ToArray();
			if (!rawLines.Any()) throw new ArgumentException(nameof(lines));

			var rows = new List<Row> {
				new("<b>Work</b>", "<b>AI Uses</b>")
			};

			var inSection = false;
			var pastHeader = false;

			foreach (var rawLine in rawLines) {
				var line = rawLine.Trim();

				if (line.StartsWith("## ")) {
					inSection = line == TableHeading;
					pastHeader = false;
					continue;
				}

				if (!inSection || !line.StartsWith("|"))
					continue;

				var cells = line.Trim('|').Split('|');
				if (cells.Length < 2)
					continue;

				if (cells[0].Trim().All(c => c is '-' or ':')) {
					pastHeader = true;
					continue;
				}

				if (pastHeader)
					rows.Add(new Row(Clean(cells[0]), ColorTag(Clean(cells[1]))));
			}

			return rows.ToArray();

			static string Clean(string cell) => cell.Replace("**", "").Replace("`", "").Trim();
			static string ColorTag(string tag) {
				var lowerTag = tag.ToLower(CultureInfo.InvariantCulture);
				var result = true switch {
					_ when lowerTag.Contains("major") => $"<color=#88522F>{tag}</color>",
					_ when lowerTag.Contains("minor") => $"<color=#836426>{tag}</color>",
					_ when lowerTag.Contains("no ai") => $"<color=#5F5E59>{tag}</color>",
					_ => tag
				};

				return $"<b>{result}</b>";
			}
		}

		public static void DrawGUI() {
			if (GUILayout.Button($"<b>{(_extended ? "Hide" : "Show")} AI Use Details</b> (According to 7th Beat Games UGC Rules)"))
				_extended = !_extended;

			if (!_extended)
				return;

			GUILayout.Space(16f);

			if (_rows.Length == 0)
				GUILayout.Label($"{FileName} is missing from the mod folder; see the mod's repository instead.");

			using (new ExtendedGUILayout.IndentScope()) {
				foreach (var row in _rows) {
					using (new GUILayout.HorizontalScope()) {
						GUILayout.Label(row.Field, GUILayout.Width(480));
						GUILayout.Label(row.Tag);
					}
				}

				if (_url != null) {
					GUILayout.Space(24f);
					using (new GUILayout.HorizontalScope()) {
						if (GUILayout.Button("Open details in browser", GUILayout.ExpandWidth(false)))
							Application.OpenURL(_url);

						if (GUILayout.Button("Copy link", GUILayout.ExpandWidth(false)))
							GUIUtility.systemCopyBuffer = _url;
					}
				}
			}
		}
	}
}
