//FILE:		UiText.cs

using UnityEngine;

namespace UglyBoxcarFix
{
	// =========================
	// TEXT-CACHE FÜR DIE SETTINGS
	// =========================
	// Beim Start und bei Loc.LanguageChanged einmal befüllt – OnGUI liest nur noch diese Felder.
	internal static class UiText
	{
		public static GUIContent Debug = GUIContent.none;
		public static GUIContent DebugLogs = GUIContent.none;
		public static GUIContent LogFile = GUIContent.none;

		public static string TipDebug = "";
		public static string TipDebugLogs = "";
		public static string TipLogFile = "";

		public static void Build()
		{
			Debug = new GUIContent(" " + Loc.T("gui.debug"));
			DebugLogs = new GUIContent(" " + Loc.T("gui.debuglog"));
			LogFile = new GUIContent(" " + Loc.T("gui.logfile"));

			TipDebug = Loc.T("tip.debug");
			TipDebugLogs = Loc.T("tip.debuglog");
			TipLogFile = Loc.T("tip.logfile", ModLog.FilePath, ModLog.PrevFileName);
		}
	}
}
