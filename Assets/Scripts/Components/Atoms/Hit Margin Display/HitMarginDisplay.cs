using CourseMod.DataModel;
using CourseMod.Utils;
using TMPro;
using UnityEngine;

// ReSharper disable CheckNamespace

namespace CourseMod.Components.Atoms.HitMarginDisplay {
	public class HitMarginDisplay : MonoBehaviour {
		public TextMeshProUGUI tooEarly;
		public TextMeshProUGUI early;
		public TextMeshProUGUI ePerfect;
		public TextMeshProUGUI perfects;
		public TextMeshProUGUI perfectMinus;
		public TextMeshProUGUI xPerfect;
		public TextMeshProUGUI perfectPlus;
		public TextMeshProUGUI lPerfect;
		public TextMeshProUGUI late;
		public TextMeshProUGUI tooLate;

		public TextMeshProUGUI miss;
		public TextMeshProUGUI overload;

		public GameObject[] fails;

		public void UpdateDisplay(int[] hitMargins) {
			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.TooEarly, out var count))
				tooEarly.text = count.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.VeryEarly, out count))
				early.text = count.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.EarlyPerfect, out count))
				ePerfect.text = count.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.PerfectMinus, out var perfectMinusCount)
				&& HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.PerfectPlus, out var perfectPlusCount)
				&& HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.XPerfect, out var xPerfectCount))
				UpdatePerfectsDisplay(perfectMinusCount, xPerfectCount, perfectPlusCount);

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.LatePerfect, out count))
				lPerfect.text = count.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.VeryLate, out count))
				late.text = count.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.TooLate, out count))
				tooLate.text = count.ToString();


			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.FailMiss, out var failCount))
				miss.text = failCount.ToString();

			if (HitMarginTools.TryGetHitMarginCount(hitMargins, HitMargin.FailOverload, out count))
				overload.text = (failCount += count).ToString();

			var showFails = failCount != 0;

			foreach (var fail in fails)
				fail.gameObject.SetActive(showFails);
		}

		public void UpdateDisplay(SerializableHitMargins hitMargins) {
			tooEarly.text = hitMargins.TooEarly.ToString();
			early.text = hitMargins.VeryEarly.ToString();
			ePerfect.text = hitMargins.EarlyPerfect.ToString();

			if (hitMargins.LegacyPerfect > 0) {
				// The old record's perfects were never split; show an even split, marked as an estimate.
				var (legacyMinus, legacyX, legacyPlus) = SplitLegacyPerfects(hitMargins.LegacyPerfect);
				UpdatePerfectsDisplay(hitMargins.PerfectMinus + legacyMinus, hitMargins.XPerfect + legacyX,
					hitMargins.PerfectPlus + legacyPlus, estimated: true);
			} else
				UpdatePerfectsDisplay(hitMargins.PerfectMinus, hitMargins.XPerfect, hitMargins.PerfectPlus);

			lPerfect.text = hitMargins.LatePerfect.ToString();
			late.text = hitMargins.VeryLate.ToString();
			tooLate.text = hitMargins.TooLate.ToString();

			miss.text = hitMargins.Miss.ToString();
			overload.text = hitMargins.Overload.ToString();

			var showFails = hitMargins.Miss + hitMargins.Overload > 0;

			foreach (var fail in fails)
				fail.gameObject.SetActive(showFails);
		}

		/// <summary>
		/// Splits <paramref name="count"/> into thirds. The remainder goes to XPerfect when it's 1 and to Perfect- and
		/// Perfect+ when it's 2, so the split stays symmetric.
		/// </summary>
		private static (int minus, int x, int plus) SplitLegacyPerfects(int count) {
			var third = count / 3;
			return (count % 3) switch {
				1 => (third, third + 1, third),
				2 => (third + 1, third, third + 1),
				_ => (third, third, third),
			};
		}

		private void UpdatePerfectsDisplay(int perfectMinusCount, int xPerfectCount, int perfectPlusCount, bool estimated = false) {
			var perfectsPreset = Persistence.hitMarginPerfectText;
			var showXPerfect = perfectsPreset.IsShowXPerfect();
			var showSignedPerfects = perfectsPreset.IsShowSignedPerfects();

			// The split cells are estimates. `perfects` holds the perfects the game's option doesn't split out: it's
			// exact when it holds all of them, and an estimate when it holds part of the split.
			var splitSuffix = estimated ? "?" : "";

			var perfectsCount = 0;
			if (showSignedPerfects) {
				perfectMinus.text = perfectMinusCount + splitSuffix;
				perfectPlus.text = perfectPlusCount + splitSuffix;
			} else
				perfectsCount += perfectMinusCount + perfectPlusCount;

			if (showXPerfect)
				xPerfect.text = xPerfectCount + splitSuffix;
			else
				perfectsCount += xPerfectCount;

			var perfectsHoldsPart = showSignedPerfects != showXPerfect;
			perfects.text = perfectsCount + (perfectsHoldsPart ? splitSuffix : "");

			xPerfect.gameObject.SetActive(showXPerfect);
			perfects.gameObject.SetActive(!(showXPerfect && showSignedPerfects));

			perfectMinus.gameObject.SetActive(showSignedPerfects);
			perfectPlus.gameObject.SetActive(showSignedPerfects);

		}
	}
}
