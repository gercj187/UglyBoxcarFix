//FILE:		ModLog.cs

using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace UglyBoxcarFix
{
	// =========================
	// LOGGING
	// =========================
	// • alles steht in der Player.log
	// • zusätzlich (Option "Eigene Logdatei", Standard an) in ...\AppData\LocalLow\Altfuture\Derail Valley\<Mod>.log
	// • beim Spielstart wird die alte Datei zu <Mod>-prev.log
	// • nur Ereignisse und Zustandswechsel – nie pro Frame
	internal static class ModLog
	{
		private static string prefix = "[UglyBoxcarFix] ";
		private static Settings? settings;
		private static StreamWriter? writer;

		public static string FileName { get; private set; } = "UglyBoxcarFix.log";
		public static string PrevFileName { get; private set; } = "UglyBoxcarFix-prev.log";
		public static string FilePath { get; private set; } = "";

		public static void Init(string modId, Settings s)
		{
			settings = s;
			prefix = "[" + modId + "] ";
			FileName = modId + ".log";
			PrevFileName = modId + "-prev.log";
			FilePath = Path.Combine(Application.persistentDataPath, FileName);

			// alte Runde zum Vergleich aufheben – nur einmal beim Spielstart
			try
			{
				string prev = Path.Combine(Application.persistentDataPath, PrevFileName);
				if (File.Exists(FilePath))
				{
					if (File.Exists(prev))
						File.Delete(prev);
					File.Move(FilePath, prev);
				}
			}
			catch (Exception e)
			{
				UnityEngine.Debug.LogWarning(prefix + "Could not rotate log file: " + e.Message);
			}

			SetFileEnabled(s.ownLogFile);
		}

		/// <summary>Option "Eigene Logdatei" umgeschaltet.</summary>
		public static void SetFileEnabled(bool on)
		{
			if (on && writer == null)
			{
				try
				{
					writer = new StreamWriter(FilePath, true, new UTF8Encoding(false)) { AutoFlush = true };
					writer.WriteLine("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ====");
				}
				catch (Exception e)
				{
					writer = null;
					UnityEngine.Debug.LogWarning(prefix + "Could not open log file: " + e.Message);
				}
			}
			else if (!on && writer != null)
			{
				try { writer.Dispose(); } catch { }
				writer = null;
			}
		}

		public static bool DebugOn => settings == null || settings.debugLogs;

		/// <summary>Details – nur mit "Debug-Logs".</summary>
		public static void Debug(string msg)
		{
			if (DebugOn)
				Write(LogType.Log, msg);
		}

		public static void Info(string msg) => Write(LogType.Log, msg);

		public static void Warn(string msg) => Write(LogType.Warning, msg);

		public static void Error(string msg) => Write(LogType.Error, msg);

		private static void Write(LogType type, string msg)
		{
			string line = prefix + msg;
			switch (type)
			{
				case LogType.Warning: UnityEngine.Debug.LogWarning(line); break;
				case LogType.Error: UnityEngine.Debug.LogError(line); break;
				default: UnityEngine.Debug.Log(line); break;
			}

			if (writer == null)
				return;
			try
			{
				string tag = type == LogType.Warning ? "WARN " : type == LogType.Error ? "ERROR " : "";
				writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + tag + msg);
			}
			catch { }
		}
	}
}
