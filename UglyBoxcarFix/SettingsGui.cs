//FILE:		SettingsGui.cs

using System.Reflection;
using UnityEngine;
using UnityModManagerNet;

namespace UglyBoxcarFix
{
	// =========================
	// EINSTELLUNGEN (UMM)
	// =========================
	// Tooltips wie in LongerLoadingDelay / CareerRework: gelbes "?" direkt hinter der Bezeichnung,
	// keine dauerhaften Hinweistexte, Tooltip über eigenes Overlay (nie überlagert).
	// Die Mod hat nur Debug-Optionen → Debug-Hauptschalter ganz unten rechts.
	internal static class SettingsGui
	{
		private static GUIStyle? tipIconStyle;
		private static Rect areaScreen;
		private static FieldInfo? ummWindowRect;
		private static bool ummWindowRectSearched;

		public static void Draw(UnityModManager.ModEntry modEntry)
		{
			CaptureArea();
			var s = Main.Settings;

			if (s.showDebug)
			{
				GUILayout.BeginVertical("box");
				s.debugLogs = Toggle(s.debugLogs, UiText.DebugLogs, UiText.TipDebugLogs);

				bool file = Toggle(s.ownLogFile, UiText.LogFile, UiText.TipLogFile);
				if (file != s.ownLogFile)
				{
					s.ownLogFile = file;
					ModLog.SetFileEnabled(file);
				}
				GUILayout.EndVertical();
			}

			// Debug-Hauptschalter ganz unten rechts
			GUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			s.showDebug = GUILayout.Toggle(s.showDebug, UiText.Debug, GUILayout.ExpandWidth(false));
			Tip(UiText.TipDebug);
			GUILayout.EndHorizontal();

			DrawTooltip();
		}

		// =========================
		// HELFER
		// =========================
		private static void Tip(string tip)
		{
			if (string.IsNullOrEmpty(tip))
				return;

			tipIconStyle ??= new GUIStyle(GUI.skin.label)
			{
				fontStyle = FontStyle.Bold,
				normal = { textColor = new Color(1f, 0.8f, 0.3f) }
			};

			bool enabledBefore = GUI.enabled;
			GUI.enabled = true;
			GUILayout.Label(new GUIContent(" ?", tip), tipIconStyle, GUILayout.ExpandWidth(false));
			GUI.enabled = enabledBefore;
		}

		private static bool Toggle(bool value, GUIContent label, string tip)
		{
			GUILayout.BeginHorizontal();
			value = GUILayout.Toggle(value, label, GUILayout.ExpandWidth(false));
			Tip(tip);
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			return value;
		}

		// Breite/Lage des Settings-Bereichs merken (erster Aufruf in Draw)
		private static void CaptureArea()
		{
			Rect r = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true));
			if (Event.current.type != EventType.Repaint)
				return;
			Vector2 tl = GUIUtility.GUIToScreenPoint(new Vector2(r.x, r.y));
			areaScreen = new Rect(tl.x, tl.y, r.width, 0f);
		}

		// Tooltip an das Overlay übergeben (letzter Aufruf in Draw, nur bei Repaint)
		private static void DrawTooltip()
		{
			string tip = GUI.tooltip;
			if (Event.current.type != EventType.Repaint)
				return;
			GUI.tooltip = string.Empty;
			if (string.IsNullOrEmpty(tip))
				return;

			Vector2 mouse = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
			Rect win = UmmWindow();
			float xMin = Mathf.Max(areaScreen.xMin, win.xMin), xMax = Mathf.Min(areaScreen.xMax, win.xMax);
			if (areaScreen.width <= 10f || xMax - xMin < 200f) { xMin = win.xMin; xMax = win.xMax; }
			var area = new Rect(xMin, win.yMin, xMax - xMin, win.height);
			TooltipOverlay.Show(tip, mouse, area, GUI.matrix, GUI.skin);
		}

		// Fensterrechteck des Mod Managers (Reflection einmal auflösen), sonst ganzer Bildschirm
		private static Rect UmmWindow()
		{
			try
			{
				if (!ummWindowRectSearched)
				{
					ummWindowRectSearched = true;
					var t = typeof(UnityModManager.UI);
					ummWindowRect = HarmonyLib.AccessTools.Field(t, "mWindowRect") ?? HarmonyLib.AccessTools.Field(t, "windowRect");
				}
				var ui = UnityModManager.UI.Instance;
				if (ummWindowRect != null && ui != null && ummWindowRect.GetValue(ui) is Rect w && w.width > 10f && w.height > 10f)
					return w;
			}
			catch { }
			float sy = Mathf.Abs(GUI.matrix.m11) > 0.0001f ? GUI.matrix.m11 : 1f;
			float sx = Mathf.Abs(GUI.matrix.m00) > 0.0001f ? GUI.matrix.m00 : 1f;
			return new Rect(0f, 0f, Screen.width / sx, Screen.height / sy);
		}
	}
}
