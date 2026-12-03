using System;
using System.Diagnostics;
using System.Threading;
using JetBrains.Annotations;
using UnityEngine;

namespace CourseMod.Utils {
	[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
	public static class LogTools {
		// frames between LogInternal and the method that called a public LogTools method
		private const int CallerFrame = 2;

		public static void Log(object message) => LogInternal(message, LogType.Log, CallerFrame);
		public static void Warning(object message) => LogInternal(message, LogType.Warning, CallerFrame);
		public static void Error(object message) => LogInternal(message, LogType.Error, CallerFrame);
		public static void Critical(object message) => LogInternal(message, CriticalLogType, CallerFrame);

		public static void Exception(Exception e, [CanBeNull] string section = null, bool forceWriteLine = false) {
			if (forceWriteLine) {
				var sectionPrefix = string.IsNullOrWhiteSpace(section) ? string.Empty : $"[{section}] ";
				LogInternal($"{sectionPrefix}{e.GetType().Name} - {e.Message}", LogType.Error, CallerFrame);
				Console.WriteLine(e.ToString());
				return;
			}

			LogInternal(e, LogType.Exception, CallerFrame);
		}

		// kept for mods that call the pre-0.2 names
		public static void LogWarning(object message) => LogInternal(message, LogType.Warning, CallerFrame);

		public static void LogException(string key, Exception e) {
			LogInternal($"[{key}] {e.GetType().Name} - {e.Message}", LogType.Error, CallerFrame);
			Console.WriteLine(e.ToString());
		}

		private const LogType CriticalLogType = (LogType) 5;

		private static void LogInternal(object message, LogType logType, int callerFrame) {
			var method = new StackFrame(callerFrame).GetMethod();
			var declaringName = method?.DeclaringType == null ? "" : method.DeclaringType.Name + ".";
			var thread = Thread.CurrentThread;

			var logBase =
#if DEBUG
				$"[{Time.frameCount} | {thread.Name ?? "Native Thread"}({thread.ManagedThreadId}) | {DateTime.Now:yyyy/MM/dd HH:mm:ss.fff}] {declaringName}{method?.Name}() -> ";
#else
				$"[{Time.frameCount} | {thread.Name ?? "Native Thread"}({thread.ManagedThreadId}) | {DateTime.Now:yyyy/MM/dd HH:mm:ss.fff}] ";
#endif
			var log = logBase + message;

#if UNITY_EDITOR
			switch (logType) {
				case LogType.Exception:
					UnityEngine.Debug.LogError(logBase + "An exception has been thrown; see below");
					UnityEngine.Debug.LogException(AsException(message));
					break;
				case CriticalLogType:
					UnityEngine.Debug.LogError($"{logBase}[CRITICAL] {message}");
					break;
				case LogType.Error:
					UnityEngine.Debug.LogError(log);
					break;
				case LogType.Warning:
					UnityEngine.Debug.LogWarning(log);
					break;
				default:
					UnityEngine.Debug.Log(log);
					break;
			}
#else
			var logger = Entry.ModEntry.Logger;
			switch (logType) {
				case LogType.Exception:
					logger.Error(logBase + "An exception has been thrown; see below");
					logger.LogException(AsException(message));
					break;
				case CriticalLogType:
					logger.Critical(log);
					break;
				case LogType.Error:
					logger.Error(log);
					break;
				case LogType.Warning:
					logger.Warning(log);
					break;
				default:
					logger.Log(log);
					break;
			}
#endif
		}

		private static Exception AsException(object message) =>
			message as Exception ?? new Exception($"{message?.GetType().Name}: {message}");
	}
}
