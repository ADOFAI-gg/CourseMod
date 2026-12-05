using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using JetBrains.Annotations;

namespace CourseMod.Patches {
	/// <summary>
	/// Transpiler helpers that throw when they don't find their target. A transpiler that matches nothing would
	/// otherwise leave the method unchanged and report no error (e.g. after a game update); throwing makes Harmony
	/// fail that patch class, which <see cref="Entry"/> logs.
	/// </summary>
	internal static class TranspilerTools {
		/// <summary>
		/// Replaces every call to <paramref name="target"/> with a call to the static <paramref name="replacement"/>.
		/// </summary>
		/// <remarks>
		/// The replacement takes the same arguments; for an instance method, the instance comes first. Labels and
		/// exception blocks stay on the instruction.
		/// </remarks>
		public static IEnumerable<CodeInstruction> ReplaceCalls(IEnumerable<CodeInstruction> instructions,
			[CanBeNull] MethodInfo target, [CanBeNull] MethodInfo replacement) {
			if (target == null) throw new MissingMethodException("The method to replace calls to wasn't found");
			if (replacement == null) throw new MissingMethodException($"No replacement for {Describe(target)}");

			var result = new List<CodeInstruction>(instructions);
			var replaced = 0;

			foreach (var instruction in result) {
				if (!instruction.Calls(target))
					continue;

				instruction.opcode = OpCodes.Call;
				instruction.operand = replacement;
				replaced++;
			}

			if (replaced == 0)
				throw new InvalidOperationException($"No call to {Describe(target)} found");

			return result;
		}

		/// <summary>
		/// Removes every store to the static <paramref name="field"/> together with the instruction that pushes its
		/// value. That instruction must push a single value and take nothing from the stack (e.g. <c>ldstr</c>).
		/// </summary>
		public static IEnumerable<CodeInstruction> RemoveStaticStores(IEnumerable<CodeInstruction> instructions,
			[CanBeNull] FieldInfo field) {
			if (field == null) throw new MissingFieldException("The field to remove stores to wasn't found");

			var result = new List<CodeInstruction>();
			var removed = 0;
			// labels and blocks of a removed pair move to the next instruction kept, so jumps to it still land
			var carried = new CodeInstruction(OpCodes.Nop);

			foreach (var instruction in instructions) {
				if (!instruction.StoresField(field) || result.Count == 0) {
					result.Add(instruction.MoveLabelsFrom(carried).MoveBlocksFrom(carried));
					continue;
				}

				var valuePush = result[result.Count - 1];
				result.RemoveAt(result.Count - 1);
				removed++;

				carried.MoveLabelsFrom(valuePush).MoveBlocksFrom(valuePush);
				carried.MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
			}

			if (removed == 0)
				throw new InvalidOperationException($"No store to {field.DeclaringType?.Name}.{field.Name} found");

			return result;
		}

		private static string Describe(MethodBase method) => $"{method.DeclaringType?.Name}.{method.Name}";
	}
}
